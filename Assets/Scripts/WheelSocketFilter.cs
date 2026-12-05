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

    PitCarController car;         // set on hub sockets only (rack slots have no car)

    void Awake()
    {
        var socket = GetComponent<XRSocketInteractor>();
        socket.hoverFilters.Add(this);
        socket.selectFilters.Add(this);
        car = GetComponentInParent<PitCarController>();
    }

    public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable) =>
        (interactor is IXRSelectInteractor s && interactable is IXRSelectInteractable si && s.IsSelecting(si)) || Fits(interactable.transform);
    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) =>
        interactor.IsSelecting(interactable) || Fits(interactable.transform);   // the wheel it holds stays (arrival set)

    // Right size, and on a hub not the set this car arrived on during this stop (wheels fitted in the stop can go back on).
    bool Fits(Transform wheel) => wheel.TryGetComponent<WheelInfo>(out var info) && info.size == size &&
                                  !(car != null && info.arrivedOn == car && info.arrivedVisit == car.Visit);
}
