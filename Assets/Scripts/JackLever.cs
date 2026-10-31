using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Pit jack lever. While the jack sits in its socket, Arm/Handle_Grip becomes a lever (XRSimpleInteractable):
/// the hand's height drives the Arm rotation (0..maxAngle). Pushed past 90% it latches Lifted, raised back
/// below 10% it is Lowered. While Lifted the jack can't be grabbed or pulled out of the socket.
/// The lift direction (+ or - X) is measured from the model, so the mirrored rear jack works too.
/// </summary>
// Runs before PitCarController, so the car follows this frame's cradle height (no gap while lifting).
[DefaultExecutionOrder(XRInteractionUpdateOrder.k_InteractionManager - 20)]
public class JackLever : MonoBehaviour
{
    [SerializeField] XRGrabInteractable jackGrab;      // on this jack's root
    [SerializeField] XRSocketInteractor socket;        // this jack's socket under the car
    [SerializeField] XRSimpleInteractable lever;       // on Arm/Handle_Grip, enabled only while socketed
    [SerializeField] Transform arm;
    [SerializeField] Transform cradle;                 // Arm/Cradle (touches the car's JackPoint)
    [SerializeField] float maxAngle = 15f;
    [SerializeField] float followSharpness = 12f;      // how quickly the arm follows the hand
    [SerializeField] float pullOutDistance = 0.15f;    // lowered: moving the hand this far sideways/back takes the jack out
    [SerializeField, Range(0, 1)] float liftedHaptic = 1f;
    [SerializeField] float liftedHapticDuration = 0.12f;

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

        lever.enabled = false;
    }

    void OnEnable()
    {
        socket.selectEntered.AddListener(OnSocketEntered);
        socket.selectExited.AddListener(OnSocketExited);
        lever.selectEntered.AddListener(OnLeverGrabbed);
        lever.selectExited.AddListener(OnLeverReleased);
    }

    void OnDisable()
    {
        socket.selectEntered.RemoveListener(OnSocketEntered);
        socket.selectExited.RemoveListener(OnSocketExited);
        lever.selectEntered.RemoveListener(OnLeverGrabbed);
        lever.selectExited.RemoveListener(OnLeverReleased);
    }

    void Update()
    {
        // Held: the hand height between the grip's rest and lifted heights sets the target. Let go: settle to the latch.
        float target = IsLifted ? 1f : 0f;
        if (leverHand != null)
        {
            Vector3 hand = transform.InverseTransformPoint(leverHand.GetAttachTransform(lever).position);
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
        // Lifted: Jack layer only, so hands (Default) can't grab it but the socket keeps holding it.
        jackGrab.interactionLayers = lifted ? InteractionLayerMask.GetMask("Jack") : normalLayers;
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
        lever.enabled = true;
    }

    void OnSocketExited(SelectExitEventArgs args)
    {
        if (!ReferenceEquals(args.interactableObject, jackGrab)) return;
        InSocket = false;
        lever.enabled = false;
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
        manager.SelectEnter(hand, (IXRSelectInteractable)jackGrab);
    }

    void OnLeverGrabbed(SelectEnterEventArgs args) => leverHand = args.interactorObject;
    void OnLeverReleased(SelectExitEventArgs args) => leverHand = null;

    void Buzz(float amplitude, float duration)
    {
        if (leverHand is Component c && c.GetComponentInParent<HapticImpulsePlayer>() is HapticImpulsePlayer haptics)
            haptics.SendHapticImpulse(amplitude, duration);
    }

    void SetArm(float fraction, float sign) => arm.localRotation = armRest * Quaternion.Euler(sign * maxAngle * fraction, 0, 0);

    float LocalY(Transform t) => transform.InverseTransformPoint(t.position).y;
}
