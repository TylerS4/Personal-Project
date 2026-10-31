using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Fills the tyre rack's top shelf sockets with new wheels of the called compound: slots 0-1 front, 2-3 rear.
/// Occupied slots are skipped. Runs once at the start of play; the debug panel's FILL RACK button calls it too.
/// </summary>
public class TireRackFiller : MonoBehaviour
{
    [SerializeField] XRSocketInteractor[] topSockets;  // on Slot_Top_0..3
    [SerializeField] PitStrategy strategy;

    void Start() => FillRack();

    [ContextMenu("Fill Rack")]
    public void FillRack()
    {
        for (int i = 0; i < topSockets.Length; i++)
        {
            var socket = topSockets[i];
            if (socket.hasSelection) continue;
            var size = i < 2 ? WheelInfo.WheelSize.Front : WheelInfo.WheelSize.Rear;
            var a = socket.attachTransform;
            var wheel = WheelFactory.Instance.Create(size, strategy.CalledCompound, a.position, a.rotation);
            socket.interactionManager.SelectEnter(socket, (IXRSelectInteractable)wheel.GetComponent<XRGrabInteractable>());
        }
    }
}
