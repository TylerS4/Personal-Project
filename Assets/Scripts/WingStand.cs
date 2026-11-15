using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Two-level wing stand: top socket = spare wing (filled with a High wing at the start and by FillSpare), bottom
/// socket = empty slot for the damaged wing that comes off the car.
/// </summary>
public class WingStand : MonoBehaviour
{
    [SerializeField] XRSocketInteractor topSocket;
    [SerializeField] XRSocketInteractor bottomSocket;
    [SerializeField] GameObject sparePrefab;           // Assets/Prefabs/FrontWing_High.prefab
    [SerializeField] Transform wingParent;             // --- INTERACTABLES ---

    public XRSocketInteractor TopSocket => topSocket;
    public XRSocketInteractor BottomSocket => bottomSocket;

    void Start() => FillSpare();

    /// <summary>Race housekeeping: the damaged wing (in the bottom slot or lying around) is taken away.</summary>
    public void ClearDamaged()
    {
        if (bottomSocket.hasSelection)
        {
            var wing = bottomSocket.interactablesSelected[0];
            bottomSocket.interactionManager.SelectExit(bottomSocket, wing);
            Destroy(wing.transform.gameObject);
        }
        foreach (var w in wingParent.GetComponentsInChildren<WingInfo>())
            if (w.level == WingInfo.Level.Damaged && !w.GetComponent<XRGrabInteractable>().isSelected) Destroy(w.gameObject);
    }

    /// <summary>Put a new High wing in the top slot if it's empty.</summary>
    [ContextMenu("Fill Spare")]
    public void FillSpare()
    {
        if (topSocket.hasSelection) return;
        var a = topSocket.attachTransform;
        var wing = Instantiate(sparePrefab, a.position, a.rotation, wingParent);
        wing.name = "FrontWing_High";
        topSocket.interactionManager.SelectEnter(topSocket, (IXRSelectInteractable)wing.GetComponent<XRGrabInteractable>());
    }
}
