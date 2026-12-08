using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Haptics for the world-space canvas panels (Options menu, start / setup / end / corner panels). XRI gives haptics
/// for interactables but not for uGUI, so this watches every UI interactor on the rig (near-far rays and pokes):
/// a light tick when it moves onto a new button, slider or toggle, a firmer pulse when it presses one.
/// Runs in Update, which keeps going while the Options menu pauses the game (Time.timeScale 0). Strength and on/off
/// follow Options > GAMEPLAY > Haptics through each controller's HapticImpulsePlayer.amplitudeMultiplier.
/// </summary>
public class UIHaptics : MonoBehaviour
{
    [SerializeField, Range(0, 1)] float hoverAmplitude = 0.12f;
    [SerializeField] float hoverDuration = 0.025f;
    [SerializeField, Range(0, 1)] float pressAmplitude = 0.45f;
    [SerializeField] float pressDuration = 0.06f;

    class Watched
    {
        public IUIInteractor interactor;
        public HapticImpulsePlayer haptics;
        public Selectable hovered;
        public bool selectWas;
    }

    readonly List<Watched> watched = new List<Watched>();

    /// <summary>Pulses sent so far (for tests).</summary>
    public int HoverPulses { get; private set; }
    public int PressPulses { get; private set; }

    void Awake()
    {
        foreach (var mb in GetComponentsInChildren<MonoBehaviour>(true))
            if (mb is IUIInteractor ui && mb.GetComponentInParent<HapticImpulsePlayer>(true) is HapticImpulsePlayer h)
                watched.Add(new Watched { interactor = ui, haptics = h });
    }

    void Update()
    {
        foreach (var w in watched)
        {
            var mb = (MonoBehaviour)w.interactor;
            Selectable target = null;
            bool select = false;
            if (mb != null && mb.isActiveAndEnabled && w.interactor.TryGetUIModel(out var model))
            {
                var go = model.currentRaycast.gameObject;
                target = go != null ? go.GetComponentInParent<Selectable>() : null;
                if (target != null && !target.IsInteractable()) target = null;
                select = model.select;
            }

            if (target != null && target != w.hovered)
            {
                w.haptics.SendHapticImpulse(hoverAmplitude, hoverDuration);
                HoverPulses++;
            }
            if (target != null && select && !w.selectWas)
            {
                w.haptics.SendHapticImpulse(pressAmplitude, pressDuration);
                PressPulses++;
            }
            w.hovered = target;
            w.selectWas = select;
        }
    }
}
