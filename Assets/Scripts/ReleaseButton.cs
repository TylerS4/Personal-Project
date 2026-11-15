using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

/// <summary>
/// The mushroom RELEASE button on the release light post (XRSimpleInteractable: select = press, cap dips, haptic pulse).
/// Car stopped + light green: releases the car. Car stopped + light red: UNSAFE release penalty (once per stop,
/// the car stays). Car not stopped: nothing.
/// </summary>
[RequireComponent(typeof(XRSimpleInteractable))]
public class ReleaseButton : MonoBehaviour
{
    [SerializeField] PitBox box;                       // follows the car that has the box
    PitCarController car => box.Active;
    [SerializeField] Transform cap;                    // dips along the button's local Y (its press axis)
    [SerializeField] float pressDepth = 0.025f;
    [SerializeField, Range(0, 1)] float hapticAmplitude = 0.7f;
    [SerializeField] float hapticDuration = 0.1f;

    XRSimpleInteractable button;
    Vector3 capRest;

    void Awake()
    {
        button = GetComponent<XRSimpleInteractable>();
        capRest = cap.localPosition;
    }

    void OnEnable()
    {
        button.selectEntered.AddListener(OnPress);
        button.selectExited.AddListener(OnRelease);
    }

    void OnDisable()
    {
        button.selectEntered.RemoveListener(OnPress);
        button.selectExited.RemoveListener(OnRelease);
    }

    void OnPress(SelectEnterEventArgs args)
    {
        cap.localPosition = capRest + Vector3.down * pressDepth;
        if (args.interactorObject is Component c)
        {
            var haptics = c.GetComponentInParent<HapticImpulsePlayer>();
            if (haptics != null) haptics.SendHapticImpulse(hapticAmplitude, hapticDuration);
        }
        Press();
    }

    void OnRelease(SelectExitEventArgs args) => cap.localPosition = capRest;

    /// <summary>What a press does (also usable from tests / the context menu).</summary>
    [ContextMenu("Press")]
    public void Press()
    {
        if (car.State != PitCarController.CarState.Stopped) return;
        if (car.IsSafeToRelease(out var reason)) car.ReleaseCar();
        else car.ReportUnsafeRelease(reason);
    }
}
