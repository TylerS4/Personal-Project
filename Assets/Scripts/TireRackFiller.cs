using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Fills the tyre rack's top shelf sockets with new wheels of the called compound: slots 0-1 front, 2-3 rear.
/// Occupied slots are skipped. The game flow calls it when Practice starts; the debug panel's FILL RACK button too.
/// A race starts with an empty rack (EmptyRack): fetching the tyres from the wall is the job.
/// </summary>
public class TireRackFiller : MonoBehaviour
{
    [SerializeField] XRSocketInteractor[] topSockets;  // on Slot_Top_0..3
    [SerializeField] PitStrategy strategy;

    /// <summary>Take every wheel off the rack (both shelves) and destroy it.</summary>
    public void EmptyRack()
    {
        foreach (var socket in GetComponentsInChildren<XRSocketInteractor>())
        {
            if (!socket.hasSelection) continue;
            var wheel = socket.interactablesSelected[0];
            socket.interactionManager.SelectExit(socket, wheel);
            Destroy(wheel.transform.gameObject);
        }
    }

    [ContextMenu("Fill Rack")]
    public void FillRack() => FillRack(strategy.CalledCompound);

    /// <summary>Fill the empty top slots with this compound (Easy races: the engineer's call, ready on the rack).</summary>
    public void FillRack(TyreCompound compound)
    {
        for (int i = 0; i < topSockets.Length; i++)
        {
            var socket = topSockets[i];
            if (socket.hasSelection) continue;
            var size = i < 2 ? WheelInfo.WheelSize.Front : WheelInfo.WheelSize.Rear;
            var a = socket.attachTransform;
            var wheel = WheelFactory.Instance.Create(size, compound, a.position, a.rotation);
            socket.interactionManager.SelectEnter(socket, (IXRSelectInteractable)wheel.GetComponent<XRGrabInteractable>());
        }
    }
}
