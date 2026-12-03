using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// Drives the F1 car into the pit box and out again along the CarPath empties:
/// Entry -> TurnIn (straight), TurnIn -> Stop and Stop -> TurnOut (cubic Hermite S-curves, tangents along +X),
/// TurnOut -> Exit (straight). Movement is by distance along a sampled arc-length table.
/// The car arrives with four fresh, tight wheels. The player releases it with the release button (ReleaseLight green
/// = safe); pressing it while unsafe records an UNSAFE penalty and the car stays. Optional auto-release (off by default):
/// once a stop has started, release when all four corners are tight and both jacks are lowered and out.
/// </summary>
// Move the car before XRI updates, so a socketed wheel follows the hub in the same frame (no lag at speed).
[DefaultExecutionOrder(XRInteractionUpdateOrder.k_InteractionManager - 10)]
public class PitCarController : MonoBehaviour
{
    public enum CarState { Away, Arriving, Stopped, Leaving }

    [Header("Path (CarPath empties)")]
    [SerializeField] Transform entry;
    [SerializeField] Transform turnIn;
    [SerializeField] Transform stop;
    [SerializeField] Transform turnOut;
    [SerializeField] Transform exit;

    [Header("Driving")]
    [SerializeField] float cruiseSpeed = 22f;          // m/s, the real 80 km/h pit-lane limit
    [SerializeField] float brakingDistance = 15f;      // constant deceleration from cruise to 0 over this distance
    [SerializeField] float accelerationDistance = 15f; // 0 to cruise over this distance when leaving
    [SerializeField] bool startInBox = true;           // start Stopped on the marker with four tight wheels
    [SerializeField] int carNumber = 1;                // our car 1 or 2 (two cars share the box)
    [SerializeField] Transform queuePoint;             // CarPath/Queue: where a car waits while the box is taken

    [Header("Wheels")]
    [SerializeField] Transform[] hubs;                 // Hub_FL/FR/RL/RR; spinning the hub also spins a socketed wheel
    [SerializeField] float wheelRadius = 0.36f;
    [SerializeField] WheelCorner[] corners;            // FL, FR, RL, RR (front two take front wheels)
    [SerializeField] PitStrategy strategy;             // called compound; the car arrives on a different one
    [SerializeField] FrontWingMount frontWing;         // Mount_FrontWing socket: arrives with a fresh (maybe damaged) wing

    [Header("Wheel change loop")]
    [SerializeField] bool autoReleaseOnWheelFitted = false;  // release by itself when the stop is done (all tight, jacks out)
    [SerializeField] float releaseDelay = 1.0f;

    [Header("Jacks")]
    [SerializeField] JackLever frontJack;
    [SerializeField] JackLever rearJack;
    [SerializeField] Transform jackPointFront;         // F1_Chassis/JackPoint_Front
    [SerializeField] Transform jackPointRear;          // F1_Chassis/JackPoint_Rear

    public UnityEvent OnArrived;
    public UnityEvent OnDeparted;                      // fired when the car is released and starts to leave the box

    public CarState State { get; private set; }
    public int CarNumber => carNumber;

    /// <summary>Counts the car's visits to the box (SendCarIn / ParkInBox). A wheel taken off during a visit can't go
    /// back on this car until the next one (WheelSocketFilter); a used set may be refitted at a later stop.</summary>
    public int Visit { get; private set; }

    /// <summary>Set by the PitBox while another car is in the way: an arriving car stops at the queue point.</summary>
    public bool HoldAtQueue { get; set; }

    /// <summary>Set by the PitBox: furthest this arriving car may drive along the path right now (the car ahead of it in
    /// the pit lane minus a gap); MaxValue = no car ahead.</summary>
    public float FollowLimit { get; set; } = float.MaxValue;

    /// <summary>Standing at the queue point, waiting for the box (double-stack).</summary>
    public bool IsQueued => State == CarState.Arriving && HoldAtQueue && s <= holdDistance && holdDistance - s < 0.05f;

    /// <summary>Metres driven since Entry / past the Stop point (for the box queue).</summary>
    public float PathDistance => s;
    /// <summary>Current speed along the path (m/s): arriving, 0 stopped, accelerating out when leaving.</summary>
    public float Speed => State == CarState.Stopped || State == CarState.Away ? 0f : State == CarState.Arriving ? speed
                        : Mathf.Max(1f, Mathf.Min(cruiseSpeed, Mathf.Sqrt(2f * (cruiseSpeed * cruiseSpeed / (2f * accelerationDistance)) * (s - stopDistance))));
    public float DistancePastStop => s - stopDistance;

    /// <summary>Where the car is in the pit lane for the race map: 0 = entry, 0.5 = box, 1 = exit (stays 1 once gone).</summary>
    public float PathU => State == CarState.Arriving ? 0.5f * s / stopDistance
                        : State == CarState.Stopped ? 0.5f
                        : State == CarState.Leaving ? 0.5f + 0.5f * (s - stopDistance) / (totalDistance - stopDistance)
                        : leftBox ? 1f : 0f;

    /// <summary>Both ends up: each jack is in its socket and past 90% of its lift.</summary>
    public bool IsLifted => JackUp(frontJack) && JackUp(rearJack);

    /// <summary>What auto-release is waiting on during a stop, e.g. "FR LOOSE" or "JACKS"; null when not waiting.</summary>
    public string WaitingReason { get; private set; }

    public IReadOnlyList<WheelCorner> Corners => corners;

    /// <summary>Mistakes in this stop ("FL WRONG: SOFT", "MIXED: SOFT/MEDIUM", "UNSAFE: FR LOOSE"); cleared on SendCarIn.
    /// Compound ones describe the car as it is now (a corrected corner drops out); at release all four corners are judged,
    /// touched or not. None of them block the release.</summary>
    public IReadOnlyList<string> Mistakes => mistakes;
    public string LatestMistake { get; private set; }
    public UnityEvent OnMistakesChanged;

    /// <summary>Penalty counts for the stop timer.</summary>
    public int WrongCompoundCount => wrongCompound.Count;
    public bool HasMixedCompounds => mixedCompounds != null;
    public bool HasUnsafeRelease => unsafeRelease != null;
    public bool HasDamagedWingMistake => damagedWing != null;
    public FrontWingMount FrontWing => frontWing;
    [SerializeField] RearWingMount rearWing;           // Mount_RearWing socket: the setup's rear wing (changed in setup only)
    public RearWingMount RearWing => rearWing;
    [SerializeField] SidepodDebris debris;             // radiator debris in the sidepod inlets (crew task)
    [SerializeField] float practiceArrivalWear = 0.75f;  // practice cars come in on worn tyres (red dot)
    public SidepodDebris Debris => debris;
    /// <summary>Old wheels lying in the box when this car parked ("TYRE IN BOX", race only).</summary>
    public int TyresInBoxCount { get; private set; }

    readonly List<string> mistakes = new List<string>();
    readonly Dictionary<WheelCorner, string> wrongCompound = new Dictionary<WheelCorner, string>();
    string mixedCompounds;
    string unsafeRelease;       // "UNSAFE: FR LOOSE", once per stop
    string damagedWing;         // "DAMAGED WING" when the car is released with it
    string tyresInBox;          // "TYRE IN BOX x2" when it parked
    bool spawningWheels;
    readonly Dictionary<WheelCorner, UnityAction> tightListeners = new Dictionary<WheelCorner, UnityAction>();

    static bool JackUp(JackLever j) => j != null && j.InSocket && j.Fraction > 0.9f;

    bool stopStarted;           // a corner was loosened/emptied during this stop
    float releaseTimer;

    const int CurveSamples = 64;
    readonly List<Vector3> points = new List<Vector3>();
    readonly List<Vector3> tangents = new List<Vector3>();
    readonly List<float> distances = new List<float>();   // arc length at each point
    float stopDistance, totalDistance, holdDistance;
    float speed;                // current speed while arriving (so a queued car pulls away smoothly)
    bool leftBox;               // drove out of the box since the last SendCarIn
    readonly WheelInfo[] arrivalWheels = new WheelInfo[4];   // what each corner arrived on (a different wheel = changed)

    float s;                    // current distance along the path
    float wheelTravel;          // total distance rolled (drives the wheel spin)
    Quaternion[] hubRest;
    float[] hubSpinSign;
    Renderer[] renderers;
    Vector3 jackFrontLocal, jackRearLocal;   // jack points in car space

    void Awake()
    {
        BuildPath();
        renderers = GetComponentsInChildren<Renderer>(true);
        jackFrontLocal = transform.InverseTransformPoint(jackPointFront.position);
        jackRearLocal  = transform.InverseTransformPoint(jackPointRear.position);

        // Each hub spins about its local X (the axle). Hub_FR/RR are turned 180 deg, so their X points the other way:
        // pick the sign that makes every wheel roll forward.
        hubRest = new Quaternion[hubs.Length];
        hubSpinSign = new float[hubs.Length];
        for (int i = 0; i < hubs.Length; i++)
        {
            hubRest[i] = hubs[i].localRotation;
            hubSpinSign[i] = Mathf.Sign(Vector3.Dot(hubs[i].right, transform.right));
        }

        // Car 1 owns the jack sockets' start state (off unless it starts in the box); after that only a car that
        // enters or leaves the Stopped state switches them, so the two cars don't fight over them.
        if (carNumber == 1) SetJackSockets(false);
        if (startInBox) { s = stopDistance; SetState(CarState.Stopped); SetVisible(true); }
        else            { s = 0; SetState(CarState.Away); SetVisible(false); }
        ApplyPose();
    }

    // Jack sockets only accept a jack while the car is parked in the box.
    void SetState(CarState state)
    {
        bool was = State == CarState.Stopped, now = state == CarState.Stopped;
        State = state;
        if (was != now) SetJackSockets(now);
    }

    void SetJackSockets(bool active)
    {
        if (frontJack != null) frontJack.SetSocketActive(active);
        if (rearJack != null) rearJack.SetSocketActive(active);
    }

    void Start()
    {
        if (startInBox) SpawnFreshWheels(null, null);
    }

    void OnEnable()
    {
        foreach (var c in corners)
        {
            c.OnLoose.AddListener(MarkStopStarted);
            c.OnEmpty.AddListener(MarkStopStarted);
            var corner = c;
            tightListeners[c] = () => CheckCompounds(corner);
            c.OnTight.AddListener(tightListeners[c]);
        }
    }

    void OnDisable()
    {
        foreach (var c in corners)
        {
            c.OnLoose.RemoveListener(MarkStopStarted);
            c.OnEmpty.RemoveListener(MarkStopStarted);
            if (tightListeners.TryGetValue(c, out var l)) c.OnTight.RemoveListener(l);
        }
    }

    // A corner was tightened: wrong compound vs the call? And once all four are tight, mixed compounds?
    void CheckCompounds(WheelCorner corner)
    {
        if (corner.Wheel != null) corner.Wheel.fitted = true;
        if (spawningWheels || State != CarState.Stopped) return;
        var called = strategy.CalledCompound;
        if (!strategy.FreeChoice && corner.TightCompound != called) wrongCompound[corner] = $"{corner.CornerName} WRONG: {corner.TightCompound.Upper()}";
        else wrongCompound.Remove(corner);

        bool allTight = true;
        var used = new SortedSet<TyreCompound>();
        foreach (var c in corners) { allTight &= c.State == WheelCorner.CornerState.Tight; used.Add(c.TightCompound); }
        if (allTight) mixedCompounds = MixedText(used);
        RebuildMistakes($" (called {called.Upper()})");
    }

    // At release every corner counts, also the ones never touched: the car leaves on what it has
    // (an instant release on the arrival tyres = 4 x WRONG).
    void JudgeAllCorners()
    {
        var called = strategy.CalledCompound;
        var used = new SortedSet<TyreCompound>();
        foreach (var c in corners)
        {
            used.Add(c.TightCompound);
            if (!strategy.FreeChoice && c.TightCompound != called) wrongCompound[c] = $"{c.CornerName} WRONG: {c.TightCompound.Upper()}";
            else wrongCompound.Remove(c);
        }
        mixedCompounds = MixedText(used);
        damagedWing = frontWing.HasDamagedWing ? "DAMAGED WING" : null;
        RebuildMistakes($" (called {called.Upper()}, at release)");
    }

    static string MixedText(SortedSet<TyreCompound> used) =>
        used.Count > 1 ? "MIXED: " + string.Join("/", System.Linq.Enumerable.Select(used, u => u.Upper())) : null;

    // Mistakes list = wrong corners, then mixed, then unsafe. Logs and announces new ones.
    void RebuildMistakes(string logNote)
    {
        var before = new List<string>(mistakes);
        mistakes.Clear();
        foreach (var c in corners) if (wrongCompound.TryGetValue(c, out var m)) mistakes.Add(m);
        if (mixedCompounds != null) mistakes.Add(mixedCompounds);
        if (damagedWing != null) mistakes.Add(damagedWing);
        if (tyresInBox != null) mistakes.Add(tyresInBox);
        if (unsafeRelease != null) mistakes.Add(unsafeRelease);
        if (mistakes.Count == before.Count && !mistakes.Exists(m => !before.Contains(m))) return;

        foreach (var m in mistakes)
            if (!before.Contains(m)) { LatestMistake = m; Debug.Log($"[PitCar] Mistake: {m}{logNote}"); }
        if (mistakes.Count == 0) LatestMistake = null;
        else if (!mistakes.Contains(LatestMistake)) LatestMistake = mistakes[mistakes.Count - 1];
        OnMistakesChanged?.Invoke();
    }

    void ClearMistakes()
    {
        mistakes.Clear();
        wrongCompound.Clear();
        mixedCompounds = null;
        unsafeRelease = null;
        damagedWing = null;
        tyresInBox = null;
        TyresInBoxCount = 0;
        LatestMistake = null;
        OnMistakesChanged?.Invoke();
    }

    /// <summary>The car parked with old wheels lying in the box (race): mistake "TYRE IN BOX" (x n).</summary>
    public void ReportTyresInBox(int count)
    {
        if (State != CarState.Stopped || count <= 0) return;
        TyresInBoxCount = count;
        tyresInBox = count == 1 ? "TYRE IN BOX" : $"TYRE IN BOX x{count}";
        RebuildMistakes(" (old wheels on the floor)");
    }

    void MarkStopStarted()
    {
        if (State == CarState.Stopped) stopStarted = true;
    }

    // Old wheels off (destroyed), four new tight ones on, fresh front wing. Practice (tyres == null): a different
    // compound than the call, wing damaged if the strategy says so. Race: what the sim car is on (FL, FR, RL, RR).
    void SpawnFreshWheels(TyreCompound[] tyres, bool? damagedWing, float[] wear = null)
    {
        frontWing.FitFresh(damagedWing ?? strategy.TakeDamageRoll());
        spawningWheels = true;
        for (int i = 0; i < corners.Length; i++)
        {
            corners[i].DestroyWheel();
            var a = corners[i].Attach;
            var size = i < 2 ? WheelInfo.WheelSize.Front : WheelInfo.WheelSize.Rear;
            var wheel = WheelFactory.Instance.Create(size, tyres != null ? tyres[i] : strategy.ArrivalCompound, a.position, a.rotation);
            wheel.used = true;                         // came off the track: race housekeeping may clear it away later
            wheel.fitted = true;
            wheel.SetWear(wear != null ? wear[i] : practiceArrivalWear);
            arrivalWheels[i] = wheel;
            corners[i].FitTight(wheel);
        }
        spawningWheels = false;
        stopStarted = false;
        if (debris != null) debris.Clear();
        ClearMistakes();
    }

    // All four wheels tight, a front wing on, and both jacks lowered and out of their sockets (the exit path runs over them).
    bool CanRelease(out string reason, out string shortReason)
    {
        foreach (var c in corners)
            if (c.State != WheelCorner.CornerState.Tight)
            {
                reason = $"the {c.CornerName} wheel is {c.State.ToString().ToLowerInvariant()}";
                shortReason = $"{c.CornerName} {c.State.ToString().ToUpperInvariant()}";
                return false;
            }
        if (frontWing.State == FrontWingMount.MountState.Empty)
        {
            reason = "the front wing is missing";
            shortReason = "WING";
            return false;
        }
        if (rearWing != null && rearWing.State == RearWingMount.MountState.Empty)
        {
            reason = "the rear wing is missing";
            shortReason = "REAR WING";
            return false;
        }
        foreach (var (jack, label) in new[] { (frontJack, "front"), (rearJack, "rear") })
        {
            if (jack == null) continue;
            if (jack.IsLifted || jack.InSocket)
            {
                reason = jack.IsLifted ? $"the {label} jack is still lifted" : $"the {label} jack is still in its socket";
                shortReason = "JACKS";
                return false;
            }
        }
        reason = shortReason = null;
        return true;
    }

    /// <summary>Safe to release: all four corners tight, a front wing on, both jacks lowered and out.
    /// shortReason = "FR LOOSE" / "WING" / "JACKS".</summary>
    public bool IsSafeToRelease(out string shortReason) => CanRelease(out _, out shortReason);

    /// <summary>The release button was pressed while unsafe: penalty, recorded once per stop. The car stays.</summary>
    public void ReportUnsafeRelease(string shortReason)
    {
        if (State != CarState.Stopped || unsafeRelease != null) return;
        unsafeRelease = "UNSAFE: " + shortReason;
        RebuildMistakes(" (release pressed on red)");
    }

    [ContextMenu("Send Car In")]
    public void SendCarIn() => SendCarIn(null, null);

    /// <summary>Race: the car comes in on the tyres (FL, FR, RL, RR) and wing the sim car has.</summary>
    public void SendCarIn(TyreCompound[] tyres, bool? damagedWing) => SendCarIn(tyres, damagedWing, null);

    /// <summary>Race: ... and each tyre's wear (FL, FR, RL, RR) from the sim.</summary>
    public void SendCarIn(TyreCompound[] tyres, bool? damagedWing, float[] wear)
    {
        if (State != CarState.Away) { Debug.Log($"[PitCar] SendCarIn ignored, car {carNumber} is {State}"); return; }
        Visit++;
        s = 0;
        speed = cruiseSpeed;
        leftBox = false;
        ApplyPose();
        SpawnFreshWheels(tyres, damagedWing, wear);
        SetVisible(true);
        SetState(CarState.Arriving);
    }

    /// <summary>Practice: put the car straight into the box, parked, as if it had just arrived.</summary>
    public void ParkInBox()
    {
        if (State != CarState.Away) return;
        Visit++;
        s = stopDistance;
        leftBox = false;
        ApplyPose();
        SpawnFreshWheels(null, null);
        SetVisible(true);
        SetState(CarState.Stopped);
        OnArrived?.Invoke();
    }

    /// <summary>Take the car off the scene at once, from any state (mode change). No release, no events.</summary>
    public void SendAway()
    {
        if (State == CarState.Away) return;
        stopStarted = false;
        WaitingReason = null;
        ResetToEntry();
        leftBox = false;
        if (debris != null) debris.Clear();
    }

    /// <summary>What is on each corner now (FL, FR, RL, RR) and whether that wheel was changed during this stop.</summary>
    /// <summary>Corner i (FL, FR, RL, RR) holds a different wheel than the car arrived on.</summary>
    public bool CornerChanged(int i) => corners[i].Wheel != null && corners[i].Wheel != arrivalWheels[i];

    public void GetFitted(TyreCompound[] fitted, bool[] isNew, float[] wear = null)
    {
        for (int i = 0; i < corners.Length; i++)
        {
            fitted[i] = corners[i].TightCompound;
            isNew[i] = corners[i].Wheel != arrivalWheels[i];
            if (wear != null) wear[i] = corners[i].Wheel != null ? corners[i].Wheel.Wear : 0f;
        }
    }

    [ContextMenu("Release Car")]
    public void ReleaseCar()
    {
        if (State != CarState.Stopped) { Debug.Log($"[PitCar] ReleaseCar ignored, car is {State}"); return; }
        if (!CanRelease(out var reason, out _)) { Debug.Log($"[PitCar] ReleaseCar refused: {reason}"); return; }
        JudgeAllCorners();                             // final compound check (the stop timer reads Mistakes on OnDeparted)
        ApplyPose();                                   // drop back onto the parked pose
        stopStarted = false;
        WaitingReason = null;
        SetState(CarState.Leaving);
        OnDeparted?.Invoke();
    }

    void Update()
    {
        if (State == CarState.Arriving)
        {
            // Cruise, then brake with constant deceleration so the speed reaches 0 exactly at Stop, or at the queue
            // point while another car has the box (it pulls away again with the launch acceleration).
            bool holding = HoldAtQueue && queuePoint != null && s <= holdDistance;
            float goal = holding ? holdDistance : stopDistance;
            // Following the other car down the lane (both came in together): stay FollowLimit behind it.
            if (FollowLimit < goal) { goal = Mathf.Max(s, FollowLimit); holding = true; }
            float remaining = goal - s;
            float decel = cruiseSpeed * cruiseSpeed / (2f * brakingDistance);
            float accel = cruiseSpeed * cruiseSpeed / (2f * accelerationDistance);
            float target = Mathf.Min(cruiseSpeed, Mathf.Sqrt(2f * decel * Mathf.Max(0f, remaining)));
            target = holding && remaining < 0.02f ? 0f : Mathf.Max(0.3f, target);
            speed = Mathf.Min(target, speed + accel * Time.deltaTime);
            float step = speed * Time.deltaTime;
            if (holding) { if (step > 0f) Advance(Mathf.Min(step, remaining)); }
            else if (step >= remaining)
            {
                Advance(remaining);
                s = stopDistance;                    // land exactly on the Stop point (no float drift)
                ApplyPose();
                SetState(CarState.Stopped);
                OnArrived?.Invoke();
            }
            else Advance(step);
        }
        else if (State == CarState.Stopped)
        {
            ApplyLift();
            UpdateAutoRelease();
        }
        else if (State == CarState.Leaving)
        {
            // Accelerate from 0 to cruise over accelerationDistance, then cruise to Exit.
            float travelled = s - stopDistance;
            float accel = cruiseSpeed * cruiseSpeed / (2f * accelerationDistance);
            float leaveSpeed = Mathf.Max(1f, Mathf.Min(cruiseSpeed, Mathf.Sqrt(2f * accel * travelled)));
            Advance(leaveSpeed * Time.deltaTime);
            if (s >= totalDistance) ResetToEntry();
        }
    }

    void Advance(float ds)
    {
        s = Mathf.Min(s + ds, totalDistance);
        wheelTravel += ds;
        ApplyPose();

        float angle = wheelTravel / wheelRadius * Mathf.Rad2Deg;
        for (int i = 0; i < hubs.Length; i++)
            hubs[i].localRotation = hubRest[i] * Quaternion.AngleAxis(hubSpinSign[i] * angle, Vector3.right);
    }

    void ApplyPose()
    {
        Sample(s, out var pos, out var dir);
        transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir, Vector3.up));
    }

    // Parked pose + jack lift: pitch about the car's right axis and raise it so JackPoint_Front rises by the
    // front cradle's rise and JackPoint_Rear by the rear one (the cradles stay on the jack points).
    void ApplyLift()
    {
        Sample(stopDistance, out var parkedPos, out var dir);
        Quaternion parkedRot = Quaternion.LookRotation(dir, Vector3.up);
        float front = frontJack != null && frontJack.InSocket ? frontJack.CurrentRise : 0f;
        float rear  = rearJack  != null && rearJack.InSocket  ? rearJack.CurrentRise  : 0f;
        if (front == 0f && rear == 0f) { transform.SetPositionAndRotation(parkedPos, parkedRot); return; }

        // Pitch angle a (about local X) that makes the front-to-rear height difference grow by (front - rear):
        // for d = front - rear point (car space), rotated height = d.y*cos(a) - d.z*sin(a) = R*cos(a + b).
        Vector3 d = jackFrontLocal - jackRearLocal;
        float R = new Vector2(d.y, d.z).magnitude;
        float b = Mathf.Atan2(d.z, d.y);
        float a = Mathf.Acos(Mathf.Clamp((d.y + front - rear) / R, -1f, 1f)) - b;
        Quaternion rot = parkedRot * Quaternion.Euler(a * Mathf.Rad2Deg, 0, 0);

        // Place the car so the rear jack point sits straight above its parked spot by the rear rise.
        Vector3 rearParked = parkedPos + parkedRot * jackRearLocal;
        Vector3 pos = rearParked + Vector3.up * rear - rot * jackRearLocal;
        transform.SetPositionAndRotation(pos, rot);
    }

    // Once the stop has started: wait until everything is done, then release after releaseDelay.
    void UpdateAutoRelease()
    {
        if (!autoReleaseOnWheelFitted || !stopStarted) { WaitingReason = null; releaseTimer = 0f; return; }
        bool done = CanRelease(out _, out var shortReason);
        WaitingReason = shortReason;
        releaseTimer = done ? releaseTimer + Time.deltaTime : 0f;
        if (done && releaseTimer >= releaseDelay) ReleaseCar();
    }

    // At Exit: park the car hidden at Entry. Its wheels go with it (hidden) and are destroyed at the next SendCarIn.
    void ResetToEntry()
    {
        s = 0;
        leftBox = true;
        SetState(CarState.Away);
        ApplyPose();
        SetVisible(false);
        foreach (var c in corners) c.SetWheelVisible(false);
        frontWing.SetWingVisible(false);
        if (debris != null) debris.Clear();                // left in: gone with the car (the sim keeps the count)
    }

    void SetVisible(bool visible)
    {
        foreach (var r in renderers) r.enabled = visible;
        if (rearWing != null) rearWing.SetWingVisible(visible);
    }

    // ---------------------------------------------------------------- path

    void BuildPath()
    {
        points.Clear(); tangents.Clear(); distances.Clear();
        AddStraight(entry.position, turnIn.position);
        holdDistance = queuePoint != null ? Vector3.Distance(entry.position, queuePoint.position) : 0f;
        AddSCurve(turnIn.position, stop.position);
        stopDistance = distances[distances.Count - 1];
        AddSCurve(stop.position, turnOut.position);
        AddStraight(turnOut.position, exit.position);
        totalDistance = distances[distances.Count - 1];
    }

    void AddStraight(Vector3 a, Vector3 b)
    {
        Vector3 dir = (b - a).normalized;
        AddPoint(a, dir);
        AddPoint(b, dir);
    }

    // Cubic Hermite with both tangents along +X (length = x distance), so the curve leaves and arrives straight.
    void AddSCurve(Vector3 p0, Vector3 p1)
    {
        Vector3 m = Vector3.right * Mathf.Abs(p1.x - p0.x);
        for (int i = 0; i <= CurveSamples; i++)
        {
            float t = (float)i / CurveSamples, t2 = t * t, t3 = t2 * t;
            Vector3 p = (2 * t3 - 3 * t2 + 1) * p0 + (t3 - 2 * t2 + t) * m + (-2 * t3 + 3 * t2) * p1 + (t3 - t2) * m;
            Vector3 d = (6 * t2 - 6 * t) * p0 + (3 * t2 - 4 * t + 1) * m + (-6 * t2 + 6 * t) * p1 + (3 * t2 - 2 * t) * m;
            AddPoint(p, d.normalized);
        }
    }

    void AddPoint(Vector3 p, Vector3 dir)
    {
        if (points.Count > 0 && (points[points.Count - 1] - p).sqrMagnitude < 1e-8f)
        {
            tangents[tangents.Count - 1] = dir;      // shared corner point: keep it once, use the newer tangent
            return;
        }
        distances.Add(points.Count == 0 ? 0 : distances[distances.Count - 1] + Vector3.Distance(points[points.Count - 1], p));
        points.Add(p);
        tangents.Add(dir);
    }

    void Sample(float dist, out Vector3 pos, out Vector3 dir)
    {
        int hi = distances.BinarySearch(dist);
        if (hi >= 0) { pos = points[hi]; dir = tangents[hi]; return; }
        hi = Mathf.Clamp(~hi, 1, points.Count - 1);
        int lo = hi - 1;
        float t = Mathf.InverseLerp(distances[lo], distances[hi], dist);
        pos = Vector3.Lerp(points[lo], points[hi], t);
        dir = Vector3.Slerp(tangents[lo], tangents[hi], t);
    }
}
