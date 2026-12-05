using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// One car corner (on its Hub_* socket): Tight / Loose / Empty.
/// Tight: the wheel can't be grabbed. Loose: it can be grabbed only while the car is lifted; pulling it off makes
/// the corner Empty. Empty: the socket accepts a wheel only while the car is Stopped and lifted; a fitted wheel is
/// Loose until the wheel gun tightens it. The corner also acts as a select filter on its current wheel, so hands
/// are refused (with a log) when the wheel may not come off.
/// The wheel's nut shows the state: flush when Tight, backed out when Loose; while the gun works on it, it spins and
/// travels between the two (ShowGunProgress), ending exactly on the new state's pose.
/// </summary>
public class WheelCorner : MonoBehaviour, IXRSelectFilter
{
    public enum CornerState { Tight, Loose, Empty }

    [SerializeField] string cornerName = "FL";
    [SerializeField] XRSocketInteractor socket;
    [SerializeField] PitCarController car;

    public UnityEvent OnTight;
    public UnityEvent OnLoose;
    public UnityEvent OnEmpty;

    public CornerState State { get; private set; } = CornerState.Empty;
    public string CornerName => cornerName;
    public WheelInfo Wheel { get; private set; }
    public Transform Attach => socket.attachTransform;
    public TyreCompound TightCompound { get; private set; }   // compound of the wheel when it was last tightened
    public bool canProcess => isActiveAndEnabled;

    /// <summary>Would the gun's toggle work right now (loosening needs the car lifted)?</summary>
    public bool CanGunToggle => State == CornerState.Loose || (State == CornerState.Tight && car.IsLifted);

    const float NutTurnsPerAction = 5f;   // whole turns over the gun's run (~12 turns/s at 0.4 s), so it ends at rest

    float lastRefusalLog = -10f;
    bool spawning;            // SpawnTightWheel: go straight to Tight, no Loose event in between

    void OnEnable()
    {
        socket.selectEntered.AddListener(OnWheelIn);
        socket.selectExited.AddListener(OnWheelOut);
    }

    void OnDisable()
    {
        socket.selectEntered.RemoveListener(OnWheelIn);
        socket.selectExited.RemoveListener(OnWheelOut);
    }

    void Update()
    {
        // An empty hub only takes a wheel while the car is parked and up on both jacks.
        socket.socketActive = State != CornerState.Empty ||
                              (car.State == PitCarController.CarState.Stopped && car.IsLifted);
    }

    /// <summary>Put a freshly made wheel on this hub, tight (the car arrives with these).</summary>
    public void FitTight(WheelInfo newWheel)
    {
        var wheel = newWheel.GetComponent<XRGrabInteractable>();
        socket.socketActive = true;
        spawning = true;
        socket.interactionManager.SelectEnter(socket, (IXRSelectInteractable)wheel);
        spawning = false;
        // The set the car came in on: once off, not back on this car during this stop. Marked after the fit (the hub
        // filter refuses marked wheels it isn't already holding).
        newWheel.arrivedOn = car;
        newWheel.arrivedVisit = car.Visit;
        SetState(CornerState.Tight);
        RefreshNut();
    }

    /// <summary>Take the wheel off and destroy it (the car's old wheels when it comes back in).</summary>
    public void DestroyWheel()
    {
        if (Wheel == null) return;
        var wheel = Wheel.GetComponent<XRGrabInteractable>();
        socket.interactionManager.SelectExit(socket, (IXRSelectInteractable)wheel);
        Destroy(wheel.gameObject);
    }

    public void SetWheelVisible(bool visible)
    {
        if (Wheel == null) return;
        foreach (var r in Wheel.GetComponentsInChildren<Renderer>()) r.enabled = visible;
    }

    /// <summary>Gun running on this nut, t = 0..1 of its run time: the nut spins and travels toward the next state.</summary>
    public void ShowGunProgress(float t)
    {
        if (Wheel == null) return;
        bool loosening = State == CornerState.Tight;
        Wheel.SetNut(loosening ? t : 1f - t, (loosening ? -1f : 1f) * t * NutTurnsPerAction * 360f);
    }

    /// <summary>Nut back to the exact pose of the current state (flush when Tight, backed out when Loose).</summary>
    public void RefreshNut()
    {
        if (Wheel != null) Wheel.SetNut(State == CornerState.Tight ? 0f : 1f, 0f);
    }

    /// <summary>Wheel gun finished on this nut: Tight -> Loose (car must be lifted) or Loose -> Tight.</summary>
    public bool GunToggle()
    {
        switch (State)
        {
            case CornerState.Tight:
                if (!car.IsLifted) { Debug.Log($"[Wheel] {cornerName}: won't loosen, the car isn't lifted"); return false; }
                SetState(CornerState.Loose);
                return true;
            case CornerState.Loose:
                SetState(CornerState.Tight);
                return true;
            default:
                return false;
        }
    }

    // Select filter on the wheel: the hub socket may always hold it; a hand only when Loose and the car is lifted.
    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
    {
        if (ReferenceEquals(interactor, socket)) return true;
        if (State == CornerState.Loose && car.IsLifted) return true;
        // Log only for an empty hand (a hand already holding e.g. the gun gets asked about hovered wheels every frame).
        if (!interactor.hasSelection && Time.time - lastRefusalLog > 2f)
        {
            lastRefusalLog = Time.time;
            Debug.Log(State == CornerState.Tight
                ? $"[Wheel] {cornerName}: wheel is tight, loosen it with the wheel gun first"
                : $"[Wheel] {cornerName}: wheel is loose but the car isn't lifted");
        }
        return false;
    }

    void OnWheelIn(SelectEnterEventArgs args)
    {
        Wheel = args.interactableObject.transform.GetComponent<WheelInfo>();
        ((XRBaseInteractable)args.interactableObject).selectFilters.Add(this);
        if (!spawning) SetState(CornerState.Loose);   // a fitted wheel needs the gun to become Tight
    }

    void OnWheelOut(SelectExitEventArgs args)
    {
        ((XRBaseInteractable)args.interactableObject).selectFilters.Remove(this);
        Wheel = null;
        SetState(CornerState.Empty);
    }

    void SetState(CornerState state)
    {
        if (State == state) return;
        State = state;
        if (state == CornerState.Tight && Wheel != null) TightCompound = Wheel.compound;
        RefreshNut();
        (state == CornerState.Tight ? OnTight : state == CornerState.Loose ? OnLoose : OnEmpty)?.Invoke();
    }
}
