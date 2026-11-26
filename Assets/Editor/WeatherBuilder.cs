using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Scene wiring for the weather visuals (called by PitStopGreyboxBuilder after the rig exists):
/// SYSTEMS/WeatherVisuals with a "Rain" particle system and a "RainAudio" loop, the rain material, and the scene fog
/// (Linear, on, pushed far away: invisible when dry, but its shader variants stay in the Quest build).
/// </summary>
public static class WeatherBuilder
{
    const string MaterialFolder = "Assets/Materials/PitStop";
    const string RainMaterialPath = MaterialFolder + "/M_Rain.mat";
    const string RainClip = "rain_loop.wav";

    const float BoxSize = 10f;        // emitter box, m along X and Z (WeatherVisuals.emitterHalfDepth = half of this)
    const float Lifetime = 0.75f;     // s: 6.5 m up at ~9 m/s
    // Quest: <= 195 streaks alive (260/s x 0.75 s). PC (BuildPlatform): about three times as dense, ~600 alive.
    static int MaxParticles => BuildPlatform.IsQuest ? 200 : 640;
    static float HeavyRate => BuildPlatform.IsQuest ? 260f : 800f;

    public static WeatherVisuals Build(Transform systems, RaceDirector director, Camera playerCamera, Light sun, Transform environment)
    {
        var root = RaceBuilder.Group("WeatherVisuals", systems);
        var visuals = root.gameObject.AddComponent<WeatherVisuals>();

        // ---------- Rain: world-space streaks from a thin box above the player (WeatherVisuals moves it)
        var rainT = RaceBuilder.Group("Rain", root);
        // Emission is along the box's local +Z: point it down with a slight slant along the lane (+X, not Z: no rain
        // may drift under the garage roof). Local Y = world Z.
        rainT.SetPositionAndRotation(new Vector3(0f, 6.5f, 1.2f),
            Quaternion.LookRotation(new Vector3(0.13f, -1f, 0f).normalized, Vector3.forward));
        var ps = rainT.gameObject.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 5f;
        main.loop = true;
        main.playOnAwake = false;                       // WeatherVisuals plays it when it rains
        main.prewarm = false;
        main.startLifetime = Lifetime;
        main.startSpeed = new ParticleSystem.MinMaxCurve(8.5f, 10f);
        main.startSize = 0.02f;                         // streak width (m)
        main.startColor = Color.white;                  // colour + alpha come from the material
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = MaxParticles;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;                     // set from the rain intensity at runtime

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(BoxSize, BoxSize, 0.2f);
        shape.randomDirectionAmount = 0f;
        shape.sphericalDirectionAmount = 0f;

        var psr = rainT.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Stretch;
        psr.lengthScale = 2f;                           // length = size x 2 + speed x 0.03 = ~0.32 m
        psr.velocityScale = 0.03f;
        psr.cameraVelocityScale = 0f;
        psr.sharedMaterial = EnsureRainMaterial();
        psr.shadowCastingMode = ShadowCastingMode.Off;
        psr.receiveShadows = false;
        psr.lightProbeUsage = LightProbeUsage.Off;
        psr.reflectionProbeUsage = ReflectionProbeUsage.Off;

        // ---------- Rain audio: 2D loop on the Ambience group, low-pass for "inside the garage"
        var audioGo = RaceBuilder.Group("RainAudio", root).gameObject;
        var source = PitAudioSetup.AddSource(audioGo, "Ambience", 1f, 100f, spatial: 0f, volume: 0f);
        source.clip = PitAudioSetup.Clip(RainClip);
        source.loop = true;
        source.playOnAwake = false;                     // WeatherVisuals starts/stops it
        var lowPass = audioGo.AddComponent<AudioLowPassFilter>();
        lowPass.cutoffFrequency = 22000f;

        // ---------- Fog: on, Linear, far away = invisible. WeatherVisuals only moves start/end.
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.42f, 0.46f, 0.52f);
        RenderSettings.fogStartDistance = WeatherVisuals.DryFogStart;
        RenderSettings.fogEndDistance = WeatherVisuals.DryFogEnd;

        // ---------- Wiring
        RaceBuilder.Set(visuals, ("director", director), ("head", playerCamera.transform), ("sun", sun),
            ("rain", ps), ("rainAudio", source), ("rainLowPass", lowPass));
        var vso = new SerializedObject(visuals);
        vso.FindProperty("heavyRate").floatValue = HeavyRate;
        vso.ApplyModifiedPropertiesWithoutUndo();
        RaceBuilder.SetArray(visuals, "wetRoots", Child(environment, "PitLane"), Child(environment, "Track"));
        RaceBuilder.SetArray(visuals, "wetMaterials", LoadMaterial("M_Asphalt"), LoadMaterial("M_TrackAsphalt"));
        return visuals;
    }

    static Transform Child(Transform parent, string name)
    {
        var t = parent.Find(name);
        if (t == null) throw new System.Exception($"[WeatherBuilder] {parent.name} has no child '{name}'");
        return t;
    }

    static Material LoadMaterial(string name)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/{name}.mat");
        if (mat == null) throw new System.Exception("[WeatherBuilder] Missing material: " + name);
        return mat;
    }

    // Transparent unlit streak material, pale blue-white, no texture. Every transparency setting is written
    // explicitly because a material made from code doesn't go through the shader GUI that normally sets them.
    static Material EnsureRainMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(RainMaterialPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(mat, RainMaterialPath);
        }
        mat.SetColor("_BaseColor", new Color(0.82f, 0.88f, 0.96f, 0.38f));
        mat.SetFloat("_Surface", 1f);                   // Transparent
        mat.SetFloat("_Blend", 0f);                     // Alpha
        mat.SetFloat("_ColorMode", 0f);                 // Multiply with the particle colour
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_Cull", (float)CullMode.Off);
        mat.SetFloat("_AlphaClip", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.DisableKeyword("_ALPHAMODULATE_ON");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent; // 3000
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
