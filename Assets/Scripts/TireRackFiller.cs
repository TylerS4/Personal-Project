using UnityEngine;

/// <summary>
/// Fills the tyre rack's top shelf with new wheels: slots 0-1 front, 2-3 rear. Occupied slots are skipped.
/// Runs once at the start of play; the debug panel's FILL RACK button calls FillRack() too.
/// </summary>
public class TireRackFiller : MonoBehaviour
{
    [SerializeField] Transform[] topSlots;             // Slot_Top_0..3
    [SerializeField] GameObject frontWheelPrefab;
    [SerializeField] GameObject rearWheelPrefab;
    [SerializeField] Transform wheelParent;            // --- INTERACTABLES ---

    void Start() => FillRack();

    [ContextMenu("Fill Rack")]
    public void FillRack()
    {
        for (int i = 0; i < topSlots.Length; i++)
        {
            if (Occupied(topSlots[i])) continue;
            var prefab = i < 2 ? frontWheelPrefab : rearWheelPrefab;
            var wheel = Instantiate(prefab, topSlots[i].position, topSlots[i].rotation, wheelParent);
            wheel.name = prefab.name + "_Rack" + i;
        }
    }

    // A wheel already sits in the slot if one of its colliders is at the slot centre.
    static bool Occupied(Transform slot)
    {
        foreach (var c in Physics.OverlapSphere(slot.position, 0.12f, ~0, QueryTriggerInteraction.Ignore))
            if (c.GetComponentInParent<WheelInfo>() != null) return true;
        return false;
    }
}
