using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Setup stand in the garage (RearWingStand model): Slot_High holds a High rear wing, Slot_Low a Low one (each slot
/// only takes its own kind, WingSlotFilter). Fill() puts a fresh wing in each empty slot and clears rear wings
/// left lying around.
/// </summary>
public class RearWingStand : MonoBehaviour
{
    [SerializeField] XRSocketInteractor highSlot, lowSlot;
    [SerializeField] GameObject highPrefab, lowPrefab;   // Assets/Prefabs/RearWing_High / _Low
    [SerializeField] Transform wingParent;               // --- INTERACTABLES ---

    public XRSocketInteractor HighSlot => highSlot;
    public XRSocketInteractor LowSlot => lowSlot;

    void Start() => Fill();

    [ContextMenu("Fill")]
    public void Fill()
    {
        // Rear wings nobody holds and nothing socketed (dropped on the floor): gone.
        foreach (var grab in wingParent.GetComponentsInChildren<XRGrabInteractable>())
            if (grab.name.StartsWith("RearWing_") && !grab.isSelected) Destroy(grab.gameObject);
        Put(highSlot, highPrefab, "RearWing_High");
        Put(lowSlot, lowPrefab, "RearWing_Low");
    }

    void Put(XRSocketInteractor slot, GameObject prefab, string name)
    {
        if (slot.hasSelection) return;
        var a = slot.attachTransform;
        var wing = Instantiate(prefab, a.position, a.rotation, wingParent);
        wing.name = name;
        slot.socketActive = true;
        slot.interactionManager.SelectEnter(slot, (IXRSelectInteractable)wing.GetComponent<XRGrabInteractable>());
    }
}
