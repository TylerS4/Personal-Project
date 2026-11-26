using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>Hover + select filter for a wing stand slot: it only takes wings of one level (rear wing setup stand).</summary>
[RequireComponent(typeof(XRSocketInteractor))]
public class WingSlotFilter : MonoBehaviour, IXRHoverFilter, IXRSelectFilter
{
    [SerializeField] WingInfo.Level level;

    public bool canProcess => isActiveAndEnabled;

    void Awake()
    {
        var socket = GetComponent<XRSocketInteractor>();
        socket.hoverFilters.Add(this);
        socket.selectFilters.Add(this);
    }

    public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable) => Fits(interactable.transform);
    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => Fits(interactable.transform);

    bool Fits(Transform wing) => wing.TryGetComponent<WingInfo>(out var info) && info.level == level;
}
