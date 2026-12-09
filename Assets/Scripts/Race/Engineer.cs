using System;
using UnityEngine;

/// <summary>One box call for one of our cars.</summary>
public class EngineerCall
{
    public RaceCar car;
    public bool active;
    public TyreCompound compound;          // what to fit (with yourCall: only the engineer's own guess)
    public bool yourCall;                  // the player chooses the compound, no wrong-compound penalty
    public bool wing;                      // change the front wing too
    public bool rain;                      // called because of the weather
    public bool safetyCar;                 // the player boxed it under the safety car (pit console)
    public int flap;                       // front wing flap change asked for at this stop, in clicks (0 = none)
    public bool used;                      // a used set (no new set of a fitting compound left, or it's the better one)
    public float usedWear;                 // that set's wear
    public bool lastSet;                   // this is our last new set of that compound
    public double entryProgress;           // the pit entry it comes in at (laps covered)
    internal int stopsAtCall;

    /// <summary>Laps until the car reaches the pit entry (0 or less = in the pit lane).</summary>
    public float LapsToBox => (float)(entryProgress - car.progress);
}

/// <summary>Safety car offer for one of our cars: "box this lap? your call" until it reaches pit entry.</summary>
public class SafetyCarOffer
{
    public enum OfferState { None, Open, Accepted, Declined }

    public RaceCar car;
    public OfferState state;
    public bool nextLap;                   // the other car has this lap's stop: this one would box a lap later
    public double entryProgress;           // the pit entry the offer is for (laps covered)
    public float lapsAtOpen;               // laps to that entry when it opened (for the countdown bar)
    public float wearAtOpen;               // the car's most worn tyre when it opened (balance tables)

    public bool Open => state == OfferState.Open;
    public float LapsToEntry => (float)(entryProgress - car.progress);
    /// <summary>1 when the offer opens, 0 when the window closes.</summary>
    public float Remaining01 => lapsAtOpen > 0f ? Mathf.Clamp01(LapsToEntry / lapsAtOpen) : 0f;
}

/// <summary>
/// The race engineer's decisions for our two cars (plain C#, also used in headless runs): once a lap, about
/// boxWarningLaps before a pit entry, he looks at tyre wear at that entry, the forecast and wing damage and decides
/// whether the car boxes there. Slick choice follows the laps left; a rain stop later in the race can be "your
/// call". Our two cars never stop together: a stop that would land on the other car's (stackWindow) waits a lap,
/// whatever the reason, and a car that finds the box still busy stays out for another lap (RaceSim.PitPostponed).
/// Tyre allocation: only compounds we still have a new set of (sim.OurTyres) or a used set we kept (sim.ourUsedSets);
/// it warns when it's the last new set of a compound.
/// Safety car: each car without a call gets an offer for its next pit entry (at least scOfferMinLaps away); the player
/// accepts it on the pit console (AcceptOffer: a "your call" stop) or lets the window run out (stays out). Once one car
/// is boxing, the other's offer moves to the next lap, or closes if the safety car will be gone by then.
/// </summary>
public class EngineerBrain
{
    public readonly EngineerCall[] calls = { new EngineerCall(), new EngineerCall() };

    public event Action<EngineerCall> Called;          // a stop was called (about a lap ahead)
    public event Action<EngineerCall> Cleared;         // that stop is done
    public event Action<EngineerCall> Postponed;       // the box was busy: the car stays out, a lap later

    public readonly SafetyCarOffer[] offers = { new SafetyCarOffer(), new SafetyCarOffer() };
    public event Action<int> OfferOpened;              // car index: its "box this lap?" window opened
    public event Action<int, bool> OfferAnswered;      // accepted (true) or the window ran out (false)
    public event Action<int> OfferRefused;             // box pressed after the window closed (too late)

    /// <summary>Headless runs: answers each offer the moment it opens (null = wait for AcceptOffer).</summary>
    public Func<EngineerBrain, int, bool> AutoAnswer;

    readonly RaceSim sim;
    readonly RaceTuning t;
    readonly System.Random rng;
    readonly System.Random flapRng;
    readonly TyrePlanner planner;        // own stream: flap calls don't change the other decisions
    readonly int[] decidedLap = { -1, -1 };
    readonly float decisionFraction;

    public EngineerBrain(RaceSim sim)
    {
        this.sim = sim;
        t = sim.tuning;
        rng = new System.Random(sim.seed * 7919 + 13);
        flapRng = new System.Random(sim.seed * 7919 + 37);
        planner = new TyrePlanner(t);
        float f = sim.circuit.PitEntryFraction - t.boxWarningLaps;
        decisionFraction = f - Mathf.Floor(f);
        for (int i = 0; i < 2; i++)
        {
            calls[i].car = sim.cars[i];
            offers[i].car = sim.cars[i];
            sim.cars[i].aiStrategy = false;
        }
        sim.SafetyCarDeployed += OpenOffers;
        sim.PitPostponed += OnPostponed;
    }

    // ---------------------------------------------------------------- one car at a time

    // Would car i, pitting at that entry, get there while the other car's called stop is going on?
    bool Clashes(int i, double entry)
    {
        var c = sim.cars[i];
        var other = calls[1 - i];
        if (!other.active || other.car.InPit) return false;
        float mine = (float)(entry - c.progress) * c.lapTimeNow, theirs = other.LapsToBox * other.car.lapTimeNow;
        return Mathf.Abs(mine - theirs) < t.stackWindow;
    }

    void OnPostponed(RaceCar c)
    {
        var call = calls[c.index];
        if (!call.active) return;
        if (c.pitRequested) { call.entryProgress = c.pitAtProgress; Postponed?.Invoke(call); }
        else { call.active = false; Cleared?.Invoke(call); }           // no laps left for it: runs to the end
    }

    // The pit entry for car i's safety car offer: `entry`, or a lap later when the other car has that one and the safety
    // car will still be out. False = no room for it.
    bool PlaceOffer(int i, double entry)
    {
        var c = sim.cars[i];
        var o = offers[i];
        o.nextLap = Clashes(i, entry);
        if (o.nextLap)
        {
            entry += 1.0;
            if (Clashes(i, entry) || !sim.SafetyCarOutAt(c, entry)) return false;
        }
        if (sim.laps - ((int)Math.Floor(entry) + 1) < 1) return false;          // no laps left after the stop
        o.entryProgress = entry;
        o.lapsAtOpen = (float)(entry - c.progress);
        return true;
    }

    // ---------------------------------------------------------------- safety car offers

    void OpenOffers()
    {
        for (int i = 0; i < 2; i++)
        {
            var c = sim.cars[i];
            var o = offers[i];
            o.state = SafetyCarOffer.OfferState.None;
            if (c.finished || c.InPit || calls[i].active || c.pitRequested) continue;
            if (!PlaceOffer(i, sim.NextPitEntry(c, t.scOfferMinLaps))) continue;
            o.wearAtOpen = c.WearMax;
            o.state = SafetyCarOffer.OfferState.Open;
            OfferOpened?.Invoke(i);
        }
        for (int i = 0; i < 2; i++)
            if (offers[i].Open && AutoAnswer != null && AutoAnswer(this, i)) AcceptOffer(i);
    }

    /// <summary>The pit console's BOX button: boxes car i at its offer's pit entry. False (and OfferRefused when the
    /// window has already closed) if there is no open offer.</summary>
    public bool AcceptOffer(int i)
    {
        var o = offers[i];
        if (!o.Open)
        {
            if (o.state == SafetyCarOffer.OfferState.Declined && sim.SafetyCarOut) OfferRefused?.Invoke(i);
            return false;
        }
        var c = o.car;
        o.state = SafetyCarOffer.OfferState.Accepted;
        var call = calls[i];
        call.active = true;
        call.safetyCar = true;
        call.yourCall = true;                              // the player picks the tyres: no wrong-compound penalty
        call.compound = Guess(c, o.entryProgress, out call.rain);
        call.wing = c.wingDamaged;
        call.flap = 0;                                     // no time for a balance change under the safety car
        c.flapCall = 0;
        call.entryProgress = o.entryProgress;
        call.stopsAtCall = c.stops;
        sim.RequestPit(c, call.compound, o.entryProgress);
        OfferAnswered?.Invoke(i, true);
        Called?.Invoke(call);
        // This lap is taken: the other car's open offer moves a lap back, or closes.
        var rest = offers[1 - i];
        if (rest.Open && Clashes(1 - i, rest.entryProgress) && !PlaceOffer(1 - i, rest.entryProgress))
        {
            rest.state = SafetyCarOffer.OfferState.Declined;
            OfferAnswered?.Invoke(1 - i, false);
        }
        return true;
    }

    /// <summary>The best tyres for a stop from what's left: every compound of the tyre class (the other rain class if
    /// none) we still have a new set of, and every used set we kept of it. Returns the race-s saved
    /// (float.MinValue = nothing at all), the compound and the used set (null = a new one).</summary>
    public float ChooseTyres(RaceCar c, int tyreClass, float wearAtEntry, int lapsAfter, float wet, out TyreCompound next, out UsedSet used)
    {
        // Pick by a two-stint plan (this set until it's worn, then the best set still left for the rest), so a long-life
        // set isn't burnt on a short stint; report the saving of the pick over staying out (the "does it pay" test).
        float bestPlan = float.MaxValue;
        bool found = false;
        next = c.compound;
        used = null;
        var tt = sim.OurTyres;
        for (int pass = 0; pass < 2 && !found; pass++)
        {
            int cls = pass == 0 ? tyreClass : tyreClass == 1 ? 2 : tyreClass == 2 ? 1 : -1;   // rain: the other rain tyre
            if (cls < 0) break;
            for (int k = 0; k < 5; k++)
            {
                var comp = (TyreCompound)k;
                if (RaceTuning.TyreClass(comp) != cls || Available(comp, c.index) < 1) continue;
                float p = Plan(c, comp, 0f, true, cls, lapsAfter, wet);
                if (p < bestPlan) { bestPlan = p; next = comp; used = null; found = true; }
            }
            foreach (var u in sim.ourUsedSets)
            {
                if (RaceTuning.TyreClass(u.compound) != cls || ClaimedByOther(u, c.index)) continue;
                float p = Plan(c, u.compound, u.wear, false, cls, lapsAfter, wet);
                if (p < bestPlan - 0.5f) { bestPlan = p; next = u.compound; used = u; found = true; }   // a new set wins a close one
            }
        }
        if (!found) return float.MinValue;
        return sim.StopSaves(c, next, wearAtEntry, lapsAfter, wet, used != null ? used.wear : 0f);
    }

    // race-s for the rest of the race when this set goes on: it runs until worn (engineerWearTarget), then the best new
    // set still left of the class (+ a stop) or it just runs on.
    float Plan(RaceCar c, TyreCompound comp, float startWear, bool isNew, int cls, int lapsAfter, float wet)
    {
        if (cls == 0 && !sim.OurTyres.unlimited) return SlickPlan(c, comp, startWear, isNew, lapsAfter, wet);
        float ww = t.WingWear(c.lowWing);
        float life = t.compoundLife[(int)comp] / (t.WearMultiplier(comp, wet) * ww);
        int n1 = Mathf.Clamp(Mathf.FloorToInt(life * Mathf.Max(0.2f, t.engineerWearTarget - startWear)), 1, lapsAfter);
        float cost = t.StintCost(comp, startWear, n1, wet, ww);
        int rest = lapsAfter - n1;
        if (rest <= 0) return cost;
        float restCost = t.StintCost(comp, startWear + n1 / life, rest, wet, ww);          // run on
        var tt = sim.OurTyres;
        for (int k = 0; k < 5; k++)
        {
            var other = (TyreCompound)k;
            if (RaceTuning.TyreClass(other) != cls) continue;
            int sets = tt.NewSets(other) - (isNew && other == comp ? 1 : 0);
            if (sets < 1) continue;
            restCost = Mathf.Min(restCost, t.StintCost(other, 0f, rest, wet, ww) + sim.PitCost);
        }
        return cost + restCost;
    }

    /// <summary>New sets of a compound this car may plan with: the allocation minus a set already promised to the other
    /// car's open call (until it's in the pit lane).</summary>
    public int Available(TyreCompound comp, int carIndex)
    {
        int n = sim.OurTyres.NewSets(comp);
        var other = calls[1 - carIndex];
        if (other.active && !other.used && !other.car.InPit && other.compound == comp && !sim.OurTyres.unlimited) n--;
        return Mathf.Max(0, n);
    }

    // A used set the other car's open call is already counting on (matched by compound + wear: in a real race the list
    // is rebuilt from the wheels every second, so the objects change).
    bool ClaimedByOther(UsedSet u, int carIndex)
    {
        var other = calls[1 - carIndex];
        return other.active && other.used && !other.car.InPit && other.compound == u.compound && Mathf.Abs(other.usedWear - u.wear) < 0.01f;
    }

    // Slicks with a limited allocation: the whole rest of the race (TyrePlanner) on this car's share of the team's
    // new slick sets (half, rounded up, while the other car still needs tyres).
    float SlickPlan(RaceCar c, TyreCompound comp, float startWear, bool isNew, int lapsAfter, float wet)
    {
        var tt = sim.OurTyres;
        var other = sim.cars[1 - c.index];
        bool share = !other.finished && sim.laps - other.lapsDone > 2;
        int[] have = new int[3];
        for (int k = 0; k < 3; k++)
        {
            int n = tt.NewSets((TyreCompound)k) - (isNew && (int)comp == k ? 1 : 0);
            have[k] = Mathf.Max(0, share ? RaceSim.TyreShare(n, c.index) : n);
        }
        return planner.WithFirst(comp, startWear, lapsAfter, have, wet, t.WingWear(c.lowWing), sim.PitCost);
    }

    // Sometimes a front wing flap change with the stop (handling balance as the tyres / track change): +-1..2 clicks,
    // always within the -3..+3 range from the car's current setting.
    int FlapCall(RaceCar c)
    {
        bool want = flapRng.NextDouble() < t.flapCallChance;
        int clicks = flapRng.Next(t.flapClicks.x, t.flapClicks.y + 1);
        int sign = flapRng.NextDouble() < 0.5 ? 1 : -1;
        if (!want || clicks == 0) return 0;
        if (c.flap + sign * clicks > 3 || c.flap + sign * clicks < -3) sign = -sign;
        return sign * clicks;
    }

    /// <summary>What the engineer would do with offer i: box when the cheap stop saves more than it costs.</summary>
    public bool Recommend(int i)
    {
        var o = offers[i];
        if (!o.Open) return false;
        var c = o.car;
        var next = Guess(c, o.entryProgress, out _);
        int lapsAfter = sim.laps - ((int)Math.Floor(o.entryProgress) + 1);
        return sim.StopSaves(c, next, c.WearMax, lapsAfter, sim.weather.Wetness) > sim.PitCost;
    }

    // The tyres the engineer would fit at that entry: rain tyres for the forecast, otherwise the slick for the laps left.
    TyreCompound Guess(RaceCar c, double entry, out bool rain)
    {
        float seconds = (float)(entry - c.progress) * c.lapTimeNow;
        int best = t.BestClass(sim.weather.Forecast((float)sim.time, seconds + 0.5f * t.baseLap));
        rain = best != RaceTuning.TyreClass(c.compound);
        int lapsAfter = Mathf.Max(1, sim.laps - ((int)Math.Floor(entry) + 1));
        // What we still have (new sets only: the player's choice anyway).
        float s = ChooseTyres(c, best, c.WearMax, lapsAfter, sim.weather.Wetness, out var next, out var used);
        if (s != float.MinValue && used == null) return next;
        return best == 1 ? TyreCompound.Inter : best == 2 ? TyreCompound.Wet : t.BestSlick(lapsAfter);
    }

    void TickOffers()
    {
        for (int i = 0; i < 2; i++)
        {
            var o = offers[i];
            if (!o.Open) continue;
            var c = o.car;
            if (c.finished || c.InPit || !sim.SafetyCarOut || c.progress >= o.entryProgress - 0.004)
            {
                o.state = SafetyCarOffer.OfferState.Declined;
                OfferAnswered?.Invoke(i, false);
            }
        }
    }

    public void Tick()
    {
        TickOffers();
        for (int i = 0; i < 2; i++)
        {
            var c = sim.cars[i];
            var call = calls[i];
            if (call.active)
            {
                if (c.finished || (!c.InPit && c.stops > call.stopsAtCall)) { call.active = false; Cleared?.Invoke(call); }
                continue;
            }
            if (c.finished || c.InPit || c.progress <= 0 || offers[i].Open) continue;   // an open offer is the player's call
            int lap = (int)Math.Floor(c.progress);
            float frac = (float)(c.progress - lap);
            if (frac < decisionFraction || decidedLap[i] == lap) continue;
            decidedLap[i] = lap;
            Decide(i, c);
        }
    }

    void Decide(int i, RaceCar c)
    {
        double entry = sim.NextPitEntry(c, t.boxWarningLaps);
        float toEntry = (float)(entry - c.progress);                    // laps
        int lapsAfter = sim.laps - ((int)Math.Floor(entry) + 1);        // laps left once it has stopped
        if (lapsAfter < 1) return;

        float wetNow = sim.weather.Wetness;
        float secondsToEntry = toEntry * c.lapTimeNow;
        float wetOut = sim.weather.Forecast((float)sim.time, secondsToEntry + 0.5f * t.baseLap);
        float wetLater = sim.weather.Forecast((float)sim.time, secondsToEntry + 1.5f * t.baseLap);
        int cls = RaceTuning.TyreClass(c.compound), best = t.BestClass(wetOut);
        // Only change for the weather when it will still be right a lap later (or already is now).
        bool rainStop = cls != best && (t.BestClass(wetLater) == best || t.BestClass(wetNow) == best);

        float life = t.compoundLife[(int)c.compound];
        float wearAtEntry = c.WearMax + toEntry / life * t.WearMultiplier(c.compound, wetNow) * t.WingWear(c.lowWing);
        life /= t.WingWear(c.lowWing);                                  // the rear wing setup changes how long tyres last
        // A stop has to save more than it costs over the laps that are left; tyres from what we still have.
        float saves = ChooseTyres(c, best, wearAtEntry, lapsAfter, wetOut, out var next, out var usedSet);
        if (saves == float.MinValue) return;                            // nothing left that fits
        bool pays = saves > sim.PitCost;
        rainStop &= pays;
        bool wearStop = wearAtEntry + 1f / life > 1f && pays;
        bool wingStop = c.wingDamaged && pays;
        if (!rainStop && !wearStop && !wingStop) return;

        if (Clashes(i, entry)) return;                                  // one car at a time: look again next lap

        var call = calls[i];
        call.active = true;
        call.rain = rainStop;
        call.wing = c.wingDamaged;
        call.entryProgress = entry;
        call.stopsAtCall = c.stops;
        call.compound = next;
        call.yourCall = rainStop && c.stops >= 1 && rng.NextDouble() < t.yourCallChance;
        call.flap = FlapCall(c);
        c.flapCall = call.flap;
        call.used = usedSet != null;
        call.usedWear = usedSet != null ? usedSet.wear : 0f;
        call.lastSet = usedSet == null && !sim.OurTyres.unlimited && Available(next, i) == 1;
        c.nextUsedSet = usedSet;
        sim.RequestPit(c, call.compound, entry);
        Called?.Invoke(call);
    }

}

/// <summary>
/// The engineer in the scene: runs an EngineerBrain for the race the director is running and passes its calls on
/// (pit board, radio). No race = no calls.
/// </summary>
public class Engineer : MonoBehaviour
{
    [SerializeField] RaceDirector director;

    public EngineerBrain Brain { get; private set; }
    public event Action<EngineerCall> Called;
    public event Action<EngineerCall> Cleared;
    public event Action<EngineerCall> Postponed;
    public event Action<int> OfferOpened;
    public event Action<int, bool> OfferAnswered;
    public event Action<int> OfferRefused;

    /// <summary>The call for our car 0 / 1, or null when it has none.</summary>
    public EngineerCall Call(int index) => Brain != null && Brain.calls[index].active ? Brain.calls[index] : null;

    /// <summary>Car 0 / 1's safety car offer (any state), or null with no race.</summary>
    public SafetyCarOffer Offer(int index) => Brain != null ? Brain.offers[index] : null;

    /// <summary>Pit console: box car 0 / 1 under the safety car. False when there is no open offer.</summary>
    public bool PressBox(int index) => Brain != null && Brain.AcceptOffer(index);

    void OnEnable()
    {
        director.RacePrepared += OnPrepared;
        director.RaceCleared += OnCleared;
    }

    void OnDisable()
    {
        director.RacePrepared -= OnPrepared;
        director.RaceCleared -= OnCleared;
    }

    void OnPrepared()
    {
        Brain = new EngineerBrain(director.Sim);
        Brain.Called += c =>
        {
            Debug.Log($"[Engineer] Car {c.car.entry.number}: box in {c.LapsToBox:0.0} laps, " +
                      (c.yourCall ? "YOUR CALL" : c.compound.Upper()) + (c.wing ? " + front wing" : "") +
                      (c.flap != 0 ? " + flap " + WingFlap.Text(c.flap) : "") +
                      (c.used ? $" (USED set, wear {c.usedWear:0.00})" : "") + (c.lastSet ? " (last new set)" : "") +
                      (c.rain ? " (weather)" : ""));
            Called?.Invoke(c);
        };
        Brain.Cleared += c => Cleared?.Invoke(c);
        Brain.Postponed += c => { Debug.Log($"[Engineer] Car {c.car.entry.number}: box still busy, stays out another lap"); Postponed?.Invoke(c); };
        Brain.OfferOpened += i => { Debug.Log($"[Engineer] Safety car: car {i + 1} may box this lap ({Brain.offers[i].lapsAtOpen:0.00} laps to the entry)"); OfferOpened?.Invoke(i); };
        Brain.OfferAnswered += (i, yes) => { Debug.Log($"[Engineer] Safety car: car {i + 1} {(yes ? "BOXES" : "stays out")}"); OfferAnswered?.Invoke(i, yes); };
        Brain.OfferRefused += i => { Debug.Log($"[Engineer] Safety car: car {i + 1} box pressed too late"); OfferRefused?.Invoke(i); };
    }

    void OnCleared() => Brain = null;

    void Update()
    {
        if (Brain != null && director.Racing) Brain.Tick();
    }
}
