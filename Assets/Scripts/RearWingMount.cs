using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// The car's rear wing mount (socket on F1_Chassis/Mount_RearWing, interaction layer RearWing): Fitted / Empty.
/// Rear wings are a setup choice: a hand can take the wing off, and an empty mount takes one, only while the setup
/// is open (race setup phase, or Practice) and the car is parked in the box. Never during a race stop.
/// The wing follows the car's visibility (hidden while the car is away).
/// </summary>
public class RearWingMount : MonoBehaviour, IXRSelectFilter
{
    public enum MountState { Fitted, Empty }

    /// <summary>Rear wings can be changed (GameFlow: setup phase and Practice).</summary>
    public static bool SetupOpen { get; set; }

    [SerializeField] XRSocketInteractor socket;
    [SerializeField] PitCarController car;
    [SerializeField] GameObject highPrefab;            // Assets/Prefabs/RearWing_High.prefab
    [SerializeField] GameObject lowPrefab;             // Assets/Prefabs/RearWing_Low.prefab
    [SerializeField] Transform wingParent;             // --- INTERACTABLES ---

    public MountState State { get; private set; } = MountState.Empty;
    public WingInfo Wing { get; private set; }
    public bool IsLow => Wing != null && Wing.level == WingInfo.Level.Low;
    public bool canProcess => isActiveAndEnabled;

    /// <summary>A wing went on or came off (setup board).</summary>
    public event System.Action Changed;

    bool visible = true;
    float lastRefusalLog = -10f;

    bool Changeable => SetupOpen && car.State == PitCarController.CarState.Stopped;

    void OnEnable()
    {
        socket.selectEntered.AddListener(OnWingIn);
        socket.selectExited.AddListener(OnWingOut);
    }

    void OnDisable()
    {
        socket.selectEntered.RemoveListener(OnWingIn);
        socket.selectExited.RemoveListener(OnWingOut);
    }

    // Both cars start with the High wing.
    void Start()
    {
        if (State == MountState.Empty) FitWing(false);
    }

    void Update() => socket.socketActive = State == MountState.Fitted || Changeable;

    /// <summary>Put a new wing on (the old one is destroyed): Low or High.</summary>
    public void FitWing(bool low)
    {
        DestroyWing();
        var wing = Instantiate(low ? lowPrefab : highPrefab, socket.attachTransform.position, socket.attachTransform.rotation, wingParent);
        wing.name = low ? "RearWing_Low" : "RearWing_High";
        socket.socketActive = true;
        socket.interactionManager.SelectEnter(socket, (IXRSelectInteractable)wing.GetComponent<XRGrabInteractable>());
        SetWingVisible(visible);
    }

    public void DestroyWing()
    {
        if (Wing == null) return;
        var grab = Wing.GetComponent<XRGrabInteractable>();
        socket.interactionManager.SelectExit(socket, (IXRSelectInteractable)grab);
        Destroy(grab.gameObject);
    }

    public void SetWingVisible(bool show)
    {
        visible = show;
        if (Wing == null) return;
        foreach (var r in Wing.GetComponentsInChildren<Renderer>()) r.enabled = show;
    }

    // Select filter on the fitted wing: the mount may always hold it; a hand only while the setup is open.
    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
    {
        if (ReferenceEquals(interactor, socket)) return true;
        if (Changeable) return true;
        if (!interactor.hasSelection && Time.time - lastRefusalLog > 2f)
        {
            lastRefusalLog = Time.time;
            Debug.Log("[RearWing] the rear wing is set before the race (setup) or in Practice, not during a stop");
        }
        return false;
    }

    void OnWingIn(SelectEnterEventArgs args)
    {
        Wing = args.interactableObject.transform.GetComponent<WingInfo>();
        ((XRBaseInteractable)args.interactableObject).selectFilters.Add(this);
        State = MountState.Fitted;
        Changed?.Invoke();
    }

    void OnWingOut(SelectExitEventArgs args)
    {
        ((XRBaseInteractable)args.interactableObject).selectFilters.Remove(this);
        foreach (var r in args.interactableObject.transform.GetComponentsInChildren<Renderer>()) r.enabled = true;
        Wing = null;
        State = MountState.Empty;
        Changed?.Invoke();
    }
}
