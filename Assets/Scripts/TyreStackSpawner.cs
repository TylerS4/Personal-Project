using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Invisible grab target over the top tyre of a TireWall stack (infinite supply). When a hand selects it, a new
/// wheel of this size + compound appears upright at the top tyre and is handed straight to that hand.
/// </summary>
[RequireComponent(typeof(XRSimpleInteractable))]
public class TyreStackSpawner : MonoBehaviour
{
    [SerializeField] WheelInfo.WheelSize size;
    [SerializeField] TyreCompound compound;

    XRSimpleInteractable target;

    void Awake() => target = GetComponent<XRSimpleInteractable>();
    void OnEnable() => target.selectEntered.AddListener(OnTaken);
    void OnDisable() => target.selectEntered.RemoveListener(OnTaken);

    void OnTaken(SelectEnterEventArgs args)
    {
        var hand = args.interactorObject;
        if (hand is XRSocketInteractor) return;

        // Upright at the top tyre's centre, axle along the wall.
        var wheel = WheelFactory.Instance.Create(size, compound, transform.position, transform.rotation);
        var manager = target.interactionManager;
        manager.SelectExit(hand, target);
        manager.SelectEnter(hand, (IXRSelectInteractable)wheel.GetComponent<XRGrabInteractable>());
    }
}
