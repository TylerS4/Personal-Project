using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Hover + select filter for a hub socket: front hubs only take front wheels, rear hubs only rear wheels.
/// </summary>
[RequireComponent(typeof(XRSocketInteractor))]
public class WheelSocketFilter : MonoBehaviour, IXRHoverFilter, IXRSelectFilter
{
    [SerializeField] WheelInfo.WheelSize size;

    public bool canProcess => isActiveAndEnabled;

    void Awake()
    {
        var socket = GetComponent<XRSocketInteractor>();
        socket.hoverFilters.Add(this);
        socket.selectFilters.Add(this);
    }

    public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable) => Fits(interactable.transform);
    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => Fits(interactable.transform);

    bool Fits(Transform wheel) => wheel.TryGetComponent<WheelInfo>(out var info) && info.size == size;
}
