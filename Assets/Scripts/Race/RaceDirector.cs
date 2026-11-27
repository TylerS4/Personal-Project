using System;
using UnityEngine;
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Runs the race: owns the RaceSim and ticks it with the race clock (compression x pit slow-down x dev speed).
/// PrepareRace puts the field on the grid, StartRace is lights out, EndRace drops the sim (back to practice).
/// Link to the real pit box: when one of our sim cars enters the pit lane, the real F1Car is sent in on the tyres
/// and wing the sim car has; while it is stopped (or queued behind the other one) the whole race runs at the pit
/// slow factor, so a faster stop loses less race time; at the release, what was fitted, the wing and the stop
/// timer's penalties go back into the sim, with the crew tasks (flap change, debris left); the damaged wing is
/// cleared and the spare refilled. Used wheels and the cart are only cleared automatically on Easy: otherwise old
/// wheels on the floor when a car parks are a TYRE IN BOX mistake (CrewTasks).
/// Screens read Sim (null = no race). Editor: T toggles the sim speed 1x / 4x.
/// </summary>
public class RaceDirector : MonoBehaviour
{
    [SerializeField] RaceTuning tuning;

    [Header("Real pit box (optional: without it our cars use the sim's automatic crew)")]
    [SerializeField] PitBox box;
    [SerializeField] PitStrategy strategy;
    [SerializeField] PitStopTimer timer;
    [SerializeField] Engineer engineer;
    [SerializeField] UsedTireCart cart;
    [SerializeField] WingStand wingStand;
    [SerializeField] CrewTasks tasks;

    public RaceTuning Tuning => tuning;
    public RaceSim Sim { get; private set; }
    public bool ShortRace { get; private set; }
    public bool Racing => Sim != null && Sim.started && !Sim.finished;

    /// <summary>Dev speed-up (1 or tuning.devFastFactor).</summary>
    public float DevSpeed { get; set; } = 1f;

    /// <summary>Our cars' stops are done by the sim's automatic crew instead of the real box (tests).</summary>
    public bool AutoCrew { get; set; }

    /// <summary>Weather scenario for the next race (-1 = from the tuning / random). Tests and the dev menu.</summary>
    public int ForceScenario { get; set; } = -1;

    /// <summary>True while a real stop is holding the race back.</summary>
    public bool PitSlow { get; private set; }

    /// <summary>Race seconds per real second right now.</summary>
    public float TimeScale => Sim == null ? 0f
        : tuning.Compression(ShortRace) * (PitSlow ? Sim.tuning.pitSlowFactor : ScBoost ? Sim.tuning.scTimeBoost : 1f) * DevSpeed;

    /// <summary>Under the safety car the slow laps run faster in real time, but never while one of our cars is in the
    /// pit lane (its real drive in / stop / drive out costs the same race time as always, so the stop stays cheap).</summary>
    public bool ScBoost => Sim != null && Sim.SafetyCarOut && !Sim.autoCrew && !Sim.cars[0].InPit && !Sim.cars[1].InPit;

    /// <summary>Difficulty the current / last race was prepared at (0 Easy, 1 Normal, 2 Hard; GameSettings.Difficulty).</summary>
    public int Difficulty { get; private set; } = 1;

    /// <summary>Real seconds our cars have stood in the box this race, and how many stops that was.</summary>
    public float TotalStopTime { get; private set; }
    public int StopCount { get; private set; }
    public float BestStop { get; private set; }
    public int MistakeCount { get; private set; }

    public event Action RacePrepared;      // sim created, cars on the grid
    public event Action RaceStarted;
    public event Action RaceFinished;      // every car classified
    public event Action RaceCleared;       // sim dropped
    public event Action<PitStopTimer.StopResult> StopDone;   // one of our real stops finished (race only)

    const float MaxStep = 0.5f;            // race-s per sim step
    readonly TyreCompound[] fitted = new TyreCompound[4];
    readonly bool[] isNew = new bool[4];
    readonly float[] fittedWear = new float[4];
    readonly System.Collections.Generic.List<WheelInfo> usedFront = new System.Collections.Generic.List<WheelInfo>(),
                                                         usedRear = new System.Collections.Generic.List<WheelInfo>();
    float nextUsedScan;

    void OnEnable()
    {
        if (box != null) box.Arrived += OnCarArrived;
        if (timer != null) timer.OnStopFinished.AddListener(OnStopFinished);
        if (engineer != null) engineer.Called += OnCall;
    }

    void OnDisable()
    {
        if (box != null) box.Arrived -= OnCarArrived;
        if (timer != null) timer.OnStopFinished.RemoveListener(OnStopFinished);
        if (engineer != null) engineer.Called -= OnCall;
    }

    // Easy: the called tyres are put on the rack straight away (the player still has to fit them).
    void OnCall(EngineerCall call)
    {
        if (Sim == null || !tuning.Level(Difficulty).rackPrefilled) return;
        if (rack == null) rack = FindFirstObjectByType<TireRackFiller>();
        if (rack != null) rack.FillRack(call.compound);
    }

    TireRackFiller rack;

    public void PrepareRace(bool shortRace, int seed)
    {
        if (Sim != null) EndRace();
        ShortRace = shortRace;
        Difficulty = GameSettings.Difficulty;
        // Easy / Hard race on a runtime copy of the tuning with that level's values (RaceTuning.ForDifficulty).
        var active = tuning.ForDifficulty(Difficulty);
        Sim = new RaceSim(active, active.Laps(shortRace), seed, ForceScenario) { autoCrew = AutoCrew || box == null };
        if (timer != null) timer.PenaltyScale = tuning.Level(Difficulty).penaltyScale;
        Sim.RaceFinished += OnSimFinished;
        Sim.PitEntry += OnPitEntry;
        PitSlow = false;
        TotalStopTime = 0f; StopCount = 0; BestStop = 0f; MistakeCount = 0;
        Debug.Log($"[Race] Prepared: {Sim.laps} laps, seed {seed}, weather scenario {Sim.weather.Scenario}");
        RacePrepared?.Invoke();
    }

    public void StartRace()
    {
        if (Sim == null || Sim.started) return;
        Sim.Start();
        Debug.Log("[Race] Lights out");
        RaceStarted?.Invoke();
    }

    public void EndRace()
    {
        if (Sim == null) return;
        Sim.RaceFinished -= OnSimFinished;
        Sim.PitEntry -= OnPitEntry;
        Sim = null;
        PitSlow = false;
        if (timer != null) timer.PenaltyScale = 1f;
        if (strategy != null) strategy.FreeChoice = false;
        RaceCleared?.Invoke();
    }

    void OnSimFinished()
    {
        var a = Sim.cars[0]; var b = Sim.cars[1];
        Debug.Log($"[Race] Finished in {Sim.time:0} race-s: car 1 P{a.position}, car 2 P{b.position}");
        RaceFinished?.Invoke();
    }

    // ---------------------------------------------------------------- real pit box

    // One of our sim cars turned into the pit lane: the real car comes down the lane on the same tyres and wing.
    void OnPitEntry(RaceCar c)
    {
        var car = box.Cars[c.index];
        if (car.State != PitCarController.CarState.Away) car.SendAway();    // still on its way out from the last stop
        car.SendCarIn(c.tyres, c.wingDamaged, (float[])c.wear.Clone());
        if (tasks != null)
        {
            tasks.SetArrivalFlap(car, c.flap);
            if (c.flapCall != 0) tasks.CallFlap(car, c.flapCall);
            if (c.debrisIncoming > 0) tasks.SpawnDebris(car, c.debrisIncoming, c.debrisSide);
        }
        Debug.Log($"[Race] Car {c.entry.number} into the pits on {c.compound.Upper()}{(c.mixed ? " (mixed)" : "")}" +
                  $"{(c.wingDamaged ? ", damaged wing" : "")}, P{c.position} (t {Time.time:0.0}, race {Sim.time:0})");
    }

    // The car is parked: its call becomes the box's call (the existing compound checks use it).
    void OnCarArrived(PitCarController car)
    {
        if (Sim == null || strategy == null) return;
        // Old wheels still lying in the box (not on Easy, where the box is cleared for you).
        if (tasks != null && !tuning.Level(Difficulty).autoClearUsed) car.ReportTyresInBox(tasks.TyresInBox());
        var call = engineer != null ? engineer.Call(IndexOf(car)) : null;
        strategy.FreeChoice = call != null && call.yourCall;
        if (call != null) strategy.SetCall(call.compound);
    }

    // Released: fitted tyres, wing and penalties go back to the sim; then tidy the box for the next stop.
    void OnStopFinished()
    {
        if (Sim == null) return;
        var car = timer.Car;
        var result = timer.LastResult;
        var c = Sim.cars[IndexOf(car)];
        car.GetFitted(fitted, isNew, fittedWear);
        if (tasks != null)
            Sim.CompleteStop(c, fitted, isNew, car.FrontWing.HasDamagedWing, result.penalty,
                             tasks.FlapDone(car), CrewTasks.Setting(car), tasks.DebrisCount(car), fittedWear);
        else Sim.CompleteStop(c, fitted, isNew, car.FrontWing.HasDamagedWing, result.penalty);
        strategy.FreeChoice = false;

        TotalStopTime += result.time;
        StopCount++;
        if (BestStop <= 0f || result.time < BestStop) BestStop = result.time;
        MistakeCount += result.mistakes.Count;
        Debug.Log($"[Race] Car {c.entry.number} released after {result.time:0.0} s (+{result.penalty:0.0}) on " +
                  $"{c.compound.Upper()}{(c.mixed ? " (mixed)" : "")}, P{c.position} (t {Time.time:0.0}, race {Sim.time:0})");

        if (tuning.Level(Difficulty).autoClearUsed || tasks == null)
        {
            cart.EmptyCart();
            WheelFactory.Instance.ClearUsedLoose();
        }
        wingStand.ClearDamaged();
        wingStand.FillSpare();
        StopDone?.Invoke(result);
    }

    // The engineer's view of our used sets in a real race: the used wheels lying around in the garage (floor, cart, rack;
    // not the ones on a car), grouped per compound into sets of 2 front + 2 rear, least worn first.
    void ScanUsedSets()
    {
        Sim.ourUsedSets.Clear();
        for (int k = 0; k < 5; k++)
        {
            usedFront.Clear(); usedRear.Clear();
            foreach (var w in FindObjectsByType<WheelInfo>(FindObjectsSortMode.None))
            {
                if (!w.used || (int)w.compound != k) continue;
                var g = w.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
                if (g.isSelected && g.interactorsSelecting[0] is Component s && s.GetComponent<WheelCorner>() != null) continue;   // on a car
                (w.size == WheelInfo.WheelSize.Front ? usedFront : usedRear).Add(w);
            }
            usedFront.Sort((a, b) => a.Wear.CompareTo(b.Wear));
            usedRear.Sort((a, b) => a.Wear.CompareTo(b.Wear));
            int sets = Mathf.Min(usedFront.Count, usedRear.Count) / 2;
            for (int i = 0; i < sets; i++)
            {
                float wear = (usedFront[2 * i].Wear + usedFront[2 * i + 1].Wear + usedRear[2 * i].Wear + usedRear[2 * i + 1].Wear) * 0.25f;
                Sim.ourUsedSets.Add(new UsedSet { compound = (TyreCompound)k, wear = wear });
            }
        }
    }

    int IndexOf(PitCarController car)
    {
        for (int i = 0; i < box.Cars.Count; i++) if (box.Cars[i] == car) return i;
        return 0;
    }

    void Update()
    {
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null && kb.tKey.wasPressedThisFrame)
        {
            DevSpeed = DevSpeed > 1f ? 1f : tuning.devFastFactor;
            Debug.Log($"[Race] Sim speed x{DevSpeed:0}");
        }
#endif
        if (Sim == null) return;
        if (box != null && !Sim.autoCrew)
        {
            // The real cars drive the sim cars through the pit lane; the race crawls while the crew is busy.
            for (int i = 0; i < 2; i++)
            {
                var c = Sim.cars[i];
                if (c.InPit && c.externalPit) Sim.SetPitU(c, box.Cars[i].PathU);
            }
            PitSlow = Racing && box.CrewBusy;
            if (Time.unscaledTime >= nextUsedScan) { nextUsedScan = Time.unscaledTime + 1f; ScanUsedSets(); }
        }
        if (!Racing) return;
        float dt = Time.deltaTime * TimeScale;
        while (dt > 0f && Racing)
        {
            float step = Mathf.Min(dt, MaxStep);
            Sim.Tick(step);
            dt -= step;
        }
    }
}
