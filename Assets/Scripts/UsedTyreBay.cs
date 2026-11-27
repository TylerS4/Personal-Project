using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Used-tyre return bay (PitProps/UsedTyreBay along the garage's -X wall): a wheel let go inside its ReturnZone
/// trigger is taken away with a thud. The used-tyre cart wheeled up to it (its centre within cartReach of the zone)
/// is unloaded one wheel at a time. In a race nobody else clears the box (except on Easy), so old wheels have to come
/// here between stops.
/// </summary>
public class UsedTyreBay : MonoBehaviour
{
    [SerializeField] BoxCollider zone;                 // trigger on ReturnZone
    [SerializeField] UsedTireCart cart;
    [SerializeField] AudioSource audioSource;
    [SerializeField] AudioClip thud;
    [SerializeField] float cartReach = 0.9f;           // m from the zone's edge
    [SerializeField] float unloadInterval = 0.35f;

    public int Returned { get; private set; }
    public bool CartAtBay { get; private set; }

    readonly HashSet<GameObject> taken = new HashSet<GameObject>();
    float nextUnload;

    void OnTriggerStay(Collider other)
    {
        var rb = other.attachedRigidbody;
        if (rb == null) return;
        var wheel = rb.GetComponent<WheelInfo>();
        if (wheel == null || !taken.Add(wheel.gameObject)) return;
        if (wheel.GetComponent<XRGrabInteractable>().isSelected) { taken.Remove(wheel.gameObject); return; }   // still held / in the cart
        Take(wheel.gameObject);
    }

    void Update()
    {
        taken.RemoveWhere(g => g == null);
        if (cart == null) return;
        Vector3 local = zone.transform.InverseTransformPoint(cart.transform.position) - zone.center;
        Vector3 half = zone.size * 0.5f + Vector3.one * cartReach;
        CartAtBay = Mathf.Abs(local.x) < half.x && Mathf.Abs(local.z) < half.z;
        if (CartAtBay && cart.Count > 0 && Time.time >= nextUnload)
        {
            nextUnload = Time.time + unloadInterval;
            if (cart.RemoveOne()) { Returned++; Thud(); }
        }
    }

    void Take(GameObject wheel)
    {
        Returned++;
        Thud();
        Destroy(wheel);
    }

    void Thud()
    {
        if (audioSource != null && thud != null) audioSource.PlayOneShot(thud);
    }
}
