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
/// Tight -> Loose or Loose -> Tight. One nut action per trigger pull. While it works, the nut spins and travels.
/// Status light (StatusLight ring): dim amber = lined up, amber = running, then 3 green flashes (tightened) or
/// 3 orange flashes (loosened), then off.
/// </summary>
public class WheelGun : MonoBehaviour
{
    [SerializeField] XRGrabInteractable grab;
    [SerializeField] Transform nozzle;                 // Nozzle_Tip
    [SerializeField] PitBox box;                       // follows the car that has the box
    PitCarController car => box.Active;
    [SerializeField] Transform nutCue;                 // ring shown on the lined-up nut
    [SerializeField] float engageDistance = 0.06f;     // set from GameSettings.GunAssist (Off 4.5 / Normal 6 / Easy 12 cm)
    [SerializeField] float engageAngle = 25f;          // (Off 19 / Normal 25 / Easy 45 deg)
    [SerializeField] float runTime = 0.4f;
    [SerializeField, Range(0, 1)] float buzzAmplitude = 0.3f;
    [SerializeField, Range(0, 1)] float doneAmplitude = 1f;
    [SerializeField] float doneDuration = 0.15f;

    [Header("Status light")]
    [SerializeField] Renderer statusLight;             // StatusLight ring on the gun
    [SerializeField] Material lampOff, lampAmber, lampGreen, lampOrange;
    [SerializeField] float flashTime = 0.6f;           // 3 flashes in this time
    [SerializeField] float dimLevel = 0.2f;            // lined-up amber brightness

    public UnityEvent OnGunStart;                      // trigger pulled (sound: motor spin-up later)
    public UnityEvent OnGunStop;
    public UnityEvent OnNutDone;                       // nut flipped (sound: the 'brrt-clack' later)

    const int Flashes = 3;

    IXRSelectInteractor hand;
    bool running, doneThisPull;
    float runTimer;
    WheelCorner lastTarget;
    Material flashMaterial;
    float flashStart = -10f;
    Material shownMaterial;
    bool shownDim;
    MaterialPropertyBlock dimBlock;

    void Awake()
    {
        dimBlock = new MaterialPropertyBlock();
        dimBlock.SetColor("_BaseColor", lampAmber.GetColor("_BaseColor") * dimLevel);
        dimBlock.SetColor("_EmissionColor", lampAmber.GetColor("_EmissionColor") * dimLevel);
    }

    void OnEnable()
    {
        grab.selectEntered.AddListener(OnGrabbed);
        grab.selectExited.AddListener(OnReleased);
        grab.activated.AddListener(OnTriggerDown);
        grab.deactivated.AddListener(OnTriggerUp);
        GameSettings.Changed += OnSettingsChanged;
        OnSettingsChanged("All");
    }

    void OnSettingsChanged(string key)
    {
        engageDistance = GameSettings.GunEngageDistance;
        engageAngle = GameSettings.GunEngageAngle;
    }

    public float EngageDistance => engageDistance;

    /// <summary>Running on a nut right now (sparks); the nozzle tip.</summary>
    public bool Engaged => running && lastTarget != null && !doneThisPull;
    public Transform Nozzle => nozzle;
    /// <summary>The corner the gun is running on right now (null when idle).</summary>
    public WheelCorner RunningOn => running ? lastTarget : null;
    public float EngageAngle => engageAngle;

    void OnDisable()
    {
        grab.selectEntered.RemoveListener(OnGrabbed);
        grab.selectExited.RemoveListener(OnReleased);
        grab.activated.RemoveListener(OnTriggerDown);
        grab.deactivated.RemoveListener(OnTriggerUp);
        GameSettings.Changed -= OnSettingsChanged;
    }

    void Update()
    {
        var target = hand != null ? FindTarget() : null;

        // Lined-up cue on the nut.
        nutCue.gameObject.SetActive(target != null);
        if (target != null) nutCue.SetPositionAndRotation(target.Wheel.nutPoint.position, target.Wheel.nutPoint.rotation);

        if (running) RunOn(target);
        UpdateLight(target);
    }

    void RunOn(WheelCorner target)
    {
        Buzz(buzzAmplitude, Time.deltaTime * 2f);      // continuous buzz while the gun runs

        if (target != lastTarget)
        {
            if (lastTarget != null) lastTarget.RefreshNut();   // moved off a nut mid-way: it goes back
            runTimer = 0f;
            lastTarget = target;
        }
        if (target == null || doneThisPull) return;

        runTimer += Time.deltaTime;
        if (target.CanGunToggle) target.ShowGunProgress(Mathf.Clamp01(runTimer / runTime));
        if (runTimer >= runTime)
        {
            doneThisPull = true;
            if (target.GunToggle())                    // sets the nut's final pose
            {
                Buzz(doneAmplitude, doneDuration);
                flashMaterial = target.State == WheelCorner.CornerState.Tight ? lampGreen : lampOrange;
                flashStart = Time.time;
                OnNutDone?.Invoke();
            }
        }
    }

    // Flashing beats running beats lined-up (dim) beats off. Only touches the renderer when the look changes.
    void UpdateLight(WheelCorner target)
    {
        float t = Time.time - flashStart;
        Material mat;
        bool dim = false;
        if (t < flashTime) mat = (int)(t / (flashTime / (Flashes * 2))) % 2 == 0 ? flashMaterial : lampOff;
        else if (running) mat = lampAmber;
        else if (target != null) { mat = lampAmber; dim = true; }
        else mat = lampOff;

        if (mat == shownMaterial && dim == shownDim) return;
        shownMaterial = mat;
        shownDim = dim;
        statusLight.sharedMaterial = mat;
        if (dim) statusLight.SetPropertyBlock(dimBlock);
        else statusLight.SetPropertyBlock(null);
    }

    /// <summary>What the status light shows now ("Off", "Amber", "DimAmber", "Green", "Orange"); for tests.</summary>
    public string LightState => shownMaterial == lampOff ? "Off" : shownMaterial == lampGreen ? "Green"
                              : shownMaterial == lampOrange ? "Orange" : shownDim ? "DimAmber" : "Amber";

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

    // Two hands can hold the gun (pistol grip + top handle). `hand` is the one that buzzes: the first hand, or the
    // other one when the first lets go.
    void OnGrabbed(SelectEnterEventArgs args)
    {
        if (hand == null && !(args.interactorObject is XRSocketInteractor)) hand = args.interactorObject;
    }

    void OnReleased(SelectExitEventArgs args)
    {
        if (!ReferenceEquals(args.interactorObject, hand)) return;
        hand = null;
        foreach (var other in grab.interactorsSelecting)
            if (!ReferenceEquals(other, args.interactorObject) && !(other is XRSocketInteractor)) { hand = other; return; }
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
        if (lastTarget != null && !doneThisPull) lastTarget.RefreshNut();   // let go early: the nut goes back
        OnGunStop?.Invoke();
    }

    void Buzz(float amplitude, float duration)
    {
        if (hand is Component c && c.GetComponentInParent<HapticImpulsePlayer>() is HapticImpulsePlayer haptics)
            haptics.SendHapticImpulse(amplitude, duration);
    }
}
