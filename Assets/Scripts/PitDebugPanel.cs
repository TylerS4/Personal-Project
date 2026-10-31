using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Dev-only panel in the garage: SEND CAR / RELEASE / FILL RACK buttons plus a status label.
/// Buttons are XRSimpleInteractables (select = press, short haptic pulse, cap dips while held).
/// In the Editor, N = send car, R = release, F = fill rack.
/// </summary>
public class PitDebugPanel : MonoBehaviour
{
    [SerializeField] PitCarController car;
    [SerializeField] TireRackFiller rack;
    [SerializeField] XRSimpleInteractable sendButton;
    [SerializeField] XRSimpleInteractable releaseButton;
    [SerializeField] XRSimpleInteractable fillButton;
    [SerializeField] Transform sendCap;
    [SerializeField] Transform releaseCap;
    [SerializeField] Transform fillCap;
    [SerializeField] TextMeshPro statusLabel;
    [SerializeField] float pressDepth = 0.03f;
    [SerializeField, Range(0, 1)] float hapticAmplitude = 0.5f;
    [SerializeField] float hapticDuration = 0.08f;

    void OnEnable()
    {
        sendButton.selectEntered.AddListener(OnSendPressed);
        releaseButton.selectEntered.AddListener(OnReleasePressed);
        sendButton.selectExited.AddListener(OnSendReleased);
        releaseButton.selectExited.AddListener(OnReleaseReleased);
        fillButton.selectEntered.AddListener(OnFillPressed);
        fillButton.selectExited.AddListener(OnFillReleased);
    }

    void OnDisable()
    {
        sendButton.selectEntered.RemoveListener(OnSendPressed);
        releaseButton.selectEntered.RemoveListener(OnReleasePressed);
        sendButton.selectExited.RemoveListener(OnSendReleased);
        releaseButton.selectExited.RemoveListener(OnReleaseReleased);
        fillButton.selectEntered.RemoveListener(OnFillPressed);
        fillButton.selectExited.RemoveListener(OnFillReleased);
    }

    void Update()
    {
        statusLabel.text = car.WaitingReason != null ? "WAITING: " + car.WaitingReason : "CAR: " + car.State.ToString().ToUpperInvariant();

#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.nKey.wasPressedThisFrame) car.SendCarIn();
            if (kb.rKey.wasPressedThisFrame) car.ReleaseCar();
            if (kb.fKey.wasPressedThisFrame) rack.FillRack();
        }
#endif
    }

    void OnSendPressed(SelectEnterEventArgs args)    { Press(sendCap, true, args);    car.SendCarIn(); }
    void OnReleasePressed(SelectEnterEventArgs args) { Press(releaseCap, true, args); car.ReleaseCar(); }
    void OnSendReleased(SelectExitEventArgs args)    => Press(sendCap, false, null);
    void OnReleaseReleased(SelectExitEventArgs args) => Press(releaseCap, false, null);
    void OnFillPressed(SelectEnterEventArgs args)    { Press(fillCap, true, args);    rack.FillRack(); }
    void OnFillReleased(SelectExitEventArgs args)    => Press(fillCap, false, null);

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
