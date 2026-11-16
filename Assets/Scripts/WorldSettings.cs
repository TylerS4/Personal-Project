using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// DISPLAY + debug-panel settings (on SYSTEMS). No realtime lights are added (the lighting is baked):
/// - Garage lights 50-150%: our garage has its own materials (ENV_Palette_Garage, ENV_Glow_Garage, made by
///   F1CarSetup); at load they are swapped for runtime copies (so the assets never change) whose base colour /
///   emission are scaled. The baked light probes inside the garage are scaled the same way, from an unscaled copy
///   (re-cached whenever the scene's probe data changes, e.g. after a re-bake), so the car and props match.
/// - Brightness 80-120%: sun intensity + ambient intensity, i.e. only the realtime-lit things (car, wheels, jacks,
///   gun, wing); baked surfaces don't change.
/// - Debug panel on/off.
/// - Weather (WeatherVisuals calls SetWeatherLight): a second multiplier on the sun and the ambient intensity, and
///   on the baked probes OUTSIDE the garage, so the car and props in the box go gloomy in the rain. Always computed
///   from the stored base values x Brightness x weather, so the two never drift.
/// </summary>
public class WorldSettings : MonoBehaviour
{
    [SerializeField] Transform garages;               // --- ENVIRONMENT ---/Garages
    [SerializeField] Material garagePalette;          // ENV_Palette_Garage (asset)
    [SerializeField] Material garageGlow;             // ENV_Glow_Garage (asset)
    [SerializeField] Bounds garageBounds = new Bounds(new Vector3(0, 2.25f, -8f), new Vector3(12f, 5f, 8f));
    [SerializeField] Light sun;
    [SerializeField] GameObject debugPanel;           // --- SYSTEMS ---/PitDebugPanel

    Material paletteInstance, glowInstance;
    Color paletteBase, glowEmissionBase;
    float sunBase, ambientBase;

    LightProbes probeCopy;                            // our scaled copy, assigned to LightmapSettings.lightProbes
    SphericalHarmonicsL2[] probesUnscaled;
    readonly List<int> garageProbes = new List<int>();
    bool[] probeInGarage;                             // per probe: inside garageBounds

    float weatherSun = 1f, weatherAmbient = 1f;       // set by WeatherVisuals (1 = dry)

    /// <summary>The game flow allows the debug panel only in Practice (the Options toggle still decides there).</summary>
    public static bool DebugPanelAllowed
    {
        get => debugPanelAllowed;
        set { debugPanelAllowed = value; if (Instance != null) Instance.ApplyDebugPanel(); }
    }
    static bool debugPanelAllowed = true;

    void ApplyDebugPanel()
    {
        if (debugPanel != null) debugPanel.SetActive(GameSettings.ShowDebugPanel && debugPanelAllowed);
    }

    /// <summary>The scene's WorldSettings (null if there is none).</summary>
    public static WorldSettings Instance { get; private set; }
    public float WeatherSun => weatherSun;
    public float WeatherAmbient => weatherAmbient;

    public int GarageProbeCount => garageProbes.Count;
    public float SunIntensity => sun.intensity;
    public Color GaragePaletteColor => paletteInstance != null ? paletteInstance.GetColor("_BaseColor") : Color.clear;
    public Color GarageGlowEmission => glowInstance != null ? glowInstance.GetColor("_EmissionColor") : Color.clear;
    /// <summary>Probe 0..2 SH coefficient of the first garage probe now vs unscaled (for tests).</summary>
    public Vector2 FirstGarageProbeDc => garageProbes.Count == 0 ? Vector2.zero
        : new Vector2(LightmapSettings.lightProbes.bakedProbes[garageProbes[0]][0, 0], probesUnscaled[garageProbes[0]][0, 0]);

    void Awake()
    {
        Instance = this;
        sunBase = sun.intensity;
        ambientBase = RenderSettings.ambientIntensity;
    }

    void OnEnable()
    {
        GameSettings.Changed += OnChanged;
        LightProbes.lightProbesUpdated += OnProbesUpdated;
    }

    void OnDisable()
    {
        GameSettings.Changed -= OnChanged;
        LightProbes.lightProbesUpdated -= OnProbesUpdated;
    }

    // Start: after StaticMeshCombiner (Awake) has made the merged garage meshes, so their materials get swapped too.
    void Start()
    {
        paletteInstance = new Material(garagePalette) { name = garagePalette.name + " (runtime)" };
        glowInstance = new Material(garageGlow) { name = garageGlow.name + " (runtime)" };
        paletteBase = garagePalette.GetColor("_BaseColor");
        glowEmissionBase = garageGlow.GetColor("_EmissionColor");
        foreach (var r in garages.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == garagePalette) { mats[i] = paletteInstance; changed = true; }
                else if (mats[i] == garageGlow) { mats[i] = glowInstance; changed = true; }
            }
            if (changed) r.sharedMaterials = mats;
        }
        Apply();
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>
    /// Weather dimming on top of the Brightness option (1, 1 = dry). The sun follows every call; the outdoor probes
    /// are only rewritten when ambientMul changes, so pass it in coarse steps (WeatherVisuals rounds it to 0.04).
    /// </summary>
    public void SetWeatherLight(float sunMul, float ambientMul)
    {
        bool probes = !Mathf.Approximately(ambientMul, weatherAmbient);
        weatherSun = sunMul;
        weatherAmbient = ambientMul;
        ApplyLight();
        if (probes && paletteInstance != null) ScaleProbes(Mathf.Clamp(GameSettings.GarageLights, 0.5f, 1.5f));
    }

    void ApplyLight()
    {
        if (sun == null) return;                          // scene being torn down
        float b = Mathf.Clamp(GameSettings.Brightness, 0.8f, 1.2f);
        sun.intensity = sunBase * b * weatherSun;
        RenderSettings.ambientIntensity = ambientBase * b * weatherAmbient;
    }

    void OnChanged(string key) => Apply();
    void OnProbesUpdated() { if (LightmapSettings.lightProbes != probeCopy) Apply(); }

    void Apply()
    {
        ApplyDebugPanel();

        ApplyLight();

        if (paletteInstance == null) return;   // before Start
        float g = Mathf.Clamp(GameSettings.GarageLights, 0.5f, 1.5f);
        paletteInstance.SetColor("_BaseColor", new Color(paletteBase.r * g, paletteBase.g * g, paletteBase.b * g, paletteBase.a));
        glowInstance.SetColor("_EmissionColor", new Color(glowEmissionBase.r * g, glowEmissionBase.g * g, glowEmissionBase.b * g, glowEmissionBase.a));
        ScaleProbes(g);
    }

    // Garage probes x Garage lights, every other probe x the weather's ambient multiplier.
    void ScaleProbes(float g)
    {
        var current = LightmapSettings.lightProbes;
        if (current == null) return;                          // nothing baked
        if (current != probeCopy || probesUnscaled == null || probesUnscaled.Length != current.count)
        {
            // New probe data (scene load / re-bake): copy it, so the scene's lighting data asset is never modified.
            probesUnscaled = current.bakedProbes;
            probeCopy = Instantiate(current);
            LightmapSettings.lightProbes = probeCopy;
            garageProbes.Clear();
            var positions = probeCopy.positions;
            probeInGarage = new bool[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                probeInGarage[i] = garageBounds.Contains(positions[i]);
                if (probeInGarage[i]) garageProbes.Add(i);
            }
        }
        var scaled = (SphericalHarmonicsL2[])probesUnscaled.Clone();
        for (int i = 0; i < scaled.Length && i < probeInGarage.Length; i++)
            scaled[i] = probesUnscaled[i] * (probeInGarage[i] ? g : weatherAmbient);
        probeCopy.bakedProbes = scaled;
    }
}
