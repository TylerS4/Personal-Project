using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// No grabbing from afar (2026-12-02 playtest): on each hand's Near-Far Interactor, hover and select only work on objects
/// within reach of the hand (closest collider point within maxDistance of the hand). The pointer ray still works for
/// the 3D buttons (RELEASE, pit console BOX CAR 1/2, debug panel), for the canvas panels (start / end / setup / options:
/// those go through the UI module, not through interactables) and for teleport (its own interactor).
/// Added to both Near-Far Interactors by the builder.
/// </summary>
[RequireComponent(typeof(NearFarInteractor))]
public class NearOnlyGrabFilter : MonoBehaviour, IXRHoverFilter, IXRSelectFilter
{
    [SerializeField] float maxDistance = 0.25f;        // m from the hand to the object's nearest surface

    NearFarInteractor interactor;

    public bool canProcess => isActiveAndEnabled;

    void Awake()
    {
        interactor = GetComponent<NearFarInteractor>();
        interactor.hoverFilters.Add(this);
        interactor.selectFilters.Add(this);
    }

    void OnDestroy()
    {
        if (interactor == null) return;
        interactor.hoverFilters.Remove(this);
        interactor.selectFilters.Remove(this);
    }

    public bool Process(IXRHoverInteractor hover, IXRHoverInteractable target) => Allowed(target);
    public bool Process(IXRSelectInteractor select, IXRSelectInteractable target) => Allowed(target);

    bool Allowed(IXRInteractable target)
    {
        // Something already in this hand stays there (a far check would drop it once the attach point moves).
        if (target is IXRSelectInteractable s && interactor.IsSelecting(s)) return true;
        if (IsRayButton(target.transform)) return true;
        return target is XRBaseInteractable b && SurfaceDistanceSqr(b) <= maxDistance * maxDistance;
    }

    // Squared distance from the hand to the nearest point on any of the object's colliders. (XRI's own
    // GetDistanceSqrToInteractor measures to the collider's transform position: a wheel's centre, a jack's floor-level
    // root, so only those spots could be grabbed.)
    float SurfaceDistanceSqr(XRBaseInteractable b)
    {
        Vector3 hand = interactor.GetAttachTransform(b).position;
        float best = float.MaxValue;
        foreach (var c in b.colliders)
        {
            if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;
            bool exact = !(c is MeshCollider mc) || mc.convex;           // ClosestPoint needs a convex shape
            Vector3 p = exact ? c.ClosestPoint(hand) : c.bounds.ClosestPoint(hand);
            best = Mathf.Min(best, (p - hand).sqrMagnitude);
        }
        return best;
    }

    /// <summary>The 3D buttons that may still be pressed with the pointer ray.</summary>
    public static bool IsRayButton(Transform t) =>
        t.GetComponentInParent<ReleaseButton>() != null ||
        t.GetComponentInParent<PitConsole>() != null ||
        t.GetComponentInParent<PitDebugPanel>() != null;
}
