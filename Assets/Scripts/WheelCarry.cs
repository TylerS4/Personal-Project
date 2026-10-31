using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

/// <summary>
/// Makes a wheel feel heavy in one hand: it hangs lower than the hand and trails behind (strong smoothing).
/// With two hands XRGrabInteractable's normal multi-hand grab takes over (no drop, no smoothing).
/// Runs after XRGeneralGrabTransformer in the single-grab chain; sockets are left alone.
/// </summary>
public class WheelCarry : XRBaseGrabTransformer
{
    [SerializeField] float oneHandDrop = 0.12f;        // m below where the hand holds it
    [SerializeField] float oneHandSmoothing = 4f;      // lower = more trailing

    public override void OnGrab(XRGrabInteractable grabInteractable) => UpdateFeel(grabInteractable);

    public override void OnGrabCountChanged(XRGrabInteractable grabInteractable, Pose targetPose, Vector3 localScale) =>
        UpdateFeel(grabInteractable);

    public override void Process(XRGrabInteractable grabInteractable, XRInteractionUpdateOrder.UpdatePhase updatePhase,
                                 ref Pose targetPose, ref Vector3 localScale)
    {
        if (OneHand(grabInteractable)) targetPose.position += Vector3.down * oneHandDrop;
    }

    // Smoothing only for a single hand; sockets and two hands snap/follow exactly. Tighten is 0 while heavy: it's a
    // fixed per-frame pull, which at high frame rates would cancel the trailing.
    void UpdateFeel(XRGrabInteractable grab)
    {
        bool heavy = OneHand(grab);
        grab.smoothPosition = heavy;
        grab.smoothRotation = heavy;
        grab.smoothPositionAmount = oneHandSmoothing;
        grab.smoothRotationAmount = oneHandSmoothing;
        grab.tightenPosition = heavy ? 0f : 0.1f;
        grab.tightenRotation = heavy ? 0f : 0.1f;
    }

    static bool OneHand(XRGrabInteractable grab) =>
        grab.interactorsSelecting.Count == 1 && !(grab.interactorsSelecting[0] is XRSocketInteractor);
}
