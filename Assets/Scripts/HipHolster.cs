using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Hip holster for the wheel gun, under the XR Origin. Follows the body, not the head: the head position dropped to
/// hipHeight above the rig floor, offset to one side and a little forward of the head's yaw, turning with head yaw
/// only (smoothed, no pitch/roll). Snaps instead of gliding after a teleport. The socket (Gun layer) is a child.
/// While something sits in the holster its colliders go on the GrabZone physics layer (hands still find it, physics
/// ignores it), so a holstered gun never pushes the player or the car.
/// Side and height come from GameSettings (BODY tab): side mirrors the offset (a holstered gun moves over with it),
/// height = GameSettings.HolsterHeight (0.85 m, or 48.6% of a calibrated player height, plus the offset) while standing;
/// when the head drops below its standing height (crouching) the holster drops 0.75x as much, so it stays at the hip.
/// </summary>
// Before the interaction manager, so the holstered gun follows the holster in the same frame.
[DefaultExecutionOrder(XRInteractionUpdateOrder.k_InteractionManager - 5)]
public class HipHolster : MonoBehaviour
{
    public enum Side { Left = -1, Right = 1 }

    [SerializeField] Transform rig;                    // XR Origin root (its y = the floor)
    [SerializeField] Transform head;                   // Main Camera
    [SerializeField] XRSocketInteractor socket;
    [SerializeField] Side side = Side.Right;
    [SerializeField] float hipHeight = 0.85f;          // m above the rig floor while standing
    [Header("Crouch")]
    [SerializeField] float crouchFollow = 0.75f;       // the hip drops this much per metre the head drops (squat ~0.85, bend ~0.1)
    [SerializeField] float crouchDeadZone = 0.05f;     // head drops smaller than this (nodding, posture) don't move it
    [SerializeField] float minHipHeight = 0.3f;
    [SerializeField] float sideOffset = 0.25f;         // gun is 0.17 m wide: its inner face stays ~17 cm off the body's centre
    [SerializeField] float forwardOffset = 0.05f;
    [SerializeField] float yawSharpness = 6f;          // higher = turns with the head faster
    [SerializeField] float followSharpness = 20f;
    [SerializeField] float snapDistance = 0.75f;       // further than this (teleport): jump, don't glide

    readonly Dictionary<GameObject, int> savedLayers = new Dictionary<GameObject, int>();
    float yaw;
    bool placed;
    float standingHead;            // highest head height above the floor seen (= standing); reset when settings change

    /// <summary>Holster position relative to the head, in the head's yaw frame (x = side, y = above the floor).</summary>
    public Vector3 Offset => new Vector3((int)side * sideOffset, CurrentHipHeight, forwardOffset);

    /// <summary>Holster height above the floor right now: the standing height, lowered while the head is below its standing height.</summary>
    public float CurrentHipHeight
    {
        get
        {
            float drop = Mathf.Max(0f, standingHead - (head.position.y - rig.position.y) - crouchDeadZone);
            return Mathf.Max(minHipHeight, hipHeight - drop * crouchFollow);
        }
    }

    void OnEnable()
    {
        socket.selectEntered.AddListener(OnHolstered);
        socket.selectExited.AddListener(OnDrawn);
        GameSettings.Changed += OnSettingsChanged;
        OnSettingsChanged("All");
    }

    void OnDisable()
    {
        socket.selectEntered.RemoveListener(OnHolstered);
        socket.selectExited.RemoveListener(OnDrawn);
        GameSettings.Changed -= OnSettingsChanged;
    }

    void OnSettingsChanged(string key)
    {
        side = GameSettings.HolsterSide == GameSettings.Hand.Left ? Side.Left : Side.Right;
        hipHeight = GameSettings.HolsterHeight;
        standingHead = 0f;         // seated mode / height changes move the head: measure standing again
    }

    void Update()
    {
        // Standing head height: the highest the head has been (capped, in case the headset is lifted above the head).
        standingHead = Mathf.Max(standingHead, Mathf.Min(head.position.y - rig.position.y, 2.2f));
        float hip = CurrentHipHeight;

        Vector3 fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.ProjectOnPlane(head.up, Vector3.up);   // looking straight down
        float targetYaw = Quaternion.LookRotation(fwd).eulerAngles.y;

        Quaternion rot = Quaternion.Euler(0, targetYaw, 0);
        Vector3 target = new Vector3(head.position.x, rig.position.y + hip, head.position.z)
                       + rot * new Vector3((int)side * sideOffset, 0, forwardOffset);

        if (!placed || Vector3.Distance(transform.position, target) > snapDistance)
        {
            yaw = targetYaw;
            transform.SetPositionAndRotation(target, rot);
            placed = true;
            return;
        }
        yaw = Mathf.LerpAngle(yaw, targetYaw, 1f - Mathf.Exp(-yawSharpness * Time.deltaTime));
        rot = Quaternion.Euler(0, yaw, 0);
        target = new Vector3(head.position.x, rig.position.y + hip, head.position.z)
               + rot * new Vector3((int)side * sideOffset, 0, forwardOffset);
        transform.SetPositionAndRotation(Vector3.Lerp(transform.position, target, 1f - Mathf.Exp(-followSharpness * Time.deltaTime)), rot);
    }

    void OnHolstered(SelectEnterEventArgs args)
    {
        int grabZone = LayerMask.NameToLayer("GrabZone");
        foreach (var c in ((XRBaseInteractable)args.interactableObject).colliders)
        {
            if (c == null || savedLayers.ContainsKey(c.gameObject)) continue;
            savedLayers[c.gameObject] = c.gameObject.layer;
            c.gameObject.layer = grabZone;
        }
    }

    void OnDrawn(SelectExitEventArgs args)
    {
        foreach (var kv in savedLayers) if (kv.Key != null) kv.Key.layer = kv.Value;
        savedLayers.Clear();
    }
}
