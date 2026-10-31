using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Pit wheel gun. While held, the trigger (activate) runs it. It engages a corner when Nozzle_Tip is within
/// engageDistance of that wheel's NutPoint and the barrel lines up with the axle (within engageAngle); a ring
/// shows on the nut when lined up. Holding the trigger for runTime on an engaged nut flips it automatically:
/// Tight -> Loose or Loose -> Tight. One nut action per trigger pull.
/// </summary>
public class WheelGun : MonoBehaviour
{
    [SerializeField] XRGrabInteractable grab;
    [SerializeField] Transform nozzle;                 // Nozzle_Tip
    [SerializeField] PitCarController car;
    [SerializeField] Transform nutCue;                 // ring shown on the lined-up nut
    [SerializeField] float engageDistance = 0.06f;
    [SerializeField] float engageAngle = 25f;
    [SerializeField] float runTime = 0.4f;
    [SerializeField, Range(0, 1)] float buzzAmplitude = 0.3f;
    [SerializeField, Range(0, 1)] float doneAmplitude = 1f;
    [SerializeField] float doneDuration = 0.15f;

    public UnityEvent OnGunStart;                      // trigger pulled (sound: motor spin-up later)
    public UnityEvent OnGunStop;
    public UnityEvent OnNutDone;                       // nut flipped (sound: the 'brrt-clack' later)

    IXRSelectInteractor hand;
    bool running, doneThisPull;
    float runTimer;
    WheelCorner lastTarget;

    void OnEnable()
    {
        grab.selectEntered.AddListener(OnGrabbed);
        grab.selectExited.AddListener(OnReleased);
        grab.activated.AddListener(OnTriggerDown);
        grab.deactivated.AddListener(OnTriggerUp);
    }

    void OnDisable()
    {
        grab.selectEntered.RemoveListener(OnGrabbed);
        grab.selectExited.RemoveListener(OnReleased);
        grab.activated.RemoveListener(OnTriggerDown);
        grab.deactivated.RemoveListener(OnTriggerUp);
    }

    void Update()
    {
        var target = hand != null ? FindTarget() : null;

        // Lined-up cue on the nut.
        nutCue.gameObject.SetActive(target != null);
        if (target != null) nutCue.SetPositionAndRotation(target.Wheel.nutPoint.position, target.Wheel.nutPoint.rotation);

        if (!running) return;
        Buzz(buzzAmplitude, Time.deltaTime * 2f);      // continuous buzz while the gun runs

        if (target != lastTarget) { runTimer = 0f; lastTarget = target; }
        if (target == null || doneThisPull) return;

        runTimer += Time.deltaTime;
        if (runTimer >= runTime)
        {
            doneThisPull = true;
            if (target.GunToggle())
            {
                Buzz(doneAmplitude, doneDuration);
                OnNutDone?.Invoke();
            }
        }
    }

    // Closest corner whose nut is at the nozzle with the barrel along the axle (pointing into the nut).
    WheelCorner FindTarget()
    {
        WheelCorner best = null;
        float bestDist = engageDistance;
        foreach (var corner in car.Corners)
        {
            if (corner.Wheel == null) continue;
            var nut = corner.Wheel.nutPoint;
            float d = Vector3.Distance(nozzle.position, nut.position);
            if (d > bestDist) continue;
            if (Vector3.Angle(transform.forward, -nut.forward) > engageAngle) continue;
            best = corner;
            bestDist = d;
        }
        return best;
    }

    void OnGrabbed(SelectEnterEventArgs args)
    {
        if (!(args.interactorObject is XRSocketInteractor)) hand = args.interactorObject;
    }

    void OnReleased(SelectExitEventArgs args)
    {
        if (!ReferenceEquals(args.interactorObject, hand)) return;
        hand = null;
        if (running) OnTriggerUp(null);
    }

    void OnTriggerDown(ActivateEventArgs args)
    {
        running = true;
        doneThisPull = false;
        runTimer = 0f;
        lastTarget = null;
        OnGunStart?.Invoke();
    }

    void OnTriggerUp(DeactivateEventArgs args)
    {
        running = false;
        OnGunStop?.Invoke();
    }

    void Buzz(float amplitude, float duration)
    {
        if (hand is Component c && c.GetComponentInParent<HapticImpulsePlayer>() is HapticImpulsePlayer haptics)
            haptics.SendHapticImpulse(amplitude, duration);
    }
}
