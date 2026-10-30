using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Hover + select filter for a jack socket: only its own jack (front or rear) may hover or snap in.
/// Both jacks share the "Jack" interaction layer, so the layer alone can't tell them apart.
/// </summary>
[RequireComponent(typeof(XRSocketInteractor))]
public class JackSocketFilter : MonoBehaviour, IXRHoverFilter, IXRSelectFilter
{
    [SerializeField] XRGrabInteractable allowedJack;

    public bool canProcess => isActiveAndEnabled;

    void Awake()
    {
        var socket = GetComponent<XRSocketInteractor>();
        socket.hoverFilters.Add(this);
        socket.selectFilters.Add(this);
    }

    public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable) => ReferenceEquals(interactable, allowedJack);
    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => ReferenceEquals(interactable, allowedJack);
}
