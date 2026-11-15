using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Pit-stop sounds, driven only by existing events (no gameplay changes):
/// wheel gun (whine loop while running, "brrap" when a nut is done; tightening pitched higher), jacks (lift / drop clunks,
/// tick when one seats in its socket, rattle while carried by speed), release light beep on green, release button click +
/// buzzer on an UNSAFE press, car limiter engine (on while arriving/leaving, launch pitch-up over ~1.5 s), stop chime.
/// Ambience sources just loop (set up by the builder). Wheel thuds/bumps are on each wheel (WheelAudio).
/// </summary>
public class PitAudio : MonoBehaviour
{
    [Header("Game objects")]
    [SerializeField] PitBox box;
    PitCarController car => box.Active;
    [SerializeField] WheelGun gun;
    [SerializeField] Transform gunNozzle;                  // WheelGun/Nozzle_Tip: which nut the gun is on
    [SerializeField] JackLever[] jacks;                    // front, rear
    [SerializeField] XRSocketInteractor[] jackSockets;     // same order as jacks
    [SerializeField] ReleaseLight releaseLight;
    [SerializeField] XRSimpleInteractable releaseButton;
    [SerializeField] PitStopTimer timer;

    [Header("Sources")]
    [SerializeField] AudioSource gunLoop, gunShot;
    [SerializeField] AudioSource[] jackShot, jackRattle;   // same order as jacks
    [SerializeField] AudioSource lightSource, buttonSource, chimeSource;
    [SerializeField] AudioSource[] engines;                // one on each of our cars, same order as box.Cars

    [Header("Clips")]
    [SerializeField] AudioClip gunWhine, gunBrrap;
    [SerializeField] AudioClip jackLifted, jackLowered, jackSeat, jackRattleLoop;
    [SerializeField] AudioClip greenBeep, buttonClick, unsafeBuzzer, stopChime, engineLoop;

    [Header("Tuning")]
    [SerializeField] float tightenPitch = 1.08f, loosenPitch = 0.94f;
    [SerializeField] float rattleFullSpeed = 1.2f;         // m/s for full rattle volume
    [SerializeField] float engineVolume = 0.8f, launchVolume = 1f;
    [SerializeField] float launchPitch = 1.9f, launchTime = 1.5f;

    /// <summary>Log every trigger (name, time, position); used by tests.</summary>
    public static bool LogTriggers;

    bool wasUnsafe;
    float[] leaveTimes;

    public static void Play(AudioSource source, AudioClip clip, float volume = 1f, float pitch = 1f)
    {
        if (source == null || clip == null) return;
        source.pitch = pitch;
        source.PlayOneShot(clip, volume);
        if (LogTriggers) Debug.Log($"[PitAudio] {clip.name} t={Time.time:0.00} at {source.transform.position:F2} vol {volume:0.00} pitch {pitch:0.00}");
    }

    static void Loop(AudioSource source, AudioClip clip, bool on, float pitch = 1f)
    {
        if (on == source.isPlaying) return;
        if (on) { source.clip = clip; source.loop = true; source.pitch = pitch; source.Play(); }
        else source.Stop();
        if (LogTriggers) Debug.Log($"[PitAudio] {clip.name} loop {(on ? "START" : "STOP")} t={Time.time:0.00} at {source.transform.position:F2}");
    }

    void OnEnable()
    {
        gun.OnGunStart.AddListener(GunStart);
        gun.OnGunStop.AddListener(GunStop);
        gun.OnNutDone.AddListener(NutDone);
        for (int i = 0; i < jacks.Length; i++)
        {
            int k = i;
            jacks[i].OnLifted.AddListener(() => Play(jackShot[k], jackLifted));
            jacks[i].OnLowered.AddListener(() => Play(jackShot[k], jackLowered, 0.7f));
            jackSockets[i].selectEntered.AddListener(_ => Play(jackShot[k], jackSeat, 0.8f));
        }
        releaseLight.OnGreen.AddListener(Beep);
        releaseButton.selectEntered.AddListener(Click);
        leaveTimes = new float[box.Cars.Count];
        foreach (var c in box.Cars) c.OnMistakesChanged.AddListener(CheckUnsafe);
        box.Departed += Launch;
        timer.OnStopFinished.AddListener(Chime);
    }

    // Listeners added with lambdas above can't be removed one by one; this object lives as long as the scene.
    void OnDisable()
    {
        gun.OnGunStart.RemoveListener(GunStart);
        gun.OnGunStop.RemoveListener(GunStop);
        gun.OnNutDone.RemoveListener(NutDone);
        releaseLight.OnGreen.RemoveListener(Beep);
        releaseButton.selectEntered.RemoveListener(Click);
        foreach (var c in box.Cars) c.OnMistakesChanged.RemoveListener(CheckUnsafe);
        box.Departed -= Launch;
        timer.OnStopFinished.RemoveListener(Chime);
    }

    // ---------------------------------------------------------------- wheel gun

    // The corner whose nut is at the nozzle (same idea as the gun's own target check, looser).
    WheelCorner CornerAtNozzle()
    {
        WheelCorner best = null;
        float bestDist = 0.12f;
        foreach (var c in car.Corners)
        {
            if (c.Wheel == null) continue;
            float d = Vector3.Distance(gunNozzle.position, c.Wheel.nutPoint.position);
            if (d < bestDist) { best = c; bestDist = d; }
        }
        return best;
    }

    void GunStart()
    {
        var c = CornerAtNozzle();
        bool tightening = c != null && c.State == WheelCorner.CornerState.Loose;
        Loop(gunLoop, gunWhine, true, tightening ? tightenPitch : loosenPitch);
    }

    void GunStop() => Loop(gunLoop, gunWhine, false);

    void NutDone()
    {
        var c = CornerAtNozzle();
        bool tightened = c != null && c.State == WheelCorner.CornerState.Tight;
        Play(gunShot, gunBrrap, 1f, tightened ? tightenPitch : loosenPitch);
    }

    // ---------------------------------------------------------------- release light / button / timer

    void Beep() => Play(lightSource, greenBeep, 0.8f);

    void Click(SelectEnterEventArgs args) => Play(buttonSource, buttonClick);

    void CheckUnsafe()
    {
        if (car.HasUnsafeRelease && !wasUnsafe) Play(buttonSource, unsafeBuzzer);
        wasUnsafe = car.HasUnsafeRelease;
    }

    void Chime() => Play(chimeSource, stopChime, 0.6f);

    // ---------------------------------------------------------------- per-frame volume/pitch (no retriggering)

    void Launch(PitCarController left)
    {
        for (int i = 0; i < box.Cars.Count; i++) if (box.Cars[i] == left) leaveTimes[i] = Time.time;
    }

    void Update()
    {
        for (int i = 0; i < engines.Length; i++) UpdateEngine(box.Cars[i], engines[i], leaveTimes[i]);
        for (int i = 0; i < jacks.Length; i++) UpdateRattle(i);
    }

    // Limiter buzz while arriving (small wobble); off while stopped/away; leaving = louder, pitch rising over launchTime.
    void UpdateEngine(PitCarController car, AudioSource engine, float leaveTime)
    {
        var state = car.State;
        bool on = state == PitCarController.CarState.Arriving || state == PitCarController.CarState.Leaving;
        Loop(engine, engineLoop, on);
        if (on)
        {
            float wobble = (Mathf.PerlinNoise(Time.time * 1.7f, 0.3f) - 0.5f) * 0.06f;
            if (state == PitCarController.CarState.Leaving)
            {
                float u = Mathf.Clamp01((Time.time - leaveTime) / launchTime);
                engine.pitch = Mathf.Lerp(1f, launchPitch, 1f - (1f - u) * (1f - u)) + wobble;
                engine.volume = launchVolume;
            }
            else
            {
                engine.pitch = 1f + wobble;
                engine.volume = engineVolume;
            }
        }
    }

    // Rattle while a hand rolls the jack across the floor: volume follows its horizontal speed.
    void UpdateRattle(int i)
    {
        var grab = jacks[i].GetComponent<XRGrabInteractable>();
        bool carried = grab.isSelected && !jacks[i].InSocket && !(grab.interactorsSelecting[0] is XRSocketInteractor);
        var rb = grab.GetComponent<Rigidbody>();
        Vector3 v = rb.isKinematic ? Vector3.zero : rb.linearVelocity;
        v.y = 0;
        float target = carried ? Mathf.Clamp01(v.magnitude / rattleFullSpeed) : 0f;
        var src = jackRattle[i];
        src.volume = Mathf.MoveTowards(src.volume, target, Time.deltaTime * 4f);
        if (src.volume > 0.02f) Loop(src, jackRattleLoop, true);
        else if (src.volume <= 0.001f) Loop(src, jackRattleLoop, false);
    }
}
