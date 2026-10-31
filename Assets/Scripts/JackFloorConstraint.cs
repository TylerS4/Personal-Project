using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

/// <summary>
/// Grab transformer for the heavy pit jacks: while a hand holds the jack it stays on the floor and upright.
/// It follows the hand in X/Z and yaw only, with the handle grip under the hand. The jack keeps the heading it had
/// when grabbed and turns as the hand turns (no snap on pickup, e.g. when pulled out of its socket by the handle).
/// Sockets are left alone (they place the jack themselves).
/// </summary>
public class JackFloorConstraint : XRBaseGrabTransformer
{
    [SerializeField] Transform handleGrip;    // the jack's grab attach (handle grip at rest)

    float floorY;                             // root height when the jack stands on the floor
    float yawOffset;                          // jack yaw minus hand yaw, fixed at pickup
    float lastHandYaw;

    void Awake() => floorY = transform.position.y;

    public override void OnGrab(XRGrabInteractable grabInteractable)
    {
        var interactor = grabInteractable.interactorsSelecting[0];
        if (interactor is XRSocketInteractor) return;
        lastHandYaw = HandYaw(interactor.GetAttachTransform(grabInteractable), 0f);
        yawOffset = transform.eulerAngles.y - lastHandYaw;
    }

    public override void Process(XRGrabInteractable grabInteractable, XRInteractionUpdateOrder.UpdatePhase updatePhase,
                                 ref Pose targetPose, ref Vector3 localScale)
    {
        var interactor = grabInteractable.interactorsSelecting[0];
        if (interactor is XRSocketInteractor) return;

        var hand = interactor.GetAttachTransform(grabInteractable);
        lastHandYaw = HandYaw(hand, lastHandYaw);
        Quaternion yaw = Quaternion.Euler(0, lastHandYaw + yawOffset, 0);

        // Grip under the hand in X/Z, root kept at floor height.
        Vector3 grip = transform.InverseTransformPoint(handleGrip.position);
        Vector3 pos = hand.position - yaw * grip;
        pos.y = floorY;
        targetPose = new Pose(pos, yaw);
    }

    // Heading of the hand on the floor plane; keeps the previous one if the hand points straight up or down.
    static float HandYaw(Transform hand, float fallback)
    {
        Vector3 fwd = Vector3.ProjectOnPlane(hand.forward, Vector3.up);
        return fwd.sqrMagnitude > 0.01f ? Quaternion.LookRotation(fwd).eulerAngles.y : fallback;
    }
}
