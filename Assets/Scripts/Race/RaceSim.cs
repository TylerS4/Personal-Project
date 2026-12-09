using System;
using UnityEngine;

/// <summary>A team's tyre allocation: new wheels left per compound and size (a set = 2 front + 2 rear).</summary>
public class TeamTyres
{
    public readonly int[] front = new int[5], rear = new int[5];
    public readonly int[] allocated = new int[5];      // sets at the start
    public readonly int[] takenFront = new int[5], takenRear = new int[5];
    public bool unlimited;

    public event Action Changed;

    public void Allocate(int[] sets, bool noLimit)
    {
        unlimited = noLimit;
        for (int k = 0; k < 5; k++)
        {
            int n = sets != null && k < sets.Length ? sets[k] : 0;
            allocated[k] = n;
            front[k] = rear[k] = 2 * n;
            takenFront[k] = takenRear[k] = 0;
        }
    }

    /// <summary>Complete new sets left of this compound.</summary>
    public int NewSets(TyreCompound c) => unlimited ? 99 : Mathf.Min(front[(int)c], rear[(int)c]) / 2;
    public int Left(TyreCompound c, bool frontSize) => unlimited ? 99 : frontSize ? front[(int)c] : rear[(int)c];
    /// <summary>Sets used so far (wheels taken / 4).</summary>
    public float SetsUsed(TyreCompound c) => (takenFront[(int)c] + takenRear[(int)c]) / 4f;

    public bool TakeWheel(TyreCompound c, bool frontSize)
    {
        int k = (int)c;
        if (!unlimited && (frontSize ? front[k] : rear[k]) <= 0) return false;
        if (frontSize) { if (!unlimited) front[k]--; takenFront[k]++; }
        else { if (!unlimited) rear[k]--; takenRear[k]++; }
        Changed?.Invoke();
        return true;
    }

    public void ReturnWheel(TyreCompound c, bool frontSize)
    {
        int k = (int)c;
        if (frontSize) { if (!unlimited) front[k]++; takenFront[k] = Mathf.Max(0, takenFront[k] - 1); }
        else { if (!unlimited) rear[k]++; takenRear[k] = Mathf.Max(0, takenRear[k] - 1); }
        Changed?.Invoke();
    }

    public bool TakeSet(TyreCompound c)
    {
        if (NewSets(c) < 1) return false;
        TakeWheel(c, true); TakeWheel(c, true); TakeWheel(c, false); TakeWheel(c, false);
        return true;
    }
}

/// <summary>A set of our used tyres that could go back on (compound, average wear).</summary>
public class UsedSet
{
    public TyreCompound compound;
    public float wear;
}

/// <summary>One car in the race sim.</summary>
public class RaceCar
{
    public enum Phase { Racing, PitLane }

    public int index;
    public RaceTuning.Entry entry;
    public bool ours;                      // entries 0 and 1
    public bool aiStrategy = true;         // the sim decides its stops (false: the Engineer does)

    // Tyres, per corner (FL, FR, RL, RR): a stop may change only some of them.
    public readonly TyreCompound[] tyres = new TyreCompound[4];
    public readonly float[] wear = new float[4];        // fraction of the compound's life used
    public TyreCompound compound;          // the most common one (shown on the tower)
    public bool mixed;
    public float tyreLaps;                 // laps on the oldest tyre
    public bool wingDamaged;
    public bool lowWing;                   // rear wing setup: Low downforce (false = High)

    // Crew tasks (our cars)
    public int flap;                       // front wing flap setting (-3..+3), carried from stop to stop
    public int flapCall;                   // clicks the engineer asked for at the coming stop (0 = none)
    public float flapPace;                 // s per lap this stint: -bonus (done) / +penalty (missed) / 0
    public int debris;                     // pieces left in the sidepod this stint (overheating)
    public int debrisIncoming;             // pieces it brings into the pit lane this time (found at the stop)
    public int debrisSide;                 // 0 left, 1 right
    public double stintStart;              // progress where the stint began (debris loss grows from there)
    public int flapsMissed, debrisLeftTotal;   // race totals (reports)
    public UsedSet nextUsedSet;            // the coming stop fits this used set (headless) ...
    public float nextUsedWear;             // ... / an AI team out of new sets fits a used one this worn
    public bool stintUsed;                 // this stint started on used tyres (tower: U)

    public double progress;                // laps covered (fraction included); negative on the grid
    public int lapsDone;
    public float lapTimeNow;               // current pace, race-s per lap
    public float bestLap = float.MaxValue;
    public Phase phase;

    // Pit
    public bool pitRequested;              // will enter the pit lane (at pitAtProgress, or the next entry)
    public double pitAtProgress;           // the pit entry it was called in for (0 = the next one)
    public TyreCompound nextCompound;      // what an AI / the auto crew fits
    public bool externalPit;               // a real crew (the player) is doing this stop
    public float pitU;                     // 0 entry .. 0.5 box .. 1 exit
    public bool released;                  // external stop finished, driving out
    public float penaltyHold;              // race-s still to serve at the pit exit
    public int stops;
    public float pitTime;                  // race-s spent in the pit lane in total
    public float lastPitTime;              // race-s the last visit took, entry to exit
    public bool InPit => phase == Phase.PitLane;

    // Result
    public bool finished;
    public double finishTime;
    public int position;                   // 1..10, updated every tick
    public float gap;                      // race-s behind the leader (0 for the leader)
    public int lapsDown;

    // internal
    internal double pitEntryProgress, pitStart, lapStart;
    internal float pitElapsed, pitStationary, noise, incidentLoss;
    internal float wearThreshold, pitGreed = 1f;
    internal int weatherDelay, weatherWait;
    internal bool decided;

    public float WearAverage => (wear[0] + wear[1] + wear[2] + wear[3]) * 0.25f;
    public float WearMax => Mathf.Max(Mathf.Max(wear[0], wear[1]), Mathf.Max(wear[2], wear[3]));
}

/// <summary>
/// The race: 10 cars lapping a circuit in race seconds. Lap time = base + car pace + compound pace + wear + wet-track
/// mismatch + damage + mixed set + noise; the order is simply who has covered more distance. AI cars pit on wear and
/// weather with imperfect judgement. Our two cars can be run by the same logic with an automatic crew (headless
/// tests) or by the Engineer + the real pit box (PitEntry event, SetPitU, CompleteStop).
/// Plain C#, seeded, no allocations in Tick.
/// </summary>
public class RaceSim
{
    public readonly RaceTuning tuning;
    public readonly Circuit circuit;
    public readonly Weather weather;
    public readonly RaceCar[] cars;
    public readonly int[] order;           // car indices, leader first
    public readonly int laps;
    public readonly int seed;

    public double time;                    // race-s since lights out
    public bool started, leaderFinished, finished;
    public double leaderFinishTime;

    /// <summary>Our cars' stops take a fixed time instead of waiting for a real crew (headless runs).</summary>
    public bool autoCrew;

    /// <summary>Headless balance runs: the automatic crew fits Mediums when rain tyres are called.</summary>
    public bool autoCrewSlicksInRain;

    public event Action<RaceCar> PitEntry;      // one of our cars enters the pit lane and needs the real crew
    public event Action<RaceCar> PitPostponed;  // our box was still busy: a lap later (pitRequested) or not at all
    public event Action<RaceCar> LapCompleted;
    public event Action<RaceCar> WingDamaged;
    public event Action<RaceCar> CarFinished;
    public event Action RaceFinished;
    /// <summary>Tyre allocation per team (index = RaceTuning team); ours = teamTyres[0].</summary>
    public readonly TeamTyres[] teamTyres;
    public TeamTyres OurTyres => teamTyres[0];
    /// <summary>Stops on a used set (ours / AI) and AI stops on another compound than planned (reports).</summary>
    public int ourUsedStops, aiUsedStops, aiSwitched;
    /// <summary>Our used sets that could go back on: kept here in headless runs; the director refreshes it from the
    /// wheels lying in the garage in a real race.</summary>
    public readonly System.Collections.Generic.List<UsedSet> ourUsedSets = new System.Collections.Generic.List<UsedSet>();

    public event Action SafetyCarDeployed;      // "SAFETY CAR": the field slows down and bunches up
    public event Action SafetyCarInThisLap;     // the leader started the last lap behind it
    public event Action SafetyCarEnded;         // green flag at the line

    public enum SafetyCarState { None, Out, InThisLap }
    /// <summary>Safety car state right now (None before it comes out and after the restart).</summary>
    public SafetyCarState SafetyCar { get; private set; }
    public bool SafetyCarOut => SafetyCar != SafetyCarState.None;
    /// <summary>This race will have / had a safety car (planned at the start from its own random stream).</summary>
    public bool SafetyCarPlanned { get; private set; }
    /// <summary>Leader's lap (1-based) it comes out on, and the lap the green flag starts.</summary>
    public int SafetyCarLap { get; private set; }
    public int SafetyCarGreenLap => scGreenLap + 1;
    public double SafetyCarDeployTime { get; private set; } = -1;
    public double SafetyCarEndTime { get; private set; } = -1;
    /// <summary>Where the safety car is (laps covered, just ahead of the first car of the train); only while it's
    /// on track (it peels off into the pits shortly before the restart).</summary>
    public double SafetyCarProgress { get; private set; }
    public bool SafetyCarOnTrack { get; private set; }
    /// <summary>Race-s a stop costs the strategy right now (about half under the safety car).</summary>
    /// <summary>AI cars that went into the pit lane while the safety car was out.</summary>
    public int AiScStops { get; private set; }
    public float PitCost => tuning.pitCostEstimate * (SafetyCarOut ? tuning.scPitCost : 1f);

    readonly System.Random rng;
    readonly System.Random taskRng;        // debris rolls (own stream: the races without tasks stay the same)
    readonly float pitSpan;                // lap fraction skipped by the pit lane (entry -> exit)
    int finishedCount;
    double scDeployAt;
    int scLapsPlanned, scInLap, scGreenLap;
    bool scDone;

    const float DecisionFraction = 0.80f;  // where in the lap an AI decides to pit

    /// <summary>Pre-race forecast for the setup board: chance of rain (%) and the plain-words text.</summary>
    public int ForecastRainChance { get; private set; }
    public string ForecastText { get; private set; }
    /// <summary>Our cars' rear wing (set in the setup phase; High by default).</summary>
    public bool OurLowWing => cars[0].lowWing;

    public RaceCar Leader => cars[order[0]];
    /// <summary>Lap the leader is on (1-based, capped at the race length).</summary>
    public int CurrentLap => Mathf.Clamp(Leader.lapsDone + 1, 1, laps);

    public RaceSim(RaceTuning tuning, int laps, int seed, int scenario = -1)
    {
        this.tuning = tuning;
        this.laps = laps;
        this.seed = seed;
        rng = new System.Random(seed);
        taskRng = new System.Random(seed * 7919 + 31);
        circuit = new Circuit(tuning.pitEntryX);
        weather = new Weather(tuning, rng, laps * tuning.baseLap, scenario);
        pitSpan = (1f - circuit.PitEntryFraction) + circuit.PitExitFraction;

        teamTyres = new TeamTyres[tuning.teams.Length];
        for (int t = 0; t < teamTyres.Length; t++)
        {
            teamTyres[t] = new TeamTyres();
            teamTyres[t].Allocate(tuning.Allocation(laps <= tuning.lapsShort), tuning.unlimitedTyres);
        }

        int n = tuning.entries.Length;
        cars = new RaceCar[n];
        order = new int[n];
        int startClass = tuning.BestClass(weather.Wetness);
        for (int i = 0; i < n; i++)
        {
            var c = new RaceCar { index = i, entry = tuning.entries[i], ours = i < 2 };
            c.progress = -tuning.gridGap * (c.entry.grid - 1);
            TyreCompound start;
            if (startClass != 0) start = startClass == 1 ? TyreCompound.Inter : TyreCompound.Wet;
            else if (i < 2 && !tuning.unlimitedTyres) start = PlanStart(i, i == 0 ? tuning.startCompoundCar1 : tuning.startCompoundCar2);
            else if (i == 0) start = tuning.startCompoundCar1;
            else if (i == 1) start = tuning.startCompoundCar2;
            else { float r = R(); start = r < 0.5f ? TyreCompound.Medium : r < 0.8f ? TyreCompound.Soft : TyreCompound.Hard; }
            SetTyres(c, TakeAvailable(Team(c), start));
            if (i < 2) startCompound[i] = c.compound;
            NewStint(c);
            c.noise = Gaussian() * tuning.lapNoise;
            cars[i] = c;
            order[i] = i;
        }
        MakeForecast();
        PlanSafetyCar();
        Sort();
    }

    // Whether and when the safety car comes out. Own random stream (like the forecast), so a race without one is the
    // same race as before the safety car existed.
    void PlanSafetyCar()
    {
        var srng = new System.Random(seed * 7919 + 29);
        float roll = (float)srng.NextDouble(), frac = (float)srng.NextDouble(), pick = (float)srng.NextDouble();
        int n = srng.Next(tuning.scLaps.x, tuning.scLaps.y + 1);
        bool on = tuning.forceSafetyCar == 1 || (tuning.forceSafetyCar != 0 && roll < tuning.scChance);
        // D = laps the leader has done when it comes out: lap D+1 is not one of the first / last scLastLapsFree laps,
        // and the green flag (leader at D+n laps) leaves scRacingLapsAfter laps to race (fresh tyres can pay back).
        int first = Mathf.Max(1, tuning.scEarliestLap - 1), after = Mathf.Max(1, tuning.scRacingLapsAfter);
        int last = Mathf.Min(laps - 1 - tuning.scLastLapsFree, laps - after - n);
        if (last < first) { n = Mathf.Max(1, laps - after - first); last = Mathf.Min(laps - 1 - tuning.scLastLapsFree, laps - after - n); }
        if (!on || last < first) return;
        int d = first + Mathf.Min(last - first, (int)(pick * (last - first + 1)));
        SafetyCarPlanned = true;
        scLapsPlanned = n;
        scDeployAt = d + Mathf.Lerp(tuning.scDeployFraction.x, tuning.scDeployFraction.y, frac);
        SafetyCarLap = d + 1;
        scGreenLap = d + n;
    }

    // The setup board's forecast and the AI teams' rear wings. Own random stream, so adding it changed nothing else.
    void MakeForecast()
    {
        var frng = new System.Random(seed * 7919 + 17);
        float F() => (float)frng.NextDouble();
        var range = tuning.forecastRainChance[Mathf.Clamp(weather.Scenario, 0, tuning.forecastRainChance.Length - 1)];
        int chance = Mathf.RoundToInt(Mathf.Lerp(range.x, range.y, F()) / 5f) * 5;
        if (weather.Wetness > 0.3f)
        {
            // Wet start: when it will be dry, give or take a lap.
            float dryAt = 0f;
            foreach (var s in weather.Showers) dryAt = Mathf.Max(dryAt, s.end);
            int lap = Mathf.Clamp(Mathf.RoundToInt((dryAt + weather.Wetness / tuning.dryRate) / tuning.baseLap + (F() * 2f - 1f) * 1.5f) + 1, 2, laps);
            ForecastText = $"WET TRACK AT THE START. RAIN STOPPING, DRY LINE EXPECTED AROUND LAP {lap}. " +
                           $"{chance}% CHANCE IT STAYS DAMP LONGER.";
        }
        else if (chance < 35) ForecastText = $"DRY START. MOSTLY DRY, {chance}% CHANCE OF A SHOWER.";
        else if (chance < 60) ForecastText = $"DRY START. {chance}% CHANCE OF RAIN DURING THE RACE.";
        else ForecastText = $"DRY START. RAIN LIKELY ({chance}%), PROBABLY IN THE SECOND HALF.";
        ForecastRainChance = chance;

        // AI teams (both cars of a team share the setup): Low more likely the drier the forecast.
        float pLow = Mathf.Clamp01(tuning.aiLowWingChance - tuning.aiLowWingRainWeight * chance / 100f + 0.15f);
        var teamLow = new bool[tuning.teams.Length];
        for (int t = 1; t < teamLow.Length; t++) teamLow[t] = F() < pLow;
        for (int i = 2; i < cars.Length; i++) cars[i].lowWing = teamLow[Mathf.Clamp(cars[i].entry.team, 0, teamLow.Length - 1)];
    }

    /// <summary>Setup phase: our two cars' rear wing (team setup).</summary>
    public void SetOurWing(bool low)
    {
        cars[0].lowWing = low;
        cars[1].lowWing = low;
    }

    public void Start() => started = true;

    /// <summary>One car's share of n sets the two cars split, for planning: half, rounded up for both (an odd set counts
    /// for both plans; whoever calls it first gets it. Tried: car 2 rounding down = 0.3 / 1.8 points worse on average).</summary>
    public static int TyreShare(int sets, int car) => (sets + 1) / 2;

    /// <summary>Our cars' starting slicks (the engineer's pick), shown on the setup board.</summary>
    public TyreCompound StartCompound(int car) => startCompound[car];
    readonly TyreCompound[] startCompound = new TyreCompound[2];

    // With a tyre allocation the engineer plans the starting set: the slick that makes the cheapest race on this car's
    // half of the team's slick sets.
    TyreCompound PlanStart(int car, TyreCompound fallback)
    {
        var tt = teamTyres[0];
        int[] have = new int[3];
        for (int k = 0; k < 3; k++) have[k] = TyreShare(tt.NewSets((TyreCompound)k), car);
        return new TyrePlanner(tuning).BestStart(laps, have, 0f, tuning.WingWear(false), tuning.pitCostEstimate, fallback);
    }

    TeamTyres Team(RaceCar c) => teamTyres[Mathf.Clamp(c.entry.team, 0, teamTyres.Length - 1)];

    // The wanted compound if the team still has a new set, else the nearest one it has (same tyre class first);
    // the set is taken from the allocation. Nothing left: the wanted one (it runs what it has; reports show it).
    TyreCompound TakeAvailable(TeamTyres t, TyreCompound want)
    {
        if (t.TakeSet(want)) return want;
        foreach (var alt in Alternatives(want)) if (t.TakeSet(alt)) return alt;
        return want;
    }

    static readonly TyreCompound[] SlickOrder = { TyreCompound.Medium, TyreCompound.Hard, TyreCompound.Soft };
    static System.Collections.Generic.IEnumerable<TyreCompound> Alternatives(TyreCompound want)
    {
        if (want == TyreCompound.Inter) yield return TyreCompound.Wet;
        else if (want == TyreCompound.Wet) yield return TyreCompound.Inter;
        else foreach (var s in SlickOrder) if (s != want) yield return s;
    }

    float R() => (float)rng.NextDouble();

    float Gaussian()
    {
        double u1 = 1.0 - rng.NextDouble(), u2 = rng.NextDouble();
        return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2));
    }

    // ---------------------------------------------------------------- tyres

    public void SetTyres(RaceCar c, TyreCompound all)
    {
        for (int k = 0; k < 4; k++) { c.tyres[k] = all; c.wear[k] = 0f; }
        c.tyreLaps = 0f;
        RefreshTyres(c);
    }

    void RefreshTyres(RaceCar c)
    {
        // Most common compound (ties: the first), and whether the set is mixed.
        int best = 0, bestCount = 0;
        c.mixed = false;
        for (int k = 0; k < 4; k++)
        {
            int count = 0;
            for (int j = 0; j < 4; j++) if (c.tyres[j] == c.tyres[k]) count++;
            if (count > bestCount) { bestCount = count; best = k; }
            if (c.tyres[k] != c.tyres[0]) c.mixed = true;
        }
        c.compound = c.tyres[best];
    }

    void NewStint(RaceCar c)
    {
        c.wearThreshold = Mathf.Lerp(tuning.aiWearThreshold.x, tuning.aiWearThreshold.y, R());
        c.weatherDelay = rng.Next(0, tuning.aiWeatherDelayMax + 1);
        c.pitGreed = Mathf.Lerp(0.7f, 1.2f, R());      // how sure this team wants to be that a stop pays
        c.weatherWait = 0;
    }

    /// <summary>Race-s per lap for this car right now.</summary>
    public float LapTime(RaceCar c, float wetness)
    {
        float t = 0f;
        for (int k = 0; k < 4; k++)
            t += tuning.compoundPace[(int)c.tyres[k]] + tuning.WearPenalty(c.tyres[k], c.wear[k]) + tuning.WetPenalty(c.tyres[k], wetness);
        t = tuning.baseLap + c.entry.pace + t * 0.25f + c.noise;
        if (c.mixed) t += tuning.mixedCompoundPace;
        if (c.wingDamaged) t += tuning.damagedWingPace;
        t += tuning.WingPace(c.lowWing, wetness);
        t += c.flapPace + tuning.DebrisLoss(c.debris, (float)(c.progress - c.stintStart));
        return t;
    }

    // ---------------------------------------------------------------- tick

    public void Tick(float dt)
    {
        if (!started || finished) return;
        time += dt;
        weather.Tick((float)time, dt);
        float wet = weather.Wetness;
        if (SafetyCarPlanned && !scDone && !SafetyCarOut && Leader.progress >= scDeployAt) DeploySafetyCar();

        // Under the safety car the cars are moved leader first, each one behind the one ahead of it (no overtaking);
        // otherwise in entry order (as before the safety car existed: same random draws, same races).
        bool sc = SafetyCarOut;
        float scSpeed = 1f / (tuning.baseLap * tuning.scLapFactor), catchSpeed = 1f / (tuning.baseLap * tuning.scCatchUpFactor);
        RaceCar ahead = null;
        if (sc) SafetyCarOnTrack = false;
        for (int n = 0; n < cars.Length; n++)
        {
            var c = cars[sc ? order[n] : n];
            if (c.finished) continue;

            if (c.phase == RaceCar.Phase.PitLane) TickPit(c, dt);
            else
            {
                c.lapTimeNow = LapTime(c, wet);
                float speed = 1f / c.lapTimeNow;
                if (sc) speed = TrainSpeed(c, ahead, scSpeed, catchSpeed);
                else if (c.incidentLoss > 0f) { speed *= 0.5f; c.incidentLoss -= dt * 0.5f; }
                float dp = dt * speed;
                if (sc && ahead != null && ahead.progress - c.progress < 0.5)
                {
                    double cap = ahead.progress - MinTrainGap / tuning.baseLap;
                    if (c.progress + dp > cap) dp = (float)Math.Max(0.0, cap - c.progress);
                }
                if (sc)
                {
                    c.lapTimeNow = 1f / speed;
                    if (ahead == null)
                    {
                        // The safety car itself, just ahead of the first car; it pulls off before the restart.
                        SafetyCarProgress = c.progress + dp + 0.012;
                        float lf = (float)(SafetyCarProgress - Math.Floor(SafetyCarProgress));
                        SafetyCarOnTrack = SafetyCar == SafetyCarState.Out || lf < circuit.PitEntryFraction - 0.03f;
                    }
                }
                c.progress += dp;
                c.tyreLaps += dp;
                float wearScale = tuning.WingWear(c.lowWing) * (sc ? tuning.scWear : 1f);
                for (int k = 0; k < 4; k++)
                    c.wear[k] += dp / tuning.compoundLife[(int)c.tyres[k]] * tuning.WearMultiplier(c.tyres[k], wet) * wearScale;

                if (c.progress > 0)
                {
                    float frac = (float)(c.progress - Math.Floor(c.progress));
                    if (!c.decided && frac >= DecisionFraction)
                    {
                        c.decided = true;
                        if (c.aiStrategy) Decide(c, wet);
                    }
                    if (c.pitRequested && frac >= circuit.PitEntryFraction && c.progress >= c.pitAtProgress - 1e-4)
                    {
                        if (c.ours && BoxBusy(c)) PostponePit(c); else EnterPit(c);
                    }
                }
            }
            while (!c.finished && c.progress >= c.lapsDone + 1) CrossLine(c);
            if (sc && !c.finished && !c.InPit) ahead = c;
        }

        if (leaderFinished && !finished)
        {
            bool timeout = time > leaderFinishTime + tuning.finishTimeout * tuning.baseLap;
            bool all = true;
            for (int i = 0; i < cars.Length; i++)
            {
                if (cars[i].finished) continue;
                if (timeout) Finish(cars[i], time); else all = false;
            }
            if (all) { finished = true; Sort(); RaceFinished?.Invoke(); return; }
        }
        Sort();
    }

    void CrossLine(RaceCar c)
    {
        c.lapsDone++;
        c.decided = false;
        if (SafetyCarOut && c.index == order[0])
        {
            if (SafetyCar == SafetyCarState.Out && c.lapsDone >= scInLap) { SafetyCar = SafetyCarState.InThisLap; SafetyCarInThisLap?.Invoke(); }
            else if (SafetyCar == SafetyCarState.InThisLap && c.lapsDone >= scGreenLap) EndSafetyCar();
        }
        float lap = (float)(time - c.lapStart);
        if (c.lapsDone > 1 && !c.InPit && lap < c.bestLap) c.bestLap = lap;
        c.lapStart = time;
        c.noise = Gaussian() * tuning.lapNoise;

        if (!leaderFinished && c.lapsDone >= laps) { leaderFinished = true; leaderFinishTime = time; }
        if (leaderFinished) { Finish(c, time); LapCompleted?.Invoke(c); return; }

        if (c.ours)
        {
            // Contact: a damaged front wing (not on the last laps, where a stop can't pay back).
            if (!c.wingDamaged && !c.InPit && c.lapsDone < laps - 1 && R() < tuning.wingDamageChance)
            {
                c.wingDamaged = true;
                WingDamaged?.Invoke(c);
            }
        }
        else if (R() < tuning.aiIncidentChance)
            c.incidentLoss = Mathf.Lerp(tuning.aiIncidentLoss.x, tuning.aiIncidentLoss.y, R());
        LapCompleted?.Invoke(c);
    }

    void Finish(RaceCar c, double at)
    {
        c.finished = true;
        c.finishTime = at;
        finishedCount++;
        CarFinished?.Invoke(c);
    }

    // ---------------------------------------------------------------- safety car

    const float MinTrainGap = 0.3f;        // s (tower gap): closest a car gets to the one ahead behind the safety car

    /// <summary>Tests / dev: bring the safety car out now for `n` laps (once per race; ignored if it already came).</summary>
    public void DeploySafetyCarNow(int n = 2)
    {
        if (scDone || SafetyCarOut || !started || finished) return;
        SafetyCarPlanned = true;
        scLapsPlanned = Mathf.Max(1, n);
        DeploySafetyCar();
    }

    void DeploySafetyCar()
    {
        var lead = Leader;
        SafetyCar = SafetyCarState.Out;
        scInLap = lead.lapsDone + scLapsPlanned - 1;
        scGreenLap = lead.lapsDone + scLapsPlanned;
        SafetyCarLap = lead.lapsDone + 1;
        SafetyCarDeployTime = time;
        SafetyCarProgress = lead.progress + 0.012;
        SafetyCarOnTrack = true;
        for (int i = 0; i < cars.Length; i++) { cars[i].incidentLoss = 0f; SafetyCarReact(cars[i]); }
        SafetyCarDeployed?.Invoke();
        if (lead.lapsDone >= scInLap) { SafetyCar = SafetyCarState.InThisLap; SafetyCarInThisLap?.Invoke(); }
    }

    void EndSafetyCar()
    {
        SafetyCar = SafetyCarState.None;
        SafetyCarOnTrack = false;
        scDone = true;
        SafetyCarEndTime = time;
        SafetyCarEnded?.Invoke();
    }

    // Behind the safety car: the first car runs at its pace; the others close up to ~scGap behind the car ahead, at
    // most at scCatchUpFactor pace (a car a lap down doesn't chase the one a lap ahead).
    float TrainSpeed(RaceCar c, RaceCar ahead, float scSpeed, float maxSpeed)
    {
        if (ahead == null) return scSpeed;
        float d = (float)(ahead.progress - c.progress);
        if (d >= 0.5f) return scSpeed;
        float gap = d * tuning.baseLap;
        if (gap <= tuning.scGap) return scSpeed * Mathf.Clamp(gap / tuning.scGap, 0.85f, 1f);
        return Mathf.Min(maxSpeed, scSpeed * (1f + 0.25f * (gap - tuning.scGap)));
    }

    // AI teams: a cheap stop for a car on used tyres (each with its own idea of "used"), when it still pays.
    void SafetyCarReact(RaceCar c)
    {
        if (!c.aiStrategy || c.finished || c.InPit || c.pitRequested) return;
        float threshold = Mathf.Lerp(tuning.scAiPitWear.x, tuning.scAiPitWear.y, R());
        bool considers = R() < tuning.scAiPitChance;
        int lapsLeft = laps - (c.lapsDone + 1);
        if (!considers || lapsLeft < 2 || c.WearMax < threshold) return;
        float wet = weather.Wetness;
        int best = tuning.BestClass(wet), cls = RaceTuning.TyreClass(c.compound);
        var next = PickCompound(cls == best ? cls : best, lapsLeft, cls != best);
        if (StopSaves(c, next, c.WearMax, lapsLeft, wet) > PitCost * c.pitGreed) RequestPit(c, next);
    }

    // ---------------------------------------------------------------- strategy (AI, and our cars in headless runs)

    void Decide(RaceCar c, float wet)
    {
        int lapsLeft = laps - (c.lapsDone + 1);            // laps still to run after this one
        if (lapsLeft < 1 || c.pitRequested) return;

        int best = tuning.BestClass(wet), cls = RaceTuning.TyreClass(c.compound);
        float wear = c.WearMax;
        if (cls != best)
        {
            if (++c.weatherWait > c.weatherDelay)
            {
                var rain = PickCompound(best, lapsLeft, true);
                if (StopSaves(c, rain, wear, lapsLeft, wet) > PitCost * c.pitGreed) { RequestPit(c, rain); return; }
            }
        }
        else c.weatherWait = 0;

        if (wear >= c.wearThreshold)
        {
            var next = PickCompound(cls == best ? cls : best, lapsLeft, false);
            if (StopSaves(c, next, wear, lapsLeft, wet) > PitCost * c.pitGreed) RequestPit(c, next);
        }
    }

    /// <summary>A believable compound for a tyre class: rain tyres can be misjudged, slicks follow the laps left.</summary>
    public TyreCompound PickCompound(int tyreClass, int lapsLeft, bool canMisjudge)
    {
        if (tyreClass != 0)
        {
            bool inter = tyreClass == 1;
            if (canMisjudge && R() < tuning.aiWrongRainTyre) inter = !inter;
            return inter ? TyreCompound.Inter : TyreCompound.Wet;
        }
        // Mostly the cheapest slick for the laps left; sometimes another one (teams don't all agree).
        var slick = tuning.BestSlick(lapsLeft);
        return R() < 0.7f ? slick : (TyreCompound)rng.Next(0, 3);
    }

    /// <summary>Race-s saved over the rest of the race by fitting `next` instead of staying on the current tyres
    /// (before the cost of the stop itself).</summary>
    public float StopSaves(RaceCar c, TyreCompound next, float wearAtEntry, int lapsAfter, float wetness, float nextWear = 0f) =>
        tuning.StintCost(c.compound, wearAtEntry, lapsAfter, wetness, tuning.WingWear(c.lowWing))
        - tuning.StintCost(next, nextWear, lapsAfter, wetness, tuning.WingWear(c.lowWing))
        + (c.wingDamaged ? tuning.damagedWingPace * lapsAfter : 0f);

    /// <summary>The car will enter the pit lane the next time it reaches the entry, or at the entry at atProgress
    /// (laps covered) when the stop is called ahead of time.</summary>
    public void RequestPit(RaceCar c, TyreCompound next, double atProgress = 0)
    {
        c.pitRequested = true;
        c.nextCompound = next;
        c.pitAtProgress = atProgress;
    }

    /// <summary>The first pit entry (in laps covered) that is at least `ahead` laps away from the car.</summary>
    public double NextPitEntry(RaceCar c, float ahead)
    {
        double e = Math.Floor(c.progress + ahead - circuit.PitEntryFraction) + circuit.PitEntryFraction;
        while (e < c.progress + ahead - 0.02) e += 1.0;
        return e;
    }

    public void CancelPit(RaceCar c) => c.pitRequested = false;

    // ---------------------------------------------------------------- pit lane

    // Our other car is on its way into the box or still standing in it (once released, the box is free again).
    bool BoxBusy(RaceCar c)
    {
        var other = cars[1 - c.index];
        return other.InPit && (other.externalPit ? !other.released : other.pitU <= 0.5f);
    }

    // No queueing behind our other car: stay out and come in a lap later (dropped when no lap would be left after it).
    void PostponePit(RaceCar c)
    {
        c.pitAtProgress = Math.Floor(c.progress) + circuit.PitEntryFraction + 1.0;
        if (laps - ((int)Math.Floor(c.pitAtProgress) + 1) < 1)
        {
            c.pitRequested = false;
            c.nextUsedSet = null;
            c.flapCall = 0;
        }
        PitPostponed?.Invoke(c);
    }

    /// <summary>Will the safety car still be out when car c gets to `progress` (laps covered)?</summary>
    public bool SafetyCarOutAt(RaceCar c, double progress) =>
        SafetyCarOut && progress + (Leader.progress - c.progress) < scGreenLap;

    void EnterPit(RaceCar c)
    {
        c.phase = RaceCar.Phase.PitLane;
        c.pitRequested = false;
        c.pitEntryProgress = Math.Floor(c.progress) + circuit.PitEntryFraction;
        c.pitStart = time;
        c.pitElapsed = 0f;
        c.pitU = 0f;
        c.released = false;
        c.penaltyHold = 0f;
        c.externalPit = c.ours && !autoCrew;
        if (SafetyCarOut && !c.ours) AiScStops++;
        if (c.ours)
        {
            // Sidepod debris picked up on track, found at the stop.
            bool hit = taskRng.NextDouble() < tuning.debrisChance;
            int pieces = taskRng.Next(tuning.debrisPieces.x, tuning.debrisPieces.y + 1);
            int side = taskRng.Next(0, 2);
            c.debrisIncoming = hit ? pieces : 0;
            c.debrisSide = side;
        }
        if (!c.externalPit) TakeStopTyres(c);
        if (c.externalPit) PitEntry?.Invoke(c);
        else if (c.ours)
        {
            // Automatic crew (headless): the tasks take a little time when done; not done, old tyres left in the box
            // cost the TYRE IN BOX penalty from the second stop on.
            c.pitStationary = tuning.autoCrewStationary;
            if (tuning.autoCrewTasks) c.pitStationary += tuning.autoCrewTaskTime * ((c.flapCall != 0 ? 1 : 0) + c.debrisIncoming);
            else if (c.stops > 0) c.pitStationary += tuning.tyreInBoxPenalty * tuning.tyreInBoxMax;
        }
        else c.pitStationary = Mathf.Lerp(tuning.aiStationary.x, tuning.aiStationary.y, R());
    }

    // Automatic stops (AI, our cars headless): the tyres for this stop come out of the allocation, or a used set.
    void TakeStopTyres(RaceCar c)
    {
        var t = Team(c);
        if (c.nextUsedSet != null)
        {
            ourUsedSets.Remove(c.nextUsedSet);
            c.nextUsedWear = c.nextUsedSet.wear;
            c.nextUsedSet = null;
            ourUsedStops++;
            return;
        }
        c.nextUsedWear = 0f;
        if (t.TakeSet(c.nextCompound)) return;
        foreach (var alt in Alternatives(c.nextCompound))
            if (RaceTuning.TyreClass(alt) == RaceTuning.TyreClass(c.nextCompound) && t.TakeSet(alt)) { c.nextCompound = alt; if (!c.ours) aiSwitched++; return; }
        // Out of new sets in that class: a used one (ours: the least worn we kept; AI: a typical used set).
        if (c.ours)
        {
            UsedSet best = null;
            foreach (var u in ourUsedSets)
                if (RaceTuning.TyreClass(u.compound) == RaceTuning.TyreClass(c.nextCompound) && (best == null || u.wear < best.wear)) best = u;
            if (best != null) { ourUsedSets.Remove(best); c.nextCompound = best.compound; c.nextUsedWear = best.wear; ourUsedStops++; return; }
        }
        c.nextUsedWear = tuning.aiUsedSetWear;
        if (c.ours) ourUsedStops++; else aiUsedStops++;
    }

    void TickPit(RaceCar c, float dt)
    {
        if (c.externalPit)
        {
            // The real car drives pitU (SetPitU); after the release it serves its penalty at the exit.
            if (c.released && c.pitU >= 1f)
            {
                c.penaltyHold -= dt;
                if (c.penaltyHold <= 0f) ExitPit(c);
            }
        }
        else
        {
            c.pitElapsed += dt;
            float half = tuning.aiPitLane * 0.5f, e = c.pitElapsed;
            if (e < half) c.pitU = 0.5f * e / half;
            else if (e < half + c.pitStationary) c.pitU = 0.5f;
            else c.pitU = 0.5f + 0.5f * (e - half - c.pitStationary) / half;
            if (c.pitU >= 1f)
            {
                // Ours (headless): the set coming off is kept as a used set.
                if (c.ours) ourUsedSets.Add(new UsedSet { compound = c.compound, wear = c.WearAverage });
                SetTyres(c, c.ours && autoCrewSlicksInRain && c.nextCompound.IsGrooved() ? TyreCompound.Medium : c.nextCompound);
                if (c.nextUsedWear > 0f) for (int k = 0; k < 4; k++) c.wear[k] = c.nextUsedWear;
                c.stintUsed = c.nextUsedWear > 0.02f;
                c.nextUsedWear = 0f;
                c.wingDamaged = false;
                if (c.ours)
                {
                    bool done = tuning.autoCrewTasks;
                    FinishTasks(c, done, done ? Mathf.Clamp(c.flap + c.flapCall, -3, 3) : c.flap, done ? 0 : c.debrisIncoming);
                }
                ExitPit(c);
            }
        }
        if (c.InPit) c.progress = c.pitEntryProgress + pitSpan * Mathf.Clamp01(c.pitU);
    }

    void ExitPit(RaceCar c)
    {
        c.phase = RaceCar.Phase.Racing;
        c.progress = c.pitEntryProgress + pitSpan;
        c.pitU = 1f;
        c.stops++;
        c.pitTime += (float)(time - c.pitStart);
        c.lastPitTime = (float)(time - c.pitStart);
        c.externalPit = false;
        NewStint(c);
    }

    /// <summary>Where the real car is in the pit lane (0 entry, 0.5 box, 1 exit). Only while its stop is external.</summary>
    public void SetPitU(RaceCar c, float u)
    {
        if (c.InPit && c.externalPit) c.pitU = Mathf.Max(c.pitU, Mathf.Clamp01(u));
    }

    // Crew tasks at the end of a stop: flap result for the stint (only when one was called), debris left in.
    void FinishTasks(RaceCar c, bool flapDone, int flapSetting, int debrisLeft)
    {
        if (c.flapCall != 0)
        {
            c.flapPace = flapDone ? -tuning.flapBonus : tuning.flapPenalty;
            if (!flapDone) c.flapsMissed++;
        }
        else c.flapPace = 0f;
        c.flap = Mathf.Clamp(flapSetting, -3, 3);
        c.flapCall = 0;
        c.debris = Mathf.Max(0, debrisLeft);
        c.debrisLeftTotal += c.debris;
        c.debrisIncoming = 0;
        c.stintStart = c.pitEntryProgress + pitSpan;
    }

    /// <summary>The real crew released the car: what is on each corner now (and whether that wheel is a new one),
    /// the wing state and the penalty seconds to serve; the crew tasks (flap change made?, the wing's flap setting,
    /// debris pieces left in the sidepod).</summary>
    public void CompleteStop(RaceCar c, TyreCompound[] fitted, bool[] isNew, bool wingDamaged, float penalty,
                             bool flapDone = false, int flapSetting = 0, int debrisLeft = 0, float[] fittedWear = null)
    {
        if (!c.InPit || !c.externalPit) return;
        bool anyOld = false;
        c.stintUsed = false;
        for (int k = 0; k < 4; k++)
        {
            if (isNew[k])
            {
                c.tyres[k] = fitted[k];
                c.wear[k] = fittedWear != null ? Mathf.Max(0f, fittedWear[k]) : 0f;   // a used wheel keeps its wear
                if (c.wear[k] > 0.02f) c.stintUsed = true;
            }
            else { anyOld = true; c.stintUsed = true; }
        }
        if (!anyOld) c.tyreLaps = 0f;
        RefreshTyres(c);
        c.wingDamaged = wingDamaged;
        FinishTasks(c, flapDone, flapSetting, debrisLeft);
        c.released = true;
        c.penaltyHold = penalty + tuning.pitLaneLossExtra;
    }

    // ---------------------------------------------------------------- order

    // a is ahead of b
    bool Ahead(RaceCar a, RaceCar b)
    {
        if (leaderFinished)
        {
            int la = a.finished ? a.lapsDone : a.lapsDone + 1, lb = b.finished ? b.lapsDone : b.lapsDone + 1;
            if (la != lb) return la > lb;
            if (a.finished != b.finished) return a.finished;
            if (a.finished) return a.finishTime < b.finishTime;
        }
        return a.progress > b.progress;
    }

    void Sort()
    {
        for (int i = 1; i < order.Length; i++)      // insertion sort: the order barely changes between ticks
        {
            int v = order[i], j = i - 1;
            while (j >= 0 && Ahead(cars[v], cars[order[j]])) { order[j + 1] = order[j]; j--; }
            order[j + 1] = v;
        }
        var lead = cars[order[0]];
        for (int i = 0; i < order.Length; i++)
        {
            var c = cars[order[i]];
            c.position = i + 1;
            if (c.finished && lead.finished)
            {
                c.lapsDown = lead.lapsDone - c.lapsDone;
                c.gap = (float)(c.finishTime - lead.finishTime);
            }
            else
            {
                float d = (float)(lead.progress - c.progress);
                c.lapsDown = d >= 1f ? (int)d : 0;
                c.gap = d * tuning.baseLap;
            }
        }
    }

    public int Points(RaceCar c) => c.position <= tuning.points.Length ? tuning.points[c.position - 1] : 0;
}
