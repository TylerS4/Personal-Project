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

    public UnityEvent OnArrived;
    public UnityEvent OnDeparted;                      // fired when the car is released and starts to leave the box

    public CarState State { get; private set; }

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

    void Awake()
    {
        BuildPath();
        renderers = GetComponentsInChildren<Renderer>(true);

        // Each hub spins about its local X (the axle). Hub_FR/RR are turned 180 deg, so their X points the other way:
        // pick the sign that makes every wheel roll forward.
        hubRest = new Quaternion[hubs.Length];
        hubSpinSign = new float[hubs.Length];
        for (int i = 0; i < hubs.Length; i++)
        {
            hubRest[i] = hubs[i].localRotation;
            hubSpinSign[i] = Mathf.Sign(Vector3.Dot(hubs[i].right, transform.right));
        }

        if (startInBox) { s = stopDistance; State = CarState.Stopped; SetVisible(true); }
        else            { s = 0; State = CarState.Away; SetVisible(false); }
        ApplyPose();
    }

    void OnEnable()  { if (wheelSocket != null) wheelSocket.selectEntered.AddListener(OnWheelFitted); }
    void OnDisable() { if (wheelSocket != null) wheelSocket.selectEntered.RemoveListener(OnWheelFitted); }

    [ContextMenu("Send Car In")]
    public void SendCarIn()
    {
        if (State != CarState.Away) { Debug.Log($"[PitCar] SendCarIn ignored, car is {State}"); return; }
        s = 0;
        SetVisible(true);
        State = CarState.Arriving;
        ApplyPose();
    }

    [ContextMenu("Release Car")]
    public void ReleaseCar()
    {
        if (State != CarState.Stopped) { Debug.Log($"[PitCar] ReleaseCar ignored, car is {State}"); return; }
        State = CarState.Leaving;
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
                State = CarState.Stopped;
                OnArrived?.Invoke();
            }
            else Advance(step);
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

    // At Exit: take a fitted wheel back to the rack, park the car hidden at Entry.
    void ResetToEntry()
    {
        if (wheelSocket != null && wheelSocket.hasSelection)
            StartCoroutine(ReturnWheel(wheelSocket.interactablesSelected[0] as XRGrabInteractable));
        s = 0;
        State = CarState.Away;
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
