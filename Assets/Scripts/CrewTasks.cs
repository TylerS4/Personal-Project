using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// The extra crew jobs around a stop (roadmap prompt 10), per car:
/// - Front wing flap: a called change of n clicks (CallFlap). When the car is parked the target setting is fixed
///   (the arrival wing's setting + n, within -3..+3); FlapDone = the fitted wing shows the target at the release.
/// - Sidepod debris: SpawnDebris puts pieces in an inlet (SidepodDebris); announced when the car is parked.
/// - Used tyres: TyresInBox counts old wheels lying in our box area (x boxX, z boxZ) - the race checks it as each car
///   parks ("TYRE IN BOX").
/// Practice: the debug panel's FLAP / DEBRIS buttons call PracticeFlap / PracticeDebris on the car in the box; the
/// practice pit board shows the flap call.
/// </summary>
public class CrewTasks : MonoBehaviour
{
    [SerializeField] PitBox box;
    [SerializeField] PitStrategy strategy;             // practice board note
    [SerializeField] Vector2 boxX = new Vector2(-7f, 7f);
    [SerializeField] Vector2 boxZ = new Vector2(-4f, 3.2f);

    class Task
    {
        public int flapCall;                           // clicks asked for (0 = none)
        public int? flapTarget;                        // setting to reach, fixed when the car is parked
        public int lastFlapSetting;
        public bool lastFlapDone, lastHadFlap;
        public int lastDebrisLeft;
        public int pendingDebris, pendingSide;         // practice: debris asked for before the car parked
    }

    readonly Dictionary<PitCarController, Task> tasks = new Dictionary<PitCarController, Task>();

    /// <summary>A flap change was called (car, clicks).</summary>
    public event Action<PitCarController, int> FlapCalled;
    /// <summary>A parked car has debris in a sidepod (car, side 0 left / 1 right, pieces).</summary>
    public event Action<PitCarController, int, int> DebrisFound;

    Task Of(PitCarController car)
    {
        if (!tasks.TryGetValue(car, out var t)) tasks[car] = t = new Task();
        return t;
    }

    void OnEnable() { box.Arrived += OnArrived; box.Departed += OnDeparted; }
    void OnDisable() { box.Arrived -= OnArrived; box.Departed -= OnDeparted; }

    // ---------------------------------------------------------------- flap

    public void CallFlap(PitCarController car, int clicks)
    {
        var t = Of(car);
        t.flapCall = clicks;
        t.flapTarget = null;
        if (car.State == PitCarController.CarState.Stopped) ResolveTarget(car, t);
        FlapCalled?.Invoke(car, clicks);
        UpdatePracticeBoard();
    }

    /// <summary>The fitted front wing's flap setting (0 without a wing / on the damaged wing).</summary>
    public static int Setting(PitCarController car)
    {
        var w = car.FrontWing.Wing != null ? car.FrontWing.Wing.GetComponent<WingFlap>() : null;
        return w != null ? w.Setting : 0;
    }

    public static WingFlap Flap(PitCarController car) => car.FrontWing.Wing != null ? car.FrontWing.Wing.GetComponent<WingFlap>() : null;

    /// <summary>Arrival from the race: the wing comes in on the sim car's setting.</summary>
    public void SetArrivalFlap(PitCarController car, int setting)
    {
        var w = Flap(car);
        if (w != null) w.Set(setting);
    }

    void ResolveTarget(PitCarController car, Task t)
    {
        if (t.flapCall == 0) return;
        t.flapTarget = Mathf.Clamp(Setting(car) + t.flapCall, WingFlap.Min, WingFlap.Max);
    }

    public int FlapCall(PitCarController car) => Of(car).flapCall;
    public int? FlapTarget(PitCarController car) => Of(car).flapTarget;
    public bool FlapDone(PitCarController car)
    {
        var t = Of(car);
        return t.flapTarget.HasValue && Flap(car) != null && Flap(car).Setting == t.flapTarget.Value;
    }

    /// <summary>The last stop's result for this car (read by the race after the release).</summary>
    public bool LastHadFlap(PitCarController car) => Of(car).lastHadFlap;
    public bool LastFlapDone(PitCarController car) => Of(car).lastFlapDone;
    public int LastFlapSetting(PitCarController car) => Of(car).lastFlapSetting;
    public int LastDebrisLeft(PitCarController car) => Of(car).lastDebrisLeft;

    // ---------------------------------------------------------------- debris

    public void SpawnDebris(PitCarController car, int pieces, int side)
    {
        if (car.Debris == null || pieces <= 0) return;
        car.Debris.Spawn(pieces, side);
        if (car.State == PitCarController.CarState.Stopped) DebrisFound?.Invoke(car, side, pieces);
    }

    public int DebrisCount(PitCarController car) => car.Debris != null ? car.Debris.Count : 0;

    // ---------------------------------------------------------------- used tyres

    /// <summary>Old wheels (used, not in a socket or a hand) lying in our box area.</summary>
    public int TyresInBox()
    {
        int n = 0;
        foreach (var w in FindObjectsByType<WheelInfo>(FindObjectsSortMode.None))
        {
            if (!w.used || w.GetComponent<XRGrabInteractable>().isSelected) continue;
            var p = w.transform.position;
            if (p.x > boxX.x && p.x < boxX.y && p.z > boxZ.x && p.z < boxZ.y && p.y < 1.5f) n++;
        }
        return n;
    }

    // ---------------------------------------------------------------- stop start / end

    void OnArrived(PitCarController car)
    {
        var t = Of(car);
        ResolveTarget(car, t);
        if (t.pendingDebris > 0 && car.Debris != null) { car.Debris.Spawn(t.pendingDebris, t.pendingSide); t.pendingDebris = 0; }
        if (DebrisCount(car) > 0) DebrisFound?.Invoke(car, car.Debris.Side, DebrisCount(car));
        UpdatePracticeBoard();
    }

    // Record the stop's result now, clear the call a frame later (the race reads it on the same release).
    void OnDeparted(PitCarController car)
    {
        var t = Of(car);
        t.lastHadFlap = t.flapCall != 0;
        t.lastFlapDone = FlapDone(car);
        t.lastFlapSetting = Setting(car);
        t.lastDebrisLeft = DebrisCount(car);
        if (t.lastHadFlap || t.lastDebrisLeft > 0)
            Debug.Log($"[Tasks] Car {car.CarNumber} released: flap {(t.lastHadFlap ? (t.lastFlapDone ? "DONE" : "MISSED") : "-")} " +
                      $"(setting {WingFlap.Text(t.lastFlapSetting)}{(t.flapTarget.HasValue ? ", target " + WingFlap.Text(t.flapTarget.Value) : "")}), " +
                      $"debris left {t.lastDebrisLeft}");
        StartCoroutine(ClearNextFrame(t));
    }

    IEnumerator ClearNextFrame(Task t)
    {
        yield return null;
        t.flapCall = 0;
        t.flapTarget = null;
        UpdatePracticeBoard();
    }

    // ---------------------------------------------------------------- practice (debug panel)

    [ContextMenu("Practice: Flap Call")]
    public void PracticeFlap()
    {
        var car = box.Active;
        int setting = car.State == PitCarController.CarState.Stopped ? Setting(car) : 0;
        int clicks = UnityEngine.Random.Range(1, 3) * (UnityEngine.Random.value < 0.5f ? 1 : -1);
        if (setting + clicks > WingFlap.Max || setting + clicks < WingFlap.Min) clicks = -clicks;
        CallFlap(car, clicks);
    }

    [ContextMenu("Practice: Debris")]
    public void PracticeDebris()
    {
        var car = box.Active;
        int n = UnityEngine.Random.Range(1, 4), side = UnityEngine.Random.Range(0, 2);
        if (car.State == PitCarController.CarState.Stopped) SpawnDebris(car, n, side);
        else { var t = Of(car); t.pendingDebris = n; t.pendingSide = side; }   // the next car to park brings it
    }

    void UpdatePracticeBoard()
    {
        if (strategy == null || box.Active == null) return;
        var t = Of(box.Active);
        strategy.SetTaskNote(t.flapCall == 0 ? null
            : "FLAP " + WingFlap.Text(t.flapCall) + (t.flapTarget.HasValue ? " (TO " + WingFlap.Text(t.flapTarget.Value) + ")" : ""));
    }
}
