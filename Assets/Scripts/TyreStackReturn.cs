using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Put-back volume over a TireWall stack: a new wheel of this stack's size and compound (never fitted, no wear) let
/// go here goes back on the stack and back into the allocation (with a soft thud).
/// </summary>
public class TyreStackReturn : MonoBehaviour
{
    [SerializeField] TyreStackSpawner stack;
    [SerializeField] AudioSource audioSource;
    [SerializeField] AudioClip thud;

    public int Returned { get; private set; }

    void OnTriggerStay(Collider other)
    {
        var rb = other.attachedRigidbody;
        var w = rb != null ? rb.GetComponent<WheelInfo>() : null;
        if (w == null || w.used || w.fitted || w.Wear > 0f || w.size != stack.Size || w.compound != stack.Compound) return;
        if (w.GetComponent<XRGrabInteractable>().isSelected) return;
        if (TyreAllocation.Instance != null) TyreAllocation.Instance.Return(w.compound, w.size);
        Returned++;
        if (audioSource != null && thud != null) audioSource.PlayOneShot(thud, 0.7f);
        Debug.Log($"[TyreWall] {w.compound.Upper()} {w.size.ToString().ToUpperInvariant()} put back");
        Destroy(w.gameObject);
    }
}
