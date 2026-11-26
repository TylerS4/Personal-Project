using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// The car's front wing mount (socket on F1_Chassis/Mount_FrontWing): Fitted / Empty.
/// The fitted wing can come off only while the car is Stopped and the front jack is Lifted (the mount acts as a
/// select filter on its wing and logs why it refuses). An empty mount takes a wing only while the front jack is
/// Lifted. A snapped-in wing is fitted (no gun step). The car arrives with a fresh wing (FitFresh).
/// </summary>
public class FrontWingMount : MonoBehaviour, IXRSelectFilter
{
    public enum MountState { Fitted, Empty }

    [SerializeField] XRSocketInteractor socket;
    [SerializeField] PitCarController car;
    [SerializeField] JackLever frontJack;
    [SerializeField] GameObject highPrefab;            // Assets/Prefabs/FrontWing_High.prefab
    [SerializeField] GameObject damagedPrefab;         // Assets/Prefabs/FrontWing_Damaged.prefab
    [SerializeField] Transform wingParent;             // --- INTERACTABLES ---

    public MountState State { get; private set; } = MountState.Empty;
    public WingInfo Wing { get; private set; }
    public bool HasDamagedWing => Wing != null && Wing.level == WingInfo.Level.Damaged;
    public bool canProcess => isActiveAndEnabled;

    float lastRefusalLog = -10f;

    bool NoseUp => car.State == PitCarController.CarState.Stopped && frontJack.IsLifted;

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

    // An empty mount only takes a wing while the nose is up on the front jack.
    void Update() => socket.socketActive = State == MountState.Fitted || NoseUp;

    /// <summary>Old wing off (destroyed), a new one on: Damaged or High (the car's arrival wing).</summary>
    public void FitFresh(bool damaged)
    {
        DestroyWing();
        var wing = Instantiate(damaged ? damagedPrefab : highPrefab, socket.attachTransform.position,
                               socket.attachTransform.rotation, wingParent);
        wing.name = damaged ? "FrontWing_Damaged" : "FrontWing_High";
        socket.socketActive = true;
        socket.interactionManager.SelectEnter(socket, (IXRSelectInteractable)wing.GetComponent<XRGrabInteractable>());
    }

    public void DestroyWing()
    {
        if (Wing == null) return;
        var grab = Wing.GetComponent<XRGrabInteractable>();
        socket.interactionManager.SelectExit(socket, (IXRSelectInteractable)grab);
        Destroy(grab.gameObject);
    }

    public void SetWingVisible(bool visible)
    {
        if (Wing == null) return;
        foreach (var r in Wing.GetComponentsInChildren<Renderer>()) r.enabled = visible;
    }

    // Select filter on the fitted wing: the mount may always hold it; a hand only with the nose up.
    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
    {
        if (ReferenceEquals(interactor, socket)) return true;
        if (NoseUp) return true;
        if (!interactor.hasSelection && Time.time - lastRefusalLog > 2f)
        {
            lastRefusalLog = Time.time;
            Debug.Log(car.State != PitCarController.CarState.Stopped
                ? "[Wing] the car isn't stopped"
                : "[Wing] lift the nose with the front jack first");
        }
        return false;
    }

    void OnWingIn(SelectEnterEventArgs args)
    {
        Wing = args.interactableObject.transform.GetComponent<WingInfo>();
        ((XRBaseInteractable)args.interactableObject).selectFilters.Add(this);
        State = MountState.Fitted;
    }

    /// <summary>A hand pulled a damaged wing off a mount (world position of the wing): effects pop a few carbon shards.</summary>
    public static event System.Action<Vector3> DamagedWingPulled;

    void OnWingOut(SelectExitEventArgs args)
    {
        var interactable = (XRBaseInteractable)args.interactableObject;
        if (Wing != null && Wing.level == WingInfo.Level.Damaged && !args.isCanceled && interactable.isSelected)
            DamagedWingPulled?.Invoke(interactable.transform.position);   // still held: a hand took it (not the arrival swap)
        interactable.selectFilters.Remove(this);
        Wing = null;
        State = MountState.Empty;
    }
}
