using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// A bit of track debris (paper, rubber, a visor tear-off) stuck in a sidepod inlet (SidepodDebris). Held still in
/// the inlet until a hand grabs it; then it's loose: dropped, it falls and disappears after a few seconds on the
/// floor, or at once in the debris bin (DebrisBin).
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class DebrisPiece : MonoBehaviour
{
    [SerializeField] float floorLife = 3f;             // s lying still before it goes

    XRGrabInteractable grab;
    Rigidbody rb;
    SidepodDebris owner;
    float still;

    public bool Attached => owner != null;
    public bool Held => grab.isSelected;

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        rb = GetComponent<Rigidbody>();
        grab.selectEntered.AddListener(OnGrabbed);
    }

    void OnDestroy()
    {
        if (grab != null) grab.selectEntered.RemoveListener(OnGrabbed);
        if (owner != null) owner.Removed(this);
    }

    /// <summary>Stuck in an inlet of this car (kinematic, child of the inlet).</summary>
    public void Attach(SidepodDebris by)
    {
        owner = by;
        rb.isKinematic = true;
        rb.useGravity = false;
    }

    void OnGrabbed(SelectEnterEventArgs args)
    {
        if (owner == null) return;
        var o = owner;
        owner = null;
        transform.SetParent(o.LooseParent, true);
        o.Removed(this);
    }

    void Update()
    {
        if (owner != null || grab.isSelected) { still = 0f; return; }
        // Loose and let go: physics from now on (the grab restores its old kinematic flag on release).
        if (rb.isKinematic) { rb.isKinematic = false; rb.useGravity = true; }
        if (transform.position.y < -2f) { Destroy(gameObject); return; }
        still = rb.linearVelocity.sqrMagnitude < 0.04f ? still + Time.deltaTime : 0f;
        if (still > floorLife) Destroy(gameObject);
    }
}
