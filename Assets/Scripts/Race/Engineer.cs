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
    public bool doubleStack;               // the other car comes in right with it
    public bool rain;                      // called because of the weather
    public double entryProgress;           // the pit entry it comes in at (laps covered)
    internal int stopsAtCall;

    /// <summary>Laps until the car reaches the pit entry (0 or less = in the pit lane).</summary>
    public float LapsToBox => (float)(entryProgress - car.progress);
}

/// <summary>
/// The race engineer's decisions for our two cars (plain C#, also used in headless runs): once a lap, about
/// boxWarningLaps before a pit entry, he looks at tyre wear at that entry, the forecast and wing damage and decides
/// whether the car boxes there. Slick choice follows the laps left; a rain stop later in the race can be "your
/// call". Two wear stops that would land together are split by a lap; weather and damage don't wait (double-stack).
/// </summary>
public class EngineerBrain
{
    public readonly EngineerCall[] calls = { new EngineerCall(), new EngineerCall() };

    public event Action<EngineerCall> Called;          // a stop was called (about a lap ahead)
    public event Action<EngineerCall> Cleared;         // that stop is done

    readonly RaceSim sim;
    readonly RaceTuning t;
    readonly System.Random rng;
    readonly int[] decidedLap = { -1, -1 };
    readonly float decisionFraction;

    public EngineerBrain(RaceSim sim)
    {
        this.sim = sim;
        t = sim.tuning;
        rng = new System.Random(sim.seed * 7919 + 13);
        float f = sim.circuit.PitEntryFraction - t.boxWarningLaps;
        decisionFraction = f - Mathf.Floor(f);
        for (int i = 0; i < 2; i++)
        {
            calls[i].car = sim.cars[i];
            sim.cars[i].aiStrategy = false;
        }
    }

    public void Tick()
    {
        for (int i = 0; i < 2; i++)
        {
            var c = sim.cars[i];
            var call = calls[i];
            if (call.active)
            {
                if (c.finished || (!c.InPit && c.stops > call.stopsAtCall)) { call.active = false; Cleared?.Invoke(call); }
                continue;
            }
            if (c.finished || c.InPit || c.progress <= 0) continue;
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
        float wearAtEntry = c.WearMax + toEntry / life * t.WearMultiplier(c.compound, wetNow);
        bool wearStop = (wearAtEntry + 1f / life > 1f && lapsAfter >= 2) || wearAtEntry > 1.3f;
        bool wingStop = c.wingDamaged && lapsAfter >= 2;
        if (!rainStop && !wearStop && !wingStop) return;

        // Would it land on top of the other car's stop? A wear stop can wait a lap; rain and damage can't.
        bool stack = false;
        var other = calls[1 - i];
        if (other.active && !other.car.InPit)
        {
            float mine = secondsToEntry, theirs = other.LapsToBox * other.car.lapTimeNow;
            if (Mathf.Abs(mine - theirs) < t.stackWindow)
            {
                if (!rainStop && !wingStop && wearAtEntry + 1f / life < 1.3f) return;
                stack = true;
            }
        }

        var call = calls[i];
        call.active = true;
        call.rain = rainStop;
        call.wing = c.wingDamaged;
        call.doubleStack = stack;
        call.entryProgress = entry;
        call.stopsAtCall = c.stops;
        call.compound = best == 1 ? TyreCompound.Inter : best == 2 ? TyreCompound.Wet : Slick(lapsAfter);
        call.yourCall = rainStop && c.stops >= 1 && rng.NextDouble() < t.yourCallChance;
        if (stack) other.doubleStack = true;
        sim.RequestPit(c, call.compound, entry);
        Called?.Invoke(call);
    }

    // The slick that gets to the end, or the best first half of a two-stint plan.
    TyreCompound Slick(int lapsAfter)
    {
        float s = t.compoundLife[0] * 1.15f, m = t.compoundLife[1] * 1.15f, h = t.compoundLife[2] * 1.15f;
        if (lapsAfter <= s) return TyreCompound.Soft;
        if (lapsAfter <= m) return TyreCompound.Medium;
        if (lapsAfter <= h) return TyreCompound.Hard;
        return lapsAfter <= t.compoundLife[0] + t.compoundLife[1] ? TyreCompound.Medium : TyreCompound.Hard;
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

    /// <summary>The call for our car 0 / 1, or null when it has none.</summary>
    public EngineerCall Call(int index) => Brain != null && Brain.calls[index].active ? Brain.calls[index] : null;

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
                      (c.doubleStack ? " (double-stack)" : "") + (c.rain ? " (weather)" : ""));
            Called?.Invoke(c);
        };
        Brain.Cleared += c => Cleared?.Invoke(c);
    }

    void OnCleared() => Brain = null;

    void Update()
    {
        if (Brain != null && director.Racing) Brain.Tick();
    }
}
