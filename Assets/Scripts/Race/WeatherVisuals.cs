using UnityEngine;

/// <summary>
/// What the race weather looks and sounds like (the logic is Weather, in the sim). Reads rain + wetness from
/// director.Sim.weather every frame (0 when no race runs), smooths them over a few seconds and drives:
/// - rain particles in a box above the player that follows the head in X/Z but never reaches into the garage;
/// - the mood: fog distance (the scene keeps Linear fog on, pushed far away when dry), a runtime copy of the skybox
///   (darker, greyer, no sun disc) and, through WorldSettings.SetWeatherLight, the sun / ambient / outdoor probes,
///   so the Brightness option keeps working (base x brightness x weather, nothing accumulates);
/// - wet sheen: runtime copies of the lane and track asphalt get smoother and darker (the assets never change;
///   the garage floor is another material and stays dry);
/// - a rain loop that follows the rain, quieter and low-passed while the head is inside the garage.
/// No lights, no post-processing, no allocations per frame. Everything is put back when disabled.
/// Wired by WeatherBuilder.
/// </summary>
public class WeatherVisuals : MonoBehaviour
{
    // Fog distances while dry: far beyond the camera's far plane, so the fog is on (its shader variants stay in the
    // Quest build) but invisible. Also set in the scene by WeatherBuilder.
    public const float DryFogStart = 4000f, DryFogEnd = 5000f;

    [SerializeField] RaceDirector director;
    [SerializeField] Transform head;                   // the player's camera
    [SerializeField] Light sun;                        // only used if the scene has no WorldSettings
    [SerializeField] ParticleSystem rain;              // child "Rain" (world space, box emitter pointing down)
    [SerializeField] AudioSource rainAudio;            // child "RainAudio" (2D loop, Ambience group)
    [SerializeField] AudioLowPassFilter rainLowPass;
    [SerializeField] Transform[] wetRoots;             // ENVIRONMENT/PitLane, ENVIRONMENT/Track
    [SerializeField] Material[] wetMaterials;          // M_Asphalt, M_TrackAsphalt (assets; swapped for copies)

    [Header("Smoothing (seconds for a full 0..1 change)")]
    [SerializeField] float rainFadeTime = 4f;
    [SerializeField] float wetFadeTime = 6f;

    [Header("Rain particles")]
    [SerializeField] float heavyRate = 260f;           // particles/s at rain 1 (x 0.75 s lifetime = 195 alive, max 200)
    [SerializeField] float emitterHeight = 6.5f;       // m above the floor (y 0)
    [SerializeField] float emitterHalfDepth = 5f;      // half the emitter box's size along Z (WeatherBuilder: 10 m)
    [SerializeField] float dryEdgeZ = -3.8f;           // no rain falls at z below this (garage roof ends at z -4)

    [Header("Mood (at full gloom)")]
    [SerializeField] float wetnessGloom = 0.5f;        // gloom = max(rain, wetness x this): a wet track under a clearing sky
    [SerializeField] float sunAtFullGloom = 0.45f;     // x sun intensity
    [SerializeField] float ambientAtFullGloom = 0.6f;  // x ambient + outdoor light probes
    [SerializeField] Color fogColour = new Color(0.42f, 0.46f, 0.52f);
    [SerializeField] float fogStart = 12f;             // m: the box stays clear
    [SerializeField] float fogRange = 140f;            // m from fogStart to full fog (grandstand at 30 m: ~13%)
    [SerializeField] float skyExposureAtFullGloom = 0.45f;   // x the skybox's _Exposure
    [SerializeField] Color skyTintAtFullGloom = new Color(0.36f, 0.38f, 0.42f);

    [Header("Wet asphalt (at wetness 1)")]
    [SerializeField] float wetSmoothness = 0.88f;
    [SerializeField] float wetDarken = 0.68f;          // x base colour

    [Header("Rain audio")]
    [SerializeField] float maxVolume = 0.5f;
    [SerializeField] float garageEdgeZ = -4f;          // head z below this = inside the garage
    [SerializeField] float shelteredVolume = 0.5f;     // x volume inside
    [SerializeField] float shelteredCutoff = 1400f;    // Hz inside
    [SerializeField] float openCutoff = 22000f;        // Hz outside (= no filtering)

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
    static readonly int ExposureId = Shader.PropertyToID("_Exposure");
    static readonly int SkyTintId = Shader.PropertyToID("_SkyTint");
    static readonly int SunSizeId = Shader.PropertyToID("_SunSize");

    Material[] wetCopies;
    Color[] dryColours;
    float[] drySmoothness;

    Material skyOriginal, skyCopy;
    float skyExposure, skySunSize;
    Color skyTint;
    bool skyHasExposure, skyHasTint, skyHasSunSize;

    float sunBase;                 // fallback only (no WorldSettings)
    bool started, audioOn;
    bool overridden;
    float overrideRain, overrideWet;
    float shelter;                 // 0 outside .. 1 inside the garage (smoothed)
    float appliedGloom = -1f, appliedWet = -1f;

    /// <summary>Smoothed rain intensity 0..1 (what the particles and the audio follow).</summary>
    public float RainLevel { get; private set; }
    /// <summary>Smoothed track wetness 0..1 (what the asphalt follows).</summary>
    public float WetLevel { get; private set; }
    /// <summary>Darkness of the sky/light/fog 0..1.</summary>
    public float Gloom => Mathf.Max(RainLevel, WetLevel * wetnessGloom);
    public bool ParticlesEmitting => rain != null && rain.isEmitting;
    public bool AudioPlaying => audioOn;
    public bool Overridden => overridden;
    /// <summary>0 = head outside, 1 = inside the garage (smoothed; drives the rain audio).</summary>
    public float Shelter => shelter;
    /// <summary>Runtime copy of wetMaterials[i] (null before Start), for tests.</summary>
    public Material WetCopy(int i) => wetCopies != null && i >= 0 && i < wetCopies.Length ? wetCopies[i] : null;

    /// <summary>Force a weather state (tests, debug) instead of the race's. Still fades in; SnapToTarget() skips the fade.</summary>
    public void SetOverride(float rainAmount, float wetness)
    {
        overridden = true;
        overrideRain = Mathf.Clamp01(rainAmount);
        overrideWet = Mathf.Clamp01(wetness);
    }

    public void ClearOverride() => overridden = false;

    /// <summary>Jump to the current target (race weather or override) without the fade.</summary>
    public void SnapToTarget()
    {
        Targets(out float r, out float w);
        RainLevel = r;
        WetLevel = w;
        if (started) ApplyAll(0f);
    }

    [ContextMenu("Test: heavy rain")] void TestHeavy() => SetOverride(1f, 0.9f);
    [ContextMenu("Test: light rain")] void TestLight() => SetOverride(0.5f, 0.3f);
    [ContextMenu("Test: wet track, no rain")] void TestDrying() => SetOverride(0f, 0.7f);
    [ContextMenu("Test: clear override")] void TestClear() => ClearOverride();

    // Start (not Awake): StaticMeshCombiner has merged the lane/track in Awake, so the merged renderers exist.
    void Start()
    {
        SwapWetMaterials();

        skyOriginal = RenderSettings.skybox;
        if (skyOriginal != null)
        {
            skyCopy = new Material(skyOriginal) { name = skyOriginal.name + " (weather)" };
            skyHasExposure = skyCopy.HasProperty(ExposureId);
            skyHasTint = skyCopy.HasProperty(SkyTintId);
            skyHasSunSize = skyCopy.HasProperty(SunSizeId);
            if (skyHasExposure) skyExposure = skyCopy.GetFloat(ExposureId);
            if (skyHasTint) skyTint = skyCopy.GetColor(SkyTintId);
            if (skyHasSunSize) skySunSize = skyCopy.GetFloat(SunSizeId);
            RenderSettings.skybox = skyCopy;
        }
        if (sun != null) sunBase = sun.intensity;   // only used without a WorldSettings (which owns the sun otherwise)

        if (rain != null) rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (rainAudio != null) { rainAudio.Stop(); rainAudio.volume = 0f; }
        started = true;
        ApplyAll(0f);
    }

    void OnEnable()
    {
        if (!started) return;
        if (skyCopy != null) RenderSettings.skybox = skyCopy;
        appliedGloom = appliedWet = -1f;
    }

    // Back to dry / default.
    void OnDisable()
    {
        if (!started) return;
        RainLevel = WetLevel = 0f;
        shelter = 0f;
        ApplyAll(0f);
        if (rain != null) rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (skyCopy != null && RenderSettings.skybox == skyCopy) RenderSettings.skybox = skyOriginal;
    }

    void OnDestroy()
    {
        if (skyCopy != null) Destroy(skyCopy);
        if (wetCopies != null)
            foreach (var m in wetCopies) if (m != null) Destroy(m);
    }

    void Targets(out float rainTarget, out float wetTarget)
    {
        if (overridden) { rainTarget = overrideRain; wetTarget = overrideWet; return; }
        var sim = director != null ? director.Sim : null;
        rainTarget = sim != null ? Mathf.Clamp01(sim.weather.Rain) : 0f;
        wetTarget = sim != null ? Mathf.Clamp01(sim.weather.Wetness) : 0f;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        Targets(out float rainTarget, out float wetTarget);
        RainLevel = Mathf.MoveTowards(RainLevel, rainTarget, dt / Mathf.Max(0.01f, rainFadeTime));
        WetLevel = Mathf.MoveTowards(WetLevel, wetTarget, dt / Mathf.Max(0.01f, wetFadeTime));
        ApplyAll(dt);
    }

    void ApplyAll(float dt)
    {
        ApplyRain();
        ApplyAudio(dt);
        float gloom = Gloom;
        if (gloom != appliedGloom) { appliedGloom = gloom; ApplyMood(gloom); }
        if (WetLevel != appliedWet) { appliedWet = WetLevel; ApplyWet(WetLevel); }
    }

    // ---------------------------------------------------------------- rain particles

    void ApplyRain()
    {
        if (rain == null) return;
        if (head != null)
        {
            // Follows the head in X/Z; the box's garage-side edge never goes below dryEdgeZ, so the garage stays dry
            // and from inside you see the rain falling outside the opening. (The slant is along X only.)
            Vector3 p = head.position;
            rain.transform.position = new Vector3(p.x, emitterHeight, Mathf.Max(p.z, dryEdgeZ + emitterHalfDepth));
        }
        float rate = RainLevel > 0.01f ? heavyRate * RainLevel : 0f;
        var emission = rain.emission;
        emission.rateOverTime = rate;
        if (rate > 0f) { if (!rain.isEmitting) rain.Play(true); }
        else if (rain.isEmitting) rain.Stop(true, ParticleSystemStopBehavior.StopEmitting);   // falling drops finish
    }

    // ---------------------------------------------------------------- audio

    void ApplyAudio(float dt)
    {
        if (rainAudio == null) return;
        bool inside = head != null && head.position.z < garageEdgeZ;
        shelter = Mathf.MoveTowards(shelter, inside ? 1f : 0f, dt * 2f);

        float volume = maxVolume * Mathf.Sqrt(RainLevel) * Mathf.Lerp(1f, shelteredVolume, shelter);
        rainAudio.volume = volume;
        if (rainLowPass != null) rainLowPass.cutoffFrequency = Mathf.Lerp(openCutoff, shelteredCutoff, shelter);

        // Own flag instead of isPlaying (which can read false while the Options menu pauses the listener).
        bool want = volume > 0.002f;
        if (want && !audioOn) { rainAudio.Play(); audioOn = true; }
        else if (!want && audioOn) { rainAudio.Stop(); audioOn = false; }
    }

    // ---------------------------------------------------------------- sky, fog, light

    void ApplyMood(float gloom)
    {
        // Fog: Linear all the time; only the distances move. 1 / range grows with the gloom, so it fades in evenly.
        RenderSettings.fogColor = fogColour;
        if (gloom < 0.002f)
        {
            RenderSettings.fogStartDistance = DryFogStart;
            RenderSettings.fogEndDistance = DryFogEnd;
        }
        else
        {
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogStart + fogRange / gloom;
        }

        if (skyCopy != null)
        {
            if (skyHasExposure) skyCopy.SetFloat(ExposureId, skyExposure * Mathf.Lerp(1f, skyExposureAtFullGloom, gloom));
            if (skyHasTint) skyCopy.SetColor(SkyTintId, Color.Lerp(skyTint, skyTintAtFullGloom, gloom));
            if (skyHasSunSize) skyCopy.SetFloat(SunSizeId, skySunSize * (1f - gloom));   // no sun disc in the rain
        }

        // Sun + ambient: WorldSettings multiplies these into its Brightness option. The ambient goes in steps of 0.04
        // because each change rewrites the outdoor light probes there.
        float sunMul = Mathf.Lerp(1f, sunAtFullGloom, gloom);
        float ambientMul = Mathf.Round(Mathf.Lerp(1f, ambientAtFullGloom, gloom) * 25f) / 25f;
        if (WorldSettings.Instance != null) WorldSettings.Instance.SetWeatherLight(sunMul, ambientMul);
        else if (sun != null) sun.intensity = sunBase * sunMul;
    }

    // ---------------------------------------------------------------- wet asphalt

    void SwapWetMaterials()
    {
        int n = wetMaterials != null ? wetMaterials.Length : 0;
        wetCopies = new Material[n];
        dryColours = new Color[n];
        drySmoothness = new float[n];
        for (int i = 0; i < n; i++)
        {
            if (wetMaterials[i] == null) continue;
            wetCopies[i] = new Material(wetMaterials[i]) { name = wetMaterials[i].name + " (weather)" };
            dryColours[i] = wetMaterials[i].GetColor(BaseColorId);
            drySmoothness[i] = wetMaterials[i].GetFloat(SmoothnessId);
        }
        if (wetRoots == null) return;
        foreach (var root in wetRoots)
        {
            if (root == null) continue;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                    for (int i = 0; i < n; i++)
                        if (mats[m] != null && mats[m] == wetMaterials[i]) { mats[m] = wetCopies[i]; changed = true; }
                if (changed) r.sharedMaterials = mats;
            }
        }
    }

    void ApplyWet(float wet)
    {
        if (wetCopies == null) return;
        float darken = Mathf.Lerp(1f, wetDarken, wet);
        for (int i = 0; i < wetCopies.Length; i++)
        {
            if (wetCopies[i] == null) continue;
            Color c = dryColours[i];
            wetCopies[i].SetColor(BaseColorId, new Color(c.r * darken, c.g * darken, c.b * darken, c.a));
            wetCopies[i].SetFloat(SmoothnessId, Mathf.Lerp(drySmoothness[i], wetSmoothness, wet));
        }
    }
}
