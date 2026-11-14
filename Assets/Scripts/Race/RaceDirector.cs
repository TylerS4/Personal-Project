using System;
using UnityEngine;
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Runs the race: owns the RaceSim and ticks it with the race clock (compression x pit slow-down x dev speed).
/// PrepareRace puts the field on the grid, StartRace is lights out, EndRace drops the sim (back to practice).
/// While one of our cars is stopped in the box or queued behind it, the whole race runs at the pit slow factor, so
/// a faster stop loses less race time. Screens read Sim (null = no race).
/// Editor: T toggles the sim speed 1x / 4x.
/// </summary>
public class RaceDirector : MonoBehaviour
{
    [SerializeField] RaceTuning tuning;

    public RaceTuning Tuning => tuning;
    public RaceSim Sim { get; private set; }
    public bool ShortRace { get; private set; }
    public bool Racing => Sim != null && Sim.started && !Sim.finished;

    /// <summary>Dev speed-up (1 or tuning.devFastFactor).</summary>
    public float DevSpeed { get; set; } = 1f;

    /// <summary>Our cars' stops are done by the sim's automatic crew (no real pit box wired / headless-style runs).</summary>
    public bool AutoCrew { get; set; } = true;

    /// <summary>True while a real stop is holding the race back (set by the pit box logic).</summary>
    public bool PitSlow { get; set; }

    /// <summary>Race seconds per real second right now.</summary>
    public float TimeScale => Sim == null ? 0f
        : tuning.Compression(ShortRace) * (PitSlow ? tuning.pitSlowFactor : 1f) * DevSpeed;

    public event Action RacePrepared;      // sim created, cars on the grid
    public event Action RaceStarted;
    public event Action RaceFinished;      // every car classified
    public event Action RaceCleared;       // sim dropped

    const float MaxStep = 0.5f;            // race-s per sim step

    public void PrepareRace(bool shortRace, int seed)
    {
        ShortRace = shortRace;
        Sim = new RaceSim(tuning, tuning.Laps(shortRace), seed) { autoCrew = AutoCrew };
        Sim.RaceFinished += OnSimFinished;
        PitSlow = false;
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
        Sim = null;
        PitSlow = false;
        RaceCleared?.Invoke();
    }

    void OnSimFinished()
    {
        var a = Sim.cars[0]; var b = Sim.cars[1];
        Debug.Log($"[Race] Finished in {Sim.time:0} race-s: car 1 P{a.position}, car 2 P{b.position}");
        RaceFinished?.Invoke();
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
