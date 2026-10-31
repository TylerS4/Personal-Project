using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>Used-tyre cart: four sockets (UsedSlot_0..3, any wheel). EmptyCart() takes the wheels away.</summary>
public class UsedTireCart : MonoBehaviour
{
    [SerializeField] XRSocketInteractor[] slots;

    [ContextMenu("Empty Cart")]
    public void EmptyCart()
    {
        foreach (var slot in slots)
        {
            if (!slot.hasSelection) continue;
            var wheel = slot.interactablesSelected[0];
            slot.interactionManager.SelectExit(slot, wheel);
            Destroy(wheel.transform.gameObject);
        }
    }
}
