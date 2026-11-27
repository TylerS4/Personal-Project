using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// The T-handle flap wrench (PitProps/FlapWrench, empty Tip). Grabbable; hangs on its holder by the gun hook
/// (socket, Wrench layer). Put its tip on a front wing adjuster (FlapAdjuster) and turn it: each click gives a short
/// haptic tick in the holding hand and a click sound (a dull one at the end of the range).
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class FlapWrench : MonoBehaviour
{
    [SerializeField] Transform tip;
    [SerializeField] AudioSource audioSource;
    [SerializeField] AudioClip click;
    [SerializeField, Range(0, 1)] float tickAmplitude = 0.45f;
    [SerializeField] float tickDuration = 0.03f;

    /// <summary>The wrench in the scene (there is one).</summary>
    public static FlapWrench Current { get; private set; }

    XRGrabInteractable grab;

    public Transform Tip => tip;
    /// <summary>From the handle to the tip.</summary>
    public Vector3 Axis => (tip.position - transform.position).normalized;
    /// <summary>The T-handle bar direction (model X).</summary>
    public Vector3 HandleAxis => transform.right;
    /// <summary>A hand holds it (not its holder socket).</summary>
    public bool IsHeld => grab.isSelected && !(grab.interactorsSelecting[0] is XRSocketInteractor);
    public FlapAdjuster EngagedOn { get; private set; }
    public int Clicks { get; private set; }

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        Current = this;
    }

    void OnDestroy() { if (Current == this) Current = null; }

    public void Engage(FlapAdjuster a) => EngagedOn = a;
    public void Disengage(FlapAdjuster a) { if (EngagedOn == a) EngagedOn = null; }

    /// <summary>One click (ok) or a click against the end stop (not ok).</summary>
    public void Tick(bool ok)
    {
        if (ok) Clicks++;
        if (audioSource != null && click != null)
        {
            audioSource.pitch = ok ? 1.2f : 0.7f;
            audioSource.PlayOneShot(click, ok ? 1f : 0.5f);
        }
        if (grab.isSelected && grab.interactorsSelecting[0] is Component c)
        {
            var haptics = c.GetComponentInParent<HapticImpulsePlayer>();
            if (haptics != null) haptics.SendHapticImpulse(ok ? tickAmplitude : tickAmplitude * 0.4f, tickDuration);
        }
    }
}
