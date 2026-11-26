using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Particle and small visual effects that make each action feel physical (roadmap prompt 5). One world-space particle
/// system per kind, fed with Emit() at the right spot, so nothing keeps emitting on its own and a pooled / hidden car
/// leaves nothing running. Amounts from EffectsSettings, scaled by Options > DISPLAY > Effects (Off / Low / High).
/// - Wheel gun: sparks at the nozzle while it runs on a nut, a burst when the nut is done, an air puff at its back.
/// - Our cars: tyre smoke from the rear wheels for ~1 s after a release (thick on slicks, almost none on rain tyres or a
///   wet lane) + two fading rubber marks on the box floor; a brake dust puff at the front wheels on arrival and the brake
///   discs glowing for a few seconds.
/// - Rain: spray behind every moving car (ours and the traffic) on a wet lane / track, drips from our garage door edge,
///   small splashes on the lane around the player.
/// - A loose wheel dropped hard: a dust puff. A damaged front wing pulled off: carbon shards.
/// - The race pit board pops when a call arrives, the TV timer when a stop finishes (ScalePunch).
/// </summary>
public class PitEffects : MonoBehaviour
{
    [SerializeField] EffectsSettings settings;
    [SerializeField] WeatherVisuals weather;
    [SerializeField] WheelGun gun;
    [SerializeField] PitCarController[] cars;
    [SerializeField] Transform traffic;                // pooled LOD cars (PitLaneTraffic), sprayed when moving
    [SerializeField] Transform head;                   // player camera (splashes around it)

    [Header("Particle systems (world space, emission off)")]
    [SerializeField] ParticleSystem sparks, exhaust, smoke, dust, spray, drips, splashes, shards;

    [Header("Brake glow + rubber marks")]
    [SerializeField] Renderer[] brakeDiscs;            // 4 per car, in car order (FL, FR, RL, RR)
    [SerializeField] Color glowColour = new Color(1f, 0.22f, 0.03f);
    [SerializeField] Renderer[] rubberMarks;           // pooled floor quads

    [Header("Pops")]
    [SerializeField] Engineer engineer;
    [SerializeField] ScalePunch pitBoardPunch;
    [SerializeField] PitStopTimer timer;
    [SerializeField] ScalePunch timerPunch;

    [Header("Garage door edge (drips)")]
    [SerializeField] Vector3 doorEdgeFrom = new Vector3(-5.6f, 4.45f, -3.7f);
    [SerializeField] Vector3 doorEdgeTo = new Vector3(5.6f, 4.45f, -3.7f);

    float scale = 1f;
    float sparkAcc, exhaustAcc, dripAcc, splashAcc;
    readonly float[] launchUntil = new float[2];
    readonly float[] glowUntil = new float[2];
    readonly float[] markBorn = new float[16];
    Vector3[] lastPos;
    Transform[] sprayCars;
    int nextMark;
    bool gunDown;
    MaterialPropertyBlock block;
    UnityAction[] arrived, departed;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        int nTraffic = traffic != null ? traffic.childCount : 0;
        sprayCars = new Transform[cars.Length + nTraffic];
        for (int i = 0; i < cars.Length; i++) sprayCars[i] = cars[i].transform;
        for (int i = 0; i < nTraffic; i++) sprayCars[cars.Length + i] = traffic.GetChild(i);
        lastPos = new Vector3[sprayCars.Length];
        for (int i = 0; i < markBorn.Length; i++) markBorn[i] = -999f;
        foreach (var m in rubberMarks) m.enabled = false;
        foreach (var d in brakeDiscs) d.enabled = false;
    }

    void OnEnable()
    {
        GameSettings.Changed += OnSettings;
        OnSettings("All");
        gun.OnNutDone.AddListener(NutDone);
        gun.OnGunStart.AddListener(GunDown);
        gun.OnGunStop.AddListener(GunUp);
        arrived = new UnityAction[cars.Length];
        departed = new UnityAction[cars.Length];
        for (int i = 0; i < cars.Length; i++)
        {
            int k = i;
            arrived[i] = () => Arrived(k);
            departed[i] = () => Departed(k);
            cars[i].OnArrived.AddListener(arrived[i]);
            cars[i].OnDeparted.AddListener(departed[i]);
        }
        WheelAudio.HardHit += HardHit;
        FrontWingMount.DamagedWingPulled += WingPulled;
        if (engineer != null) engineer.Called += OnCall;
        if (timer != null) timer.OnStopFinished.AddListener(OnStopFinished);
    }

    void OnDisable()
    {
        GameSettings.Changed -= OnSettings;
        gun.OnNutDone.RemoveListener(NutDone);
        gun.OnGunStart.RemoveListener(GunDown);
        gun.OnGunStop.RemoveListener(GunUp);
        for (int i = 0; i < cars.Length; i++)
        {
            cars[i].OnArrived.RemoveListener(arrived[i]);
            cars[i].OnDeparted.RemoveListener(departed[i]);
        }
        WheelAudio.HardHit -= HardHit;
        FrontWingMount.DamagedWingPulled -= WingPulled;
        if (engineer != null) engineer.Called -= OnCall;
        if (timer != null) timer.OnStopFinished.RemoveListener(OnStopFinished);
    }

    void OnSettings(string key)
    {
        var level = GameSettings.Effects;
        scale = level == GameSettings.Level.Off ? 0f : level == GameSettings.Level.Low ? settings.lowScale : 1f;
    }

    /// <summary>Current multiplier (0 off, lowScale, 1); for tests.</summary>
    public float Scale => scale;

    // ---------------------------------------------------------------- events

    void GunDown() => gunDown = true;
    void GunUp() => gunDown = false;

    void NutDone() => Emit(sparks, gun.Nozzle.position, -gun.transform.forward * 2f, Count(settings.nutDoneBurst), 3.5f);

    void Arrived(int k)
    {
        foreach (var hub in Hubs(k, front: true)) Emit(dust, hub.position + Vector3.down * 0.25f, Vector3.up * 0.4f, Count(settings.arrivalDust), 0.8f);
        glowUntil[k] = Time.time + settings.brakeGlowTime;
    }

    void Departed(int k)
    {
        launchUntil[k] = Time.time + settings.launchTime;
        if (scale <= 0f) return;
        foreach (var hub in Hubs(k, front: false))
        {
            var mark = rubberMarks[nextMark % rubberMarks.Length];
            markBorn[nextMark % rubberMarks.Length] = Time.time;
            nextMark++;
            var p = hub.position;
            mark.transform.position = new Vector3(p.x + 0.7f, 0.006f, p.z);
            mark.enabled = true;
        }
    }

    void HardHit(Vector3 point, float speed) =>
        Emit(dust, point + Vector3.up * 0.05f, Vector3.up * 0.3f, Count(settings.hardHitDust * Mathf.Clamp01(speed / 4f) + 2), 0.6f);

    void WingPulled(Vector3 pos) => Emit(shards, pos, Vector3.up * 1.2f, Count(settings.wingShards), 1.8f);

    void OnCall(EngineerCall call) { if (pitBoardPunch != null) pitBoardPunch.Punch(); }
    void OnStopFinished() { if (timerPunch != null) timerPunch.Punch(); }

    // ---------------------------------------------------------------- per frame

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Gun: sparks only on a nut, a puff at the back whenever the trigger is held.
        if (gun.Engaged) Stream(ref sparkAcc, settings.sparksPerSecond, dt, sparks, gun.Nozzle.position, -gun.transform.forward * 1.5f, 3f);
        if (gunDown)
            Stream(ref exhaustAcc, settings.exhaustPerSecond, dt, exhaust,
                   gun.transform.TransformPoint(new Vector3(0, 0.11f, -0.19f)), -gun.transform.forward * 0.6f, 0.3f);

        float wet = weather != null ? weather.WetLevel : 0f;
        float rain = weather != null ? weather.RainLevel : 0f;

        // Launch smoke from both rear wheels while the release lasts.
        for (int k = 0; k < cars.Length; k++)
        {
            if (Time.time >= launchUntil[k]) continue;
            bool grooved = RearGrooved(k);
            float amount = settings.launchSmokePerSecond * (grooved || wet > 0.4f ? settings.wetLaunchFactor : 1f);
            foreach (var hub in Hubs(k, front: false))
                Emit(smoke, hub.position + Vector3.down * 0.2f, -cars[k].transform.forward * 1.5f + Vector3.up * 0.6f,
                     Count(amount * dt + Random.value), 0.9f);
        }

        // Spray behind every moving car on a wet surface (scales with speed and wetness).
        for (int i = 0; i < sprayCars.Length; i++)
        {
            var t = sprayCars[i];
            var p = t.position;
            float moved = (p - lastPos[i]).magnitude;
            lastPos[i] = p;
            if (wet < 0.15f || !t.gameObject.activeInHierarchy || moved < 0.02f || moved > 20f) continue;
            float speed = moved / dt;
            int n = Count(settings.sprayPerMetre * moved * wet + Random.value);
            Emit(spray, p - t.forward * 2.6f + Vector3.up * 0.25f, -t.forward * speed * 0.25f + Vector3.up * 1.5f, n, 1.2f);
        }

        // Garage door drips and lane splashes around the player.
        if (rain > 0.05f || wet > 0.3f)
        {
            float dripRate = settings.dripsPerSecond * Mathf.Max(rain, wet * 0.5f);
            dripAcc += dripRate * scale * dt;
            while (dripAcc >= 1f) { dripAcc -= 1f; Emit(drips, Vector3.Lerp(doorEdgeFrom, doorEdgeTo, Random.value), Vector3.down * 0.5f, 1, 0.05f); }
        }
        if (rain > 0.05f && head != null)
        {
            splashAcc += settings.splashesPerSecond * rain * scale * dt;
            while (splashAcc >= 1f)
            {
                splashAcc -= 1f;
                var r = Random.insideUnitCircle * 6f;
                var p = new Vector3(head.position.x + r.x, 0.01f, head.position.z + r.y);
                if (p.z > -3.6f) Emit(splashes, p, Vector3.up * 1.2f, 1, 0.6f);   // lane only, not under the garage roof
            }
        }

        UpdateGlow();
        UpdateMarks();
    }

    // Brake discs: bright orange right after the stop, fading to nothing over brakeGlowTime.
    void UpdateGlow()
    {
        for (int i = 0; i < brakeDiscs.Length; i++)
        {
            int k = i / 4;
            float left = k < glowUntil.Length ? glowUntil[k] - Time.time : 0f;
            bool on = left > 0f && scale > 0f && cars[k].State != PitCarController.CarState.Away;
            var r = brakeDiscs[i];
            if (r.enabled != on) r.enabled = on;
            if (!on) continue;
            float a = Mathf.Clamp01(left / settings.brakeGlowTime);
            block.SetColor("_BaseColor", glowColour * (0.3f + 1.3f * a * a));   // HDR up to 1.6: glows, stays orange
            r.SetPropertyBlock(block);
        }
    }

    void UpdateMarks()
    {
        for (int i = 0; i < rubberMarks.Length; i++)
        {
            var m = rubberMarks[i];
            if (!m.enabled) continue;
            float a = 1f - (Time.time - markBorn[i]) / settings.rubberMarkFade;
            if (a <= 0f) { m.enabled = false; continue; }
            block.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.05f, 0.55f * a));
            m.SetPropertyBlock(block);
        }
    }

    // ---------------------------------------------------------------- helpers

    int Count(float amount) => Mathf.FloorToInt(amount * scale);

    void Stream(ref float acc, float perSecond, float dt, ParticleSystem ps, Vector3 pos, Vector3 vel, float spread)
    {
        acc += perSecond * scale * dt;
        int n = Mathf.FloorToInt(acc);
        if (n <= 0) return;
        acc -= n;
        Emit(ps, pos, vel, n, spread);
    }

    // n particles at pos with velocity vel plus a random spread (m/s).
    static void Emit(ParticleSystem ps, Vector3 pos, Vector3 vel, int n, float spread)
    {
        if (ps == null || n <= 0) return;
        var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < n; i++)
        {
            p.position = pos + Random.insideUnitSphere * 0.03f;
            p.velocity = vel + Random.insideUnitSphere * spread;
            ps.Emit(p, 1);
        }
    }

    readonly Transform[] hubBuffer = new Transform[2];

    // The car's two front (FL, FR) or rear (RL, RR) hubs.
    Transform[] Hubs(int k, bool front)
    {
        var corners = cars[k].Corners;
        hubBuffer[0] = corners[front ? 0 : 2].transform;
        hubBuffer[1] = corners[front ? 1 : 3].transform;
        return hubBuffer;
    }

    bool RearGrooved(int k)
    {
        var w = cars[k].Corners[2].Wheel;
        return w != null && w.compound.IsGrooved();
    }
}
