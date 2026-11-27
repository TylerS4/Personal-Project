using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Dev-only panel in the garage: SEND CAR / RELEASE / FILL RACK / CALL / EMPTY CART / DAMAGE NEXT buttons plus a status label
/// ("CAR: STOPPED  LIGHT: RED (FR LOOSE)", and the latest mistake in red). RELEASE here is a dev override: it ignores
/// penalties (an unsafe press does nothing instead of an UNSAFE penalty; the car's own release rule still applies).
/// Buttons are XRSimpleInteractables (select = press, short haptic pulse, cap dips while held).
/// FILL RACK also refills the spare front wing. DAMAGE NEXT toggles a damaged front wing on the next car (one car).
/// FLAP calls a random front wing flap change (+-1..2) for the car in the box; DEBRIS puts 1-3 pieces in a sidepod.
/// In the Editor: N = send car, R = release, F = fill rack, C = cycle the call, E = empty cart, D = damage next,
/// G = flap call, B = debris.
/// </summary>
public class PitDebugPanel : MonoBehaviour
{
    [SerializeField] PitBox box;                       // SEND CAR sends car 1; the rest acts on the car in the box
    PitCarController car => box.Active;
    [SerializeField] ReleaseLight releaseLight;
    [SerializeField] TireRackFiller rack;
    [SerializeField] PitStrategy strategy;
    [SerializeField] UsedTireCart cart;
    [SerializeField] WingStand wingStand;
    [SerializeField] XRSimpleInteractable sendButton, releaseButton, fillButton, callButton, emptyButton, damageButton;
    [SerializeField] Transform sendCap, releaseCap, fillCap, callCap, emptyCap, damageCap;
    [SerializeField] TextMeshPro statusLabel;
    [SerializeField] TextMeshPro callLabel;
    [SerializeField] TextMeshPro damageLabel;
    [SerializeField] CrewTasks tasks;
    [SerializeField] XRSimpleInteractable flapButton, debrisButton;
    [SerializeField] Transform flapCap, debrisCap;
    [SerializeField] float pressDepth = 0.03f;
    [SerializeField, Range(0, 1)] float hapticAmplitude = 0.5f;
    [SerializeField] float hapticDuration = 0.08f;

    readonly List<(XRSimpleInteractable button, UnityAction<SelectEnterEventArgs> down, UnityAction<SelectExitEventArgs> up)> bindings =
        new List<(XRSimpleInteractable, UnityAction<SelectEnterEventArgs>, UnityAction<SelectExitEventArgs>)>();

    void OnEnable()
    {
        Bind(sendButton, sendCap, () => box.Cars[0].SendCarIn());
        Bind(releaseButton, releaseCap, () => car.ReleaseCar());
        Bind(fillButton, fillCap, Fill);
        Bind(callButton, callCap, () => strategy.CycleCall());
        Bind(emptyButton, emptyCap, () => cart.EmptyCart());
        Bind(damageButton, damageCap, () => strategy.ToggleDamageNextCar());
        if (tasks != null && flapButton != null) Bind(flapButton, flapCap, tasks.PracticeFlap);
        if (tasks != null && debrisButton != null) Bind(debrisButton, debrisCap, tasks.PracticeDebris);
    }

    void OnDisable()
    {
        foreach (var (button, down, up) in bindings)
        {
            button.selectEntered.RemoveListener(down);
            button.selectExited.RemoveListener(up);
        }
        bindings.Clear();
    }

    void Bind(XRSimpleInteractable button, Transform cap, System.Action action)
    {
        UnityAction<SelectEnterEventArgs> down = args => { Press(cap, true, args); action(); };
        UnityAction<SelectExitEventArgs> up = args => Press(cap, false, null);
        button.selectEntered.AddListener(down);
        button.selectExited.AddListener(up);
        bindings.Add((button, down, up));
    }

    void Update()
    {
        string status = "CAR: " + car.State.ToString().ToUpperInvariant() + "  LIGHT: " + releaseLight.State.ToString().ToUpperInvariant();
        if (releaseLight.Reason != null) status += $" ({releaseLight.Reason})";
        if (car.LatestMistake != null) status += "\n<color=#FF3B30>" + car.LatestMistake + "</color>";
        statusLabel.text = status;
        callLabel.text = "CALL: " + strategy.CalledCompound.Upper();
        damageLabel.text = "DAMAGE: " + (strategy.DamageNextCar ? "ON" : "OFF");

#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.nKey.wasPressedThisFrame) box.Cars[0].SendCarIn();
            if (kb.rKey.wasPressedThisFrame) car.ReleaseCar();
            if (kb.fKey.wasPressedThisFrame) Fill();
            if (kb.cKey.wasPressedThisFrame) strategy.CycleCall();
            if (kb.eKey.wasPressedThisFrame) cart.EmptyCart();
            if (kb.dKey.wasPressedThisFrame) strategy.ToggleDamageNextCar();
            if (tasks != null && kb.gKey.wasPressedThisFrame) tasks.PracticeFlap();
            if (tasks != null && kb.bKey.wasPressedThisFrame) tasks.PracticeDebris();
        }
#endif
    }

    void Fill()
    {
        rack.FillRack();
        wingStand.FillSpare();
    }

    // Dip the button cap while held and buzz the controller that pressed it.
    void Press(Transform cap, bool down, SelectEnterEventArgs args)
    {
        var p = cap.localPosition;
        p.y = down ? -pressDepth : 0f;
        cap.localPosition = p;

        if (args != null && args.interactorObject is Component c)
        {
            var haptics = c.GetComponentInParent<HapticImpulsePlayer>();   // the starter rig has one per controller
            if (haptics != null) haptics.SendHapticImpulse(hapticAmplitude, hapticDuration);
        }
    }
}
