using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// The player's body (the XR Origin's CharacterController) ignores every grabbable or pressable object: jacks, wheels,
/// the gun, wings, wrench, debris, the cart... (2026-12-02 playtest: walking over a jack stepped the player up onto it,
/// and while holding something the player then stood on it and stayed up until letting go). Walls, the car, the rack
/// and the boundary still block. Objects made later (wheels from the wall, debris) are handled when they register.
/// On the XR Origin, added by the builder.
/// </summary>
public class PlayerPropCollision : MonoBehaviour
{
    [SerializeField] CharacterController body;
    [SerializeField] XRInteractionManager manager;

    void Start()
    {
        if (body == null) body = GetComponent<CharacterController>();
        if (manager == null) manager = FindFirstObjectByType<XRInteractionManager>();
        foreach (var i in FindObjectsByType<XRBaseInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Ignore(i);
        if (manager != null) manager.interactableRegistered += OnRegistered;
    }

    void OnDestroy()
    {
        if (manager != null) manager.interactableRegistered -= OnRegistered;
    }

    void OnRegistered(InteractableRegisteredEventArgs args)
    {
        if (args.interactableObject is XRBaseInteractable i) Ignore(i);
    }

    void Ignore(XRBaseInteractable i)
    {
        if (body == null || i == null) return;
        foreach (var c in i.GetComponentsInChildren<Collider>(true))
            if (c != null && c != body) Physics.IgnoreCollision(body, c, true);
    }
}
