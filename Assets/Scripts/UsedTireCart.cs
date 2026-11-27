using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>Used-tyre cart: four sockets (UsedSlot_0..3, any wheel). Pushable by its handle (floor constraint like
/// the jacks). EmptyCart() takes the wheels away (debug panel, Easy races); the return bay unloads it one wheel at a
/// time (RemoveOne).</summary>
public class UsedTireCart : MonoBehaviour
{
    [SerializeField] XRSocketInteractor[] slots;

    /// <summary>Wheels on the cart.</summary>
    public int Count
    {
        get
        {
            int n = 0;
            foreach (var s in slots) if (s.hasSelection) n++;
            return n;
        }
    }

    public int Capacity => slots.Length;

    [ContextMenu("Empty Cart")]
    public void EmptyCart()
    {
        while (RemoveOne()) { }
    }

    /// <summary>Takes one wheel off the cart (destroyed). False when it's empty.</summary>
    public bool RemoveOne()
    {
        foreach (var slot in slots)
        {
            if (!slot.hasSelection) continue;
            var wheel = slot.interactablesSelected[0];
            slot.interactionManager.SelectExit(slot, wheel);
            Destroy(wheel.transform.gameObject);
            return true;
        }
        return false;
    }
}
