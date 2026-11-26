using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the effects (roadmap prompt 5; runtime: Assets/Scripts/Effects/PitEffects.cs) under
/// "--- SYSTEMS ---/PitEffects": one world-space particle system per kind (sparks, gun exhaust, tyre / brake smoke,
/// dust, rain spray, door drips, lane splashes, carbon shards), 8 pooled rubber-mark floor quads, a brake-glow disc
/// inside each hub of both cars, and ScalePunch on the race pit board and the TV timer. Textures are generated here
/// (soft dot, smoke puff) into Assets/Textures/Effects; materials in Assets/Materials/Effects. No outside assets.
/// </summary>
public static class EffectsBuilder
{
    const string TexFolder = "Assets/Textures/Effects";
    const string MatFolder = "Assets/Materials/Effects";
    const string SettingsPath = "Assets/Settings/EffectsSettings.asset";

    public static PitEffects Build(Transform systems, PitCarController[] cars, WheelGun gun, PitStopTimer timer, Camera head)
    {
        EnsureFolder("Assets/Textures"); EnsureFolder(TexFolder); EnsureFolder("Assets/Materials"); EnsureFolder(MatFolder);
        var dot = Texture("FX_SoftDot", puff: false);
        var puff = Texture("FX_Puff", puff: true);
        var additive = ParticleMaterial("M_FX_Additive", dot, additive: true);
        var smokeMat = ParticleMaterial("M_FX_Smoke", puff, additive: false);
        var dotAlpha = ParticleMaterial("M_FX_Dot", dot, additive: false);

        var root = RaceBuilder.Group("PitEffects", systems);
        var fx = root.gameObject.AddComponent<PitEffects>();
        var settings = AssetDatabase.LoadAssetAtPath<EffectsSettings>(SettingsPath);
        if (settings == null) { settings = ScriptableObject.CreateInstance<EffectsSettings>(); AssetDatabase.CreateAsset(settings, SettingsPath); }

        var sparks = Particles("Sparks", root, additive, 0.15f, 0.35f, 0.008f, 0.016f, new Color(1f, 0.72f, 0.3f, 1f), 1f, 1f, 240, stretch: true);
        var exhaust = Particles("GunExhaust", root, smokeMat, 0.4f, 0.6f, 0.04f, 0.07f, new Color(1f, 1f, 1f, 0.22f), -0.05f, 2.2f, 60, false);
        var smoke = Particles("TyreSmoke", root, smokeMat, 1.2f, 2.0f, 0.4f, 0.7f, new Color(0.85f, 0.85f, 0.86f, 0.5f), -0.05f, 3f, 400, false);
        var dust = Particles("Dust", root, smokeMat, 0.6f, 1.0f, 0.15f, 0.3f, new Color(0.62f, 0.58f, 0.52f, 0.4f), 0.05f, 2f, 120, false);
        var spray = Particles("Spray", root, smokeMat, 0.5f, 0.9f, 0.3f, 0.6f, new Color(0.78f, 0.82f, 0.88f, 0.35f), 0.4f, 2.5f, 600, false);
        var drips = Particles("Drips", root, dotAlpha, 0.6f, 0.7f, 0.012f, 0.018f, new Color(0.8f, 0.86f, 0.95f, 0.6f), 1f, 1f, 150, stretch: true);
        var splashes = Particles("Splashes", root, dotAlpha, 0.2f, 0.3f, 0.03f, 0.06f, new Color(0.85f, 0.9f, 0.97f, 0.55f), 1f, 1.5f, 100, false);
        var shards = Particles("Shards", root, dotAlpha, 0.8f, 1.2f, 0.02f, 0.04f, new Color(0.08f, 0.08f, 0.09f, 1f), 1f, 1f, 60, false);

        // Rubber marks: dark transparent floor quads (pooled; faded by PitEffects).
        var markMat = UnlitMaterial("M_FX_RubberMark", new Color(0.05f, 0.05f, 0.05f, 0.55f), transparent: true);
        var marks = new Object[8];
        var markRoot = RaceBuilder.Group("RubberMarks", root);
        for (int i = 0; i < marks.Length; i++)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "RubberMark_" + i;
            q.transform.SetParent(markRoot, false);
            q.transform.SetPositionAndRotation(new Vector3(0, -10f, 0), Quaternion.Euler(90, 0, 0));
            q.transform.localScale = new Vector3(1.3f, 0.28f, 1f);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = markMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;
            marks[i] = r;
        }

        // Brake glow discs: a thin orange disc inside each hub, a little inboard of the wheel's centre (seen through
        // the spokes). Unlit, HDR colour from PitEffects (blooms on PC).
        var glowMat = UnlitMaterial("M_FX_BrakeGlow", new Color(1f, 0.35f, 0.05f, 1f), transparent: false);
        var discs = new System.Collections.Generic.List<Object>();
        foreach (var car in cars)
            foreach (var corner in car.Corners)
            {
                var hub = corner.transform;
                var d = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                d.name = "BrakeGlow";
                d.transform.SetParent(hub, false);
                // Every hub's outward side is its local -X (the wheel nut points that way on all four), so inboard = +X.
                d.transform.localPosition = new Vector3(0.12f, 0, 0);
                d.transform.localRotation = Quaternion.Euler(0, 0, 90);      // cylinder axis (Y) along the axle (X)
                d.transform.localScale = new Vector3(0.27f, 0.004f, 0.27f);
                Object.DestroyImmediate(d.GetComponent<Collider>());
                var r = d.GetComponent<Renderer>();
                r.sharedMaterial = glowMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.enabled = false;
                discs.Add(r);
            }

        // Pops on the race pit board and the TV timer.
        var board = GameObject.Find("PitBoardRace");
        var tv = GameObject.Find("TV_Text");
        var boardPunch = board != null ? board.AddComponent<ScalePunch>() : null;
        var tvPunch = tv != null ? tv.AddComponent<ScalePunch>() : null;

        var traffic = GameObject.Find("--- CARS ---")?.transform.Find("Traffic");
        RaceBuilder.Set(fx, ("settings", settings), ("weather", Object.FindFirstObjectByType<WeatherVisuals>()), ("gun", gun),
            ("traffic", traffic), ("head", head.transform), ("sparks", sparks), ("exhaust", exhaust), ("smoke", smoke),
            ("dust", dust), ("spray", spray), ("drips", drips), ("splashes", splashes), ("shards", shards),
            ("engineer", Object.FindFirstObjectByType<Engineer>()), ("pitBoardPunch", boardPunch), ("timer", timer),
            ("timerPunch", tvPunch));
        RaceBuilder.SetArray(fx, "cars", cars);
        RaceBuilder.SetArray(fx, "brakeDiscs", discs.ToArray());
        RaceBuilder.SetArray(fx, "rubberMarks", marks);
        AssetDatabase.SaveAssets();
        return fx;
    }

    // World-space system fed by PitEffects.Emit(): emission off, always "playing", fades out over its life and grows.
    static ParticleSystem Particles(string name, Transform parent, Material mat, float lifeMin, float lifeMax, float sizeMin, float sizeMax,
                                 Color colour, float gravity, float grow, int max, bool stretch)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startSpeed = 0f;
        main.startColor = colour;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = max;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        var shape = ps.shape;
        shape.enabled = false;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        if (grow > 1.01f)
        {
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f / grow, 1f, 1f));
        }

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        if (stretch) { r.lengthScale = 1f; r.velocityScale = 0.04f; }
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return ps;
    }

    // Generated grayscale-alpha textures: a soft round dot, and a lumpy smoke puff (seeded noise).
    static Texture2D Texture(string name, bool puff)
    {
        string path = $"{TexFolder}/{name}.png";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null) return existing;
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        var rng = new System.Random(3);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - r);
                a *= a;
                if (puff) a *= 0.7f + 0.3f * Mathf.PerlinNoise(x * 0.15f + 3.1f, y * 0.15f + 7.7f) + (float)rng.NextDouble() * 0.05f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
            }
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // URP particle material (Particles/Unlit), transparent: alpha blended or additive. Every blend setting is written
    // because a material made from code doesn't go through the shader GUI.
    static Material ParticleMaterial(string name, Texture tex, bool additive)
    {
        string path = $"{MatFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(mat, path); }
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", additive ? 2f : 0f);
        mat.SetFloat("_ColorMode", 0f);
        mat.SetFloat("_SrcBlend", (float)(additive ? BlendMode.SrcAlpha : BlendMode.SrcAlpha));
        mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        mat.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_Cull", (float)CullMode.Off);
        mat.SetFloat("_AlphaClip", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.DisableKeyword("_ALPHAMODULATE_ON");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // URP/Unlit plain colour (brake glow: opaque; rubber marks: alpha blended, drawn over the floor).
    static Material UnlitMaterial(string name, Color colour, bool transparent)
    {
        string path = $"{MatFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(mat, path); }
        mat.SetColor("_BaseColor", colour);
        if (transparent)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
}
