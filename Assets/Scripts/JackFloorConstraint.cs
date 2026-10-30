using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

/// <summary>
/// Grab transformer for the heavy pit jacks: while a hand holds the jack it stays on the floor and upright.
/// It follows the hand in X/Z and yaw only, with the handle grip under the hand and the jack body out in front.
/// Sockets are left alone (they place the jack themselves).
/// </summary>
public class JackFloorConstraint : XRBaseGrabTransformer
{
    [SerializeField] Transform handleGrip;    // the jack's grab attach (handle grip at rest)

    float floorY;                             // root height when the jack stands on the floor

    void Awake() => floorY = transform.position.y;

    public override void Process(XRGrabInteractable grabInteractable, XRInteractionUpdateOrder.UpdatePhase updatePhase,
                                 ref Pose targetPose, ref Vector3 localScale)
    {
        var interactor = grabInteractable.interactorsSelecting[0];
        if (interactor is XRSocketInteractor) return;

        var hand = interactor.GetAttachTransform(grabInteractable);

        // Grip position in the jack's own (root) space, flattened: the handle direction from the cradle.
        Vector3 grip = transform.InverseTransformPoint(handleGrip.position);
        Vector3 handleDir = new Vector3(grip.x, 0, grip.z);

        // Yaw only: point the jack body (opposite the handle) where the hand points.
        Vector3 fwd = Vector3.ProjectOnPlane(hand.forward, Vector3.up);
        Quaternion yaw = fwd.sqrMagnitude > 0.01f
            ? Quaternion.LookRotation(fwd) * Quaternion.Inverse(Quaternion.LookRotation(-handleDir))
            : Quaternion.Euler(0, transform.eulerAngles.y, 0);

        // Grip under the hand in X/Z, root kept at floor height.
        Vector3 pos = hand.position - yaw * grip;
        pos.y = floorY;
        targetPose = new Pose(pos, yaw);
    }
}
