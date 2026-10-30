using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Drives the F1 car into the pit box and out again along the CarPath empties:
/// Entry -> TurnIn (straight), TurnIn -> Stop and Stop -> TurnOut (cubic Hermite S-curves, tangents along +X),
/// TurnOut -> Exit (straight). Movement is by distance along a sampled arc-length table.
/// Lab-1 loop: fitting a wheel to the Hub_FL socket while Stopped releases the car after a short delay;
/// when the car reaches Exit the wheel is taken off and put back on the tyre rack.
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
    [SerializeField] bool startInBox = true;           // start Stopped on the marker (keeps the wheel/socket test working)

    [Header("Wheels")]
    [SerializeField] Transform[] hubs;                 // Hub_FL/FR/RL/RR; spinning the hub also spins a socketed wheel
    [SerializeField] float wheelRadius = 0.36f;

    [Header("Wheel change loop")]
    [SerializeField] bool autoReleaseOnWheelFitted = true;
    [SerializeField] float releaseDelay = 1.0f;
    [SerializeField] XRSocketInteractor wheelSocket;   // Hub_FL socket
    [SerializeField] Transform wheelReturnSlot;        // TireRack/Slot_Top_0
    [SerializeField] XRInteractionManager interactionManager;

    [Header("Jacks")]
    [SerializeField] JackLever frontJack;
    [SerializeField] JackLever rearJack;
    [SerializeField] Transform jackPointFront;         // F1_Chassis/JackPoint_Front
    [SerializeField] Transform jackPointRear;          // F1_Chassis/JackPoint_Rear

    public UnityEvent OnArrived;
    public UnityEvent OnDeparted;                      // fired when the car is released and starts to leave the box

    public CarState State { get; private set; }

    /// <summary>Both ends up: each jack is in its socket and past 90% of its lift.</summary>
    public bool IsLifted => JackUp(frontJack) && JackUp(rearJack);

    /// <summary>Auto-release is waiting for the jacks to be lowered and taken out.</summary>
    public bool WaitingForJacks { get; private set; }

    static bool JackUp(JackLever j) => j != null && j.InSocket && j.Fraction > 0.9f;

    const int CurveSamples = 64;
    readonly List<Vector3> points = new List<Vector3>();
    readonly List<Vector3> tangents = new List<Vector3>();
    readonly List<float> distances = new List<float>();   // arc length at each point
    float stopDistance, totalDistance;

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

        if (startInBox) { s = stopDistance; SetState(CarState.Stopped); SetVisible(true); }
        else            { s = 0; SetState(CarState.Away); SetVisible(false); }
        ApplyPose();
    }

    // Jack sockets only accept a jack while the car is parked in the box.
    void SetState(CarState state)
    {
        State = state;
        bool stopped = state == CarState.Stopped;
        if (frontJack != null) frontJack.SetSocketActive(stopped);
        if (rearJack != null) rearJack.SetSocketActive(stopped);
    }

    // The exit path runs over the jack positions, so both must be lowered and out of their sockets.
    bool CanRelease(out string reason)
    {
        reason = null;
        foreach (var (jack, label) in new[] { (frontJack, "front"), (rearJack, "rear") })
        {
            if (jack == null) continue;
            if (jack.IsLifted) { reason = $"the {label} jack is still lifted"; return false; }
            if (jack.InSocket) { reason = $"the {label} jack is still in its socket"; return false; }
        }
        return true;
    }

    void OnEnable()  { if (wheelSocket != null) wheelSocket.selectEntered.AddListener(OnWheelFitted); }
    void OnDisable() { if (wheelSocket != null) wheelSocket.selectEntered.RemoveListener(OnWheelFitted); }

    [ContextMenu("Send Car In")]
    public void SendCarIn()
    {
        if (State != CarState.Away) { Debug.Log($"[PitCar] SendCarIn ignored, car is {State}"); return; }
        s = 0;
        SetVisible(true);
        SetState(CarState.Arriving);
        ApplyPose();
    }

    [ContextMenu("Release Car")]
    public void ReleaseCar()
    {
        if (State != CarState.Stopped) { Debug.Log($"[PitCar] ReleaseCar ignored, car is {State}"); return; }
        if (!CanRelease(out var reason)) { Debug.Log($"[PitCar] ReleaseCar refused: {reason}"); return; }
        ApplyPose();                                   // drop back onto the parked pose
        SetState(CarState.Leaving);
        OnDeparted?.Invoke();
    }

    void Update()
    {
        if (State == CarState.Arriving)
        {
            // Cruise, then brake with constant deceleration so the speed reaches 0 exactly at Stop.
            float remaining = stopDistance - s;
            float decel = cruiseSpeed * cruiseSpeed / (2f * brakingDistance);
            float speed = Mathf.Max(0.3f, Mathf.Min(cruiseSpeed, Mathf.Sqrt(2f * decel * remaining)));
            float step = speed * Time.deltaTime;
            if (step >= remaining)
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
        }
        else if (State == CarState.Leaving)
        {
            // Accelerate from 0 to cruise over accelerationDistance, then cruise to Exit.
            float travelled = s - stopDistance;
            float accel = cruiseSpeed * cruiseSpeed / (2f * accelerationDistance);
            float speed = Mathf.Max(1f, Mathf.Min(cruiseSpeed, Mathf.Sqrt(2f * accel * travelled)));
            Advance(speed * Time.deltaTime);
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

    // At Exit: take a fitted wheel back to the rack, park the car hidden at Entry.
    void ResetToEntry()
    {
        if (wheelSocket != null && wheelSocket.hasSelection)
            StartCoroutine(ReturnWheel(wheelSocket.interactablesSelected[0] as XRGrabInteractable));
        s = 0;
        SetState(CarState.Away);
        ApplyPose();
        SetVisible(false);
    }

    IEnumerator ReturnWheel(XRGrabInteractable wheel)
    {
        if (wheel == null) yield break;
        bool throwOnDetach = wheel.throwOnDetach;
        wheel.throwOnDetach = false;                 // the wheel was doing 80 km/h; don't fling it
        wheelSocket.socketActive = false;            // otherwise the socket grabs it straight back (it's still hovered)
        interactionManager.SelectExit(wheelSocket, (IXRSelectInteractable)wheel);   // XRI restores the Rigidbody here

        var rb = wheel.GetComponent<Rigidbody>();
        wheel.transform.SetPositionAndRotation(wheelReturnSlot.position, wheelReturnSlot.rotation);
        rb.position = wheelReturnSlot.position;
        rb.rotation = wheelReturnSlot.rotation;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        yield return new WaitForFixedUpdate();       // XRI finishes the detach at the end of this frame
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        wheel.throwOnDetach = throwOnDetach;
        wheelSocket.socketActive = true;
    }

    void OnWheelFitted(SelectEnterEventArgs args)
    {
        if (autoReleaseOnWheelFitted && State == CarState.Stopped)
            StartCoroutine(ReleaseAfterDelay());
    }

    IEnumerator ReleaseAfterDelay()
    {
        yield return new WaitForSeconds(releaseDelay);
        // Wait until both jacks are lowered and out of their sockets (later the release light handles this).
        while (State == CarState.Stopped && !CanRelease(out _))
        {
            WaitingForJacks = true;
            yield return null;
        }
        WaitingForJacks = false;
        if (State == CarState.Stopped) ReleaseCar();
    }

    void SetVisible(bool visible)
    {
        foreach (var r in renderers) r.enabled = visible;
    }

    // ---------------------------------------------------------------- path

    void BuildPath()
    {
        points.Clear(); tangents.Clear(); distances.Clear();
        AddStraight(entry.position, turnIn.position);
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
