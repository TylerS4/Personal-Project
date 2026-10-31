using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Tints renderers brighter (material property block, no new shader) while a hand hovers the interactable.
/// Sockets don't count. Used on the front wings.
/// </summary>
[RequireComponent(typeof(XRBaseInteractable))]
public class HoverTint : MonoBehaviour
{
    [SerializeField] Renderer[] renderers;
    [SerializeField] float brightness = 1.6f;

    XRBaseInteractable interactable;
    MaterialPropertyBlock block;
    int hoverCount;

    public bool Highlighted => hoverCount > 0;

    void Awake()
    {
        interactable = GetComponent<XRBaseInteractable>();
        block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", Color.white * brightness);
    }

    void OnEnable()
    {
        interactable.hoverEntered.AddListener(OnHoverEntered);
        interactable.hoverExited.AddListener(OnHoverExited);
    }

    void OnDisable()
    {
        interactable.hoverEntered.RemoveListener(OnHoverEntered);
        interactable.hoverExited.RemoveListener(OnHoverExited);
    }

    void OnHoverEntered(HoverEnterEventArgs args)
    {
        if (args.interactorObject is XRSocketInteractor) return;
        if (++hoverCount == 1) Apply(block);
    }

    void OnHoverExited(HoverExitEventArgs args)
    {
        if (args.interactorObject is XRSocketInteractor) return;
        hoverCount = Mathf.Max(0, hoverCount - 1);
        if (hoverCount == 0) Apply(null);
    }

    void Apply(MaterialPropertyBlock b)
    {
        foreach (var r in renderers) r.SetPropertyBlock(b);
    }
}
