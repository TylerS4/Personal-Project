using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Invisible grab target over the top tyre of a TireWall stack. When a hand selects it, a new wheel of this size +
/// compound appears upright at the top tyre and is handed straight to that hand, if the team's allocation still has
/// one (TyreAllocation; practice = unlimited). Out of that size: a short buzz and a haptic bump, nothing spawns.
/// </summary>
[RequireComponent(typeof(XRSimpleInteractable))]
public class TyreStackSpawner : MonoBehaviour
{
    [SerializeField] WheelInfo.WheelSize size;
    [SerializeField] TyreCompound compound;
    [SerializeField] AudioSource audioSource;          // on the tyre wall
    [SerializeField] AudioClip emptyBuzz;

    XRSimpleInteractable target;

    public WheelInfo.WheelSize Size => size;
    public TyreCompound Compound => compound;

    void Awake() => target = GetComponent<XRSimpleInteractable>();
    void OnEnable() => target.selectEntered.AddListener(OnTaken);
    void OnDisable() => target.selectEntered.RemoveListener(OnTaken);

    void OnTaken(SelectEnterEventArgs args)
    {
        var hand = args.interactorObject;
        if (hand is XRSocketInteractor) return;
        var manager = target.interactionManager;
        var alloc = TyreAllocation.Instance;
        if (alloc != null && !alloc.TryTake(compound, size))
        {
            manager.SelectExit(hand, target);
            if (audioSource != null && emptyBuzz != null) audioSource.PlayOneShot(emptyBuzz, 0.6f);
            if (hand is Component c)
            {
                var haptics = c.GetComponentInParent<HapticImpulsePlayer>();
                if (haptics != null) haptics.SendHapticImpulse(0.8f, 0.15f);
            }
            Debug.Log($"[TyreWall] no {compound.Upper()} {size.ToString().ToUpperInvariant()} wheels left");
            return;
        }

        // Upright at the top tyre's centre, axle along the wall.
        var wheel = WheelFactory.Instance.Create(size, compound, transform.position, transform.rotation);
        manager.SelectExit(hand, target);
        manager.SelectEnter(hand, (IXRSelectInteractable)wheel.GetComponent<XRGrabInteractable>());
    }
}
