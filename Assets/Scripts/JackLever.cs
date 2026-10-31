using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Pit jack handle + lever. The handle interactable (XRSimpleInteractable on Arm/Handle_Grip) owns a big grab volume
/// around the T-bar and the upper shaft. Not socketed: grabbing it hands the hand over to the jack's grab (the hand
/// snaps to the handle grip). Socketed: it is the lever - the hand's height drives the Arm rotation (0..maxAngle);
/// pushed past 90% it latches Lifted, raised back below 10% it is Lowered; lowered + pulled sideways/back takes the
/// jack out. While socketed the jack body answers to its socket only (Jack layer), so one hand never gets both.
/// Hovering the handle (lever or jack grab) tints the arm brighter. The lift direction (+ or - X) is measured from
/// the model, so the mirrored rear jack works too.
/// </summary>
// Runs before PitCarController, so the car follows this frame's cradle height (no gap while lifting).
[DefaultExecutionOrder(XRInteractionUpdateOrder.k_InteractionManager - 20)]
public class JackLever : MonoBehaviour
{
    [SerializeField] XRGrabInteractable jackGrab;      // on this jack's root
    [SerializeField] XRSocketInteractor socket;        // this jack's socket under the car
    [SerializeField] XRSimpleInteractable lever;       // on Arm/Handle_Grip: the big handle volume
    [SerializeField] Transform arm;
    [SerializeField] Transform cradle;                 // Arm/Cradle (touches the car's JackPoint)
    [SerializeField] float maxAngle = 15f;
    [SerializeField] float followSharpness = 12f;      // how quickly the arm follows the hand
    [SerializeField] float pullOutDistance = 0.15f;    // lowered: moving the hand this far sideways/back takes the jack out
    [SerializeField, Range(0, 1)] float liftedHaptic = 1f;
    [SerializeField] float liftedHapticDuration = 0.12f;
    [SerializeField] Renderer handleRenderer;          // the Arm mesh (shaft + T-bar), tinted while hovered
    [SerializeField] float hoverBrightness = 1.6f;

    public UnityEvent OnLifted;                        // clunk: hook the latch sound here later
    public UnityEvent OnLowered;

    public bool InSocket { get; private set; }
    public bool IsLifted { get; private set; }
    public float Fraction { get; private set; }        // 0 = arm down, 1 = fully lifted
    public float LiftHeight { get; private set; }      // cradle rise at full lift (m)
    public float CurrentRise => transform.InverseTransformPoint(cradle.position).y - cradleRestY;

    Quaternion armRest;
    float liftSign = 1f;
    float cradleRestY, gripRestY, gripLiftedY;
    Vector3 gripRestLocal;                             // handle grip at rest, in jack (root) space
    InteractionLayerMask normalLayers;
    IXRSelectInteractor leverHand;
    Vector3 grabOffset;                                // hand minus grip at grab (jack space): the handle volume is big
    int hoverCount;
    MaterialPropertyBlock hoverBlock;

    void Awake()
    {
        armRest = arm.localRotation;
        normalLayers = jackGrab.interactionLayers;

        // Measure which way the arm lifts the cradle, how far, and where the handle grip goes.
        cradleRestY = LocalY(cradle);
        gripRestLocal = transform.InverseTransformPoint(lever.transform.position);
        gripRestY = gripRestLocal.y;
        SetArm(1f, +1f); float upPlus = LocalY(cradle);
        SetArm(1f, -1f); float upMinus = LocalY(cradle);
        liftSign = upPlus >= upMinus ? 1f : -1f;
        SetArm(1f, liftSign);
        LiftHeight = LocalY(cradle) - cradleRestY;
        gripLiftedY = LocalY(lever.transform);
        SetArm(0f, liftSign);

        hoverBlock = new MaterialPropertyBlock();
        hoverBlock.SetColor("_BaseColor", Color.white * hoverBrightness);
    }

    void OnEnable()
    {
        socket.selectEntered.AddListener(OnSocketEntered);
        socket.selectExited.AddListener(OnSocketExited);
        lever.selectEntered.AddListener(OnLeverGrabbed);
        lever.selectExited.AddListener(OnLeverReleased);
        lever.hoverEntered.AddListener(OnHoverEntered);
        lever.hoverExited.AddListener(OnHoverExited);
        jackGrab.hoverEntered.AddListener(OnHoverEntered);
        jackGrab.hoverExited.AddListener(OnHoverExited);
    }

    void OnDisable()
    {
        socket.selectEntered.RemoveListener(OnSocketEntered);
        socket.selectExited.RemoveListener(OnSocketExited);
        lever.selectEntered.RemoveListener(OnLeverGrabbed);
        lever.selectExited.RemoveListener(OnLeverReleased);
        lever.hoverEntered.RemoveListener(OnHoverEntered);
        lever.hoverExited.RemoveListener(OnHoverExited);
        jackGrab.hoverEntered.RemoveListener(OnHoverEntered);
        jackGrab.hoverExited.RemoveListener(OnHoverExited);
    }

    void Update()
    {
        // Held: the hand height between the grip's rest and lifted heights sets the target. Let go: settle to the latch.
        float target = IsLifted ? 1f : 0f;
        if (leverHand != null)
        {
            // Where the grip would be, given where on the handle volume the hand grabbed.
            Vector3 hand = transform.InverseTransformPoint(leverHand.GetAttachTransform(lever).position) - grabOffset;
            target = Mathf.Clamp01(Mathf.InverseLerp(gripRestY, gripLiftedY, hand.y));

            // Lowered and the hand pulls away (not down): hand the jack over to the hand, out of the socket.
            Vector2 sideways = new Vector2(hand.x - gripRestLocal.x, hand.z - gripRestLocal.z);
            if (!IsLifted && Fraction < 0.1f && sideways.magnitude > pullOutDistance)
            {
                PullOut();
                return;
            }
        }

        Fraction = Mathf.Lerp(Fraction, target, 1f - Mathf.Exp(-followSharpness * Time.deltaTime));
        if (Mathf.Abs(Fraction - target) < 0.001f) Fraction = target;
        SetArm(Fraction, liftSign);

        // Latch only from the hand; Lift()/Lower() set the state directly and the arm just animates there.
        if (leverHand != null)
        {
            if (!IsLifted && Fraction > 0.9f) SetLifted(true);
            else if (IsLifted && Fraction < 0.1f) SetLifted(false);
        }
    }

    [ContextMenu("Lift")]
    public void Lift()
    {
        if (!InSocket) { Debug.Log($"[Jack] {name}: Lift ignored, not in its socket"); return; }
        SetLifted(true);
    }

    [ContextMenu("Lower")]
    public void Lower() => SetLifted(false);

    public void SetSocketActive(bool active) => socket.socketActive = active;

    void SetLifted(bool lifted)
    {
        if (IsLifted == lifted) return;
        IsLifted = lifted;
        if (lifted)
        {
            Buzz(liftedHaptic, liftedHapticDuration);
            OnLifted?.Invoke();
        }
        else OnLowered?.Invoke();
    }

    void OnSocketEntered(SelectEnterEventArgs args)
    {
        if (!ReferenceEquals(args.interactableObject, jackGrab)) return;
        InSocket = true;
        // Socketed: Jack layer only, so hands (Default) can't grab the body; the socket keeps holding it and the
        // handle volume is the lever.
        jackGrab.interactionLayers = InteractionLayerMask.GetMask("Jack");
    }

    void OnSocketExited(SelectExitEventArgs args)
    {
        if (!ReferenceEquals(args.interactableObject, jackGrab)) return;
        InSocket = false;
        jackGrab.interactionLayers = normalLayers;
        SetLifted(false);
        Fraction = 0f;
        SetArm(0f, liftSign);
    }

    // Same hand lets go of the lever and grabs the jack; that takes it from the socket (single select).
    void PullOut()
    {
        var hand = leverHand;
        var manager = lever.interactionManager;
        manager.SelectExit(hand, lever);
        jackGrab.interactionLayers = normalLayers;     // let the hand take it (the socket lets go)
        manager.SelectEnter(hand, (IXRSelectInteractable)jackGrab);
    }

    // Free jack: the handle volume is just a bigger way to grab the jack, so pass the hand straight to the jack grab.
    void OnLeverGrabbed(SelectEnterEventArgs args)
    {
        if (InSocket)
        {
            leverHand = args.interactorObject;
            grabOffset = transform.InverseTransformPoint(leverHand.GetAttachTransform(lever).position) - LocalPos(lever.transform);
            return;
        }
        var manager = lever.interactionManager;
        manager.SelectExit(args.interactorObject, lever);
        manager.SelectEnter(args.interactorObject, (IXRSelectInteractable)jackGrab);
    }

    void OnLeverReleased(SelectExitEventArgs args)
    {
        if (ReferenceEquals(args.interactorObject, leverHand)) leverHand = null;
    }

    // Brighter handle while any hand (not a socket) hovers the lever or the jack.
    void OnHoverEntered(HoverEnterEventArgs args)
    {
        if (args.interactorObject is XRSocketInteractor) return;
        if (++hoverCount == 1) handleRenderer.SetPropertyBlock(hoverBlock);
    }

    void OnHoverExited(HoverExitEventArgs args)
    {
        if (args.interactorObject is XRSocketInteractor) return;
        hoverCount = Mathf.Max(0, hoverCount - 1);
        if (hoverCount == 0) handleRenderer.SetPropertyBlock(null);
    }

    /// <summary>Handle is tinted (a hand hovers it); for tests.</summary>
    public bool HandleHighlighted => hoverCount > 0;

    void Buzz(float amplitude, float duration)
    {
        if (leverHand is Component c && c.GetComponentInParent<HapticImpulsePlayer>() is HapticImpulsePlayer haptics)
            haptics.SendHapticImpulse(amplitude, duration);
    }

    void SetArm(float fraction, float sign) => arm.localRotation = armRest * Quaternion.Euler(sign * maxAngle * fraction, 0, 0);

    float LocalY(Transform t) => transform.InverseTransformPoint(t.position).y;
    Vector3 LocalPos(Transform t) => transform.InverseTransformPoint(t.position);
}
