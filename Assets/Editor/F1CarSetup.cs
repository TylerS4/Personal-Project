// F1CarSetup.cs  -  Pit Stop VR (CSCI 379)
// Editor-only setup for the Blender-generated art in
//   Assets/Models/F1Car/    (car, wheels, wings)
//   Assets/Models/PitProps/ (wheel gun, jacks, tyre rack, release light)
//   Assets/Models/Environment/ (garages, pit wall, timing stand, track wall, grandstands)
//
//  * F1CarImportRules: import settings for those FBX files + the palette texture
//    (applied automatically every time Unity imports them).
//  * Tools > Pit Stop > Set Up F1 Car: creates/updates the materials, links them to
//    every FBX, and rebuilds Assets/Prefabs/F1Car.prefab. Safe to re-run any time.
//  * Runs once automatically whenever a material it expects is missing
//    (e.g. after new art is dropped in).
//
// Materials created in Assets/Models/F1Car/Materials/:
//   F1_Palette                shared colour palette (everything)
//   F1_TyreCompound           default tyre stripe (soft red) - what the FBX files use
//   F1_Tyre_Soft/Medium/Hard/Inter/Wet   swap onto the stripe slot to change compound
//   F1_Lamp_Off/Red/Green     release-light lamps (Red/Green glow)
//   F1_Lamp_Amber/Orange      wheel-gun status light (with Green)
//   F1_Team_Blue/Green/Red/Orange/Yellow  body colour of F1_Car_LOD (neighbour cars; slot "F1_Team")
// Materials created in Assets/Models/Environment/Materials/:
//   ENV_Palette               shared environment palette
//   ENV_Glow                  ceiling light strips (emissive, baked emissive for lightmapping later)
//   ENV_Team_Blue/Green/Red/Orange/Yellow  team panels (fascia, cabinets, stand roof); FBX default = Blue
//   ENV_Palette_Garage, ENV_Glow_Garage   copies for our garage only (Options > DISPLAY > Garage lights)
//
// Does NOT touch any scene.

using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PitStop.EditorTools
{
    /// <summary>Import settings for the generated art folders.</summary>
    public class F1CarImportRules : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!F1CarSetup.IsArtPath(assetPath)) return;
            var ti = (TextureImporter)assetImporter;
            ti.filterMode = FilterMode.Point;                            // crisp palette cells
            ti.mipmapEnabled = false;                                    // mips would blur the cells together
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.sRGBTexture = true;
        }

        void OnPreprocessModel()
        {
            if (!F1CarSetup.IsArtPath(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f;                                         // 1 unit = 1 m (Blender exported in metres)
            mi.useFileScale = true;
            mi.bakeAxisConversion = false;                               // axes already converted by the Blender script
            mi.importNormals = ModelImporterNormals.Import;              // keep the sharp/smooth edges from Blender
            mi.importCameras = false;
            mi.importLights = false;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            // Static scenery (environment, neighbour LOD cars, static pit props) is lightmapped: it needs lightmap UVs.
            // The car, wheels, wings, jacks and gun move, so they use light probes instead.
            bool isStatic = F1CarSetup.IsStaticArt(assetPath);
            mi.generateSecondaryUV = isStatic;
            // Static scenery is merged at load (StaticMeshCombiner), which needs a CPU copy of the mesh.
            mi.isReadable = isStatic;
        }
    }

    public static class F1CarSetup
    {
        public const string CarFolder   = "Assets/Models/F1Car";
        public const string PropsFolder = "Assets/Models/PitProps";
        public const string EnvFolder   = "Assets/Models/Environment";
        const string MatFolder  = "Assets/Models/F1Car/Materials";
        const string EnvMatFolder = "Assets/Models/Environment/Materials";
        const string PrefabDir  = "Assets/Prefabs";
        public const string PrefabPath = "Assets/Prefabs/F1Car.prefab";

        // name -> sRGB colour of each tyre compound stripe (real F1 colours)
        static readonly (string name, Color32 col)[] Compounds =
        {
            ("F1_Tyre_Soft",   new Color32(0xE3, 0x26, 0x1C, 0xFF)),
            ("F1_Tyre_Medium", new Color32(0xF5, 0xC5, 0x18, 0xFF)),
            ("F1_Tyre_Hard",   new Color32(0xF2, 0xF4, 0xF7, 0xFF)),
            ("F1_Tyre_Inter",  new Color32(0x2D, 0xB8, 0x4C, 0xFF)),
            ("F1_Tyre_Wet",    new Color32(0x1E, 0x7B, 0xE0, 0xFF)),
        };

        // Team colours (same as the greybox M_Team* materials). Used for F1_Team_* (LOD car) and ENV_Team_* (garages).
        public static readonly (string name, Color col)[] Teams =
        {
            ("Blue",   new Color(0.05f, 0.25f, 0.80f)),
            ("Green",  new Color(0.05f, 0.45f, 0.30f)),
            ("Red",    new Color(0.75f, 0.06f, 0.06f)),
            ("Orange", new Color(1.00f, 0.50f, 0.05f)),
            ("Yellow", new Color(0.95f, 0.80f, 0.10f)),
        };

        // Every material the setup is expected to produce (auto-run checks these)
        public static readonly string[] ExpectedMaterials =
        {
            "F1_Palette", "F1_TyreCompound", "F1_Tyre_Soft", "F1_Tyre_Medium", "F1_Tyre_Hard",
            "F1_Tyre_Inter", "F1_Tyre_Wet", "F1_Lamp_Off", "F1_Lamp_Red", "F1_Lamp_Green", "F1_Lamp_Amber", "F1_Lamp_Orange",
            "F1_Team_Blue"
        };
        public static readonly string[] ExpectedEnvMaterials = { "ENV_Palette", "ENV_Glow", "ENV_Team_Blue", "ENV_Palette_Garage", "ENV_Glow_Garage" };

        public static bool IsArtPath(string path) =>
            path.StartsWith(CarFolder + "/") || path.StartsWith(PropsFolder + "/") || path.StartsWith(EnvFolder + "/");

        // Models placed as static, lightmapped scenery (the wing stand and gun hook are builder primitives, which
        // already have lightmap UVs).
        static readonly string[] StaticProps = { "TireRack", "TireWall", "UsedTireCart", "ReleaseLight" };
        public static bool IsStaticArt(string path) =>
            path.StartsWith(EnvFolder + "/") || path.EndsWith("/F1_Car_LOD.fbx") ||
            (path.StartsWith(PropsFolder + "/") && System.Array.IndexOf(StaticProps, System.IO.Path.GetFileNameWithoutExtension(path)) >= 0);

        public static string MatPath(string name) => MatFolder + "/" + name + ".mat";
        public static string EnvMatPath(string name) => EnvMatFolder + "/" + name + ".mat";

        [MenuItem("Tools/Pit Stop/Set Up F1 Car")]
        public static void Run()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(CarFolder + "/F1_Chassis.fbx") == null)
            {
                Debug.LogError("[F1] F1_Chassis.fbx not found in " + CarFolder);
                return;
            }

            // 1. Materials --------------------------------------------------------
            EnsureFolder(MatFolder);
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(CarFolder + "/F1_Palette.png");
            var paletteMat = GetOrCreateMaterial("F1_Palette", Color.white, palette, 0.4f);
            var bandMat = GetOrCreateMaterial("F1_TyreCompound", Compounds[0].col, null, 0.3f);
            foreach (var (name, col) in Compounds)
                GetOrCreateMaterial(name, col, null, 0.3f);
            var lampOff = GetOrCreateMaterial("F1_Lamp_Off", new Color32(0x2A, 0x2D, 0x33, 0xFF), null, 0.8f);
            GetOrCreateMaterial("F1_Lamp_Red", new Color32(0xFF, 0x20, 0x10, 0xFF), null, 0.8f,
                                emission: new Color(1f, 0.08f, 0.04f) * 4f);
            GetOrCreateMaterial("F1_Lamp_Green", new Color32(0x20, 0xFF, 0x50, 0xFF), null, 0.8f,
                                emission: new Color(0.05f, 1f, 0.12f) * 2f);   // x4 washed out to cyan
            // Wheel gun status light: amber = running / lined up, orange = nut loosened (green = tightened).
            GetOrCreateMaterial("F1_Lamp_Amber", new Color32(0xFF, 0xB0, 0x20, 0xFF), null, 0.8f,
                                emission: new Color(1f, 0.55f, 0.04f) * 2f);
            GetOrCreateMaterial("F1_Lamp_Orange", new Color32(0xFF, 0x60, 0x10, 0xFF), null, 0.8f,
                                emission: new Color(1f, 0.25f, 0.02f) * 2f);
            // LOD car body ("F1_Team" slot): one per team colour, Blue is the FBX default.
            foreach (var (team, col) in Teams)
                GetOrCreateMaterial("F1_Team_" + team, col, null, 0.4f);
            var lodTeam = AssetDatabase.LoadAssetAtPath<Material>(MatPath("F1_Team_Blue"));

            // Environment materials (own palette + glow + team panels).
            EnsureFolder(EnvMatFolder);
            var envPaletteTex = AssetDatabase.LoadAssetAtPath<Texture2D>(EnvFolder + "/ENV_Palette.png");
            var envPalette = GetOrCreateMaterial("ENV_Palette", Color.white, envPaletteTex, 0.25f, folder: EnvMatFolder);
            // Glow strips: HDR white x3, marked baked emissive so they light the garage once lighting is baked.
            var envGlow = GetOrCreateMaterial("ENV_Glow", Color.white, null, 0.2f, emission: Color.white * 3f,
                                              folder: EnvMatFolder, giFlags: MaterialGlobalIlluminationFlags.BakedEmissive);
            // Our garage's own copies (same values): the Options menu's "Garage lights" scales these at runtime
            // without touching the neighbours (who keep the shared ENV_Palette / ENV_Glow).
            GetOrCreateMaterial("ENV_Palette_Garage", Color.white, envPaletteTex, 0.25f, folder: EnvMatFolder);
            GetOrCreateMaterial("ENV_Glow_Garage", Color.white, null, 0.2f, emission: Color.white * 3f,
                                folder: EnvMatFolder, giFlags: MaterialGlobalIlluminationFlags.BakedEmissive);
            foreach (var (team, col) in Teams)
                GetOrCreateMaterial("ENV_Team_" + team, col, null, 0.4f, folder: EnvMatFolder);
            var envTeam = AssetDatabase.LoadAssetAtPath<Material>(EnvMatPath("ENV_Team_Blue"));
            // Scenery props (Environment/Props, build_props.py): switchable lamps (start lights: off / red, swapped at
            // runtime by GameFlow) and the far backdrop, which is unlit (no lighting cost, still fogged in the rain).
            var envLampOff = GetOrCreateMaterial("ENV_Lamp_Off", new Color32(0x2A, 0x2D, 0x33, 0xFF), null, 0.2f, folder: EnvMatFolder);
            GetOrCreateMaterial("ENV_Lamp_Red", new Color32(0xFF, 0x20, 0x10, 0xFF), null, 0.2f,
                                emission: new Color(1f, 0.08f, 0.04f) * 4f, folder: EnvMatFolder);
            var hillFar = GetOrCreateUnlit("ENV_HillFar", new Color32(0x8F, 0xA6, 0xB2, 0xFF));
            var hillNear = GetOrCreateUnlit("ENV_HillNear", new Color32(0x6C, 0x8F, 0x74, 0xFF));
            var trees = GetOrCreateUnlit("ENV_Trees", new Color32(0x35, 0x5E, 0x3B, 0xFF));
            AssetDatabase.SaveAssets();

            // 2. Point every FBX's materials at those assets, then reimport ---------
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { CarFolder, PropsFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) continue;
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "F1_Palette"), paletteMat);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "F1_TyreCompound"), bandMat);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "F1_Lamp"), lampOff);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "F1_Team"), lodTeam);
                importer.SaveAndReimport();
            }
            AssetDatabase.ImportAsset(EnvFolder + "/ENV_Palette.png", ImportAssetOptions.ForceUpdate);   // point filter etc.
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { EnvFolder }))
            {
                if (!(AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) is ModelImporter importer)) continue;
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "ENV_Palette"), envPalette);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "ENV_Glow"), envGlow);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "ENV_Team"), envTeam);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "ENV_Lamp"), envLampOff);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "ENV_HillFar"), hillFar);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "ENV_HillNear"), hillNear);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "ENV_Trees"), trees);
                importer.SaveAndReimport();
            }

            // 3. Assembled car prefab ------------------------------------------------
            BuildPrefab();
        }

        static void BuildPrefab()
        {
            EnsureFolder(PrefabDir);
            var root = new GameObject("F1Car");
            try
            {
                var chassis = Spawn(CarFolder + "/F1_Chassis.fbx", root.transform);
                Attach(chassis, "Hub_FL", "F1_Wheel_Front", "Wheel_FL");
                Attach(chassis, "Hub_FR", "F1_Wheel_Front", "Wheel_FR");
                Attach(chassis, "Hub_RL", "F1_Wheel_Rear", "Wheel_RL");
                Attach(chassis, "Hub_RR", "F1_Wheel_Rear", "Wheel_RR");
                Attach(chassis, "Mount_FrontWing", "F1_FrontWing_High", "FrontWing");
                Attach(chassis, "Mount_RearWing", "F1_RearWing_High", "RearWing");

                // Sanity check: real F1 car is ~5.4 m long (Z) and ~2 m wide (X)
                var b = new Bounds(root.transform.position, Vector3.zero);
                foreach (var r in root.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                Debug.Log($"[F1] Car size  X(width) {b.size.x:F2} m  Y(height) {b.size.y:F2} m  Z(length) {b.size.z:F2} m");

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log("[F1] Saved " + PrefabPath + "  (nose points +Z). Pit props are in " + PropsFolder);
            }
            finally
            {
                Object.DestroyImmediate(root);   // temp object only; nothing is left in the open scene
            }
        }

        // ---------------------------------------------------------------- helpers
        /// <summary>Instantiate a model (kept linked to its FBX) under a parent, at the parent's origin.</summary>
        static GameObject Spawn(string assetPath, Transform parent)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = src.transform.localRotation;
            go.transform.localScale = src.transform.localScale;
            return go;
        }

        /// <summary>Put a part on one of the chassis attach points (Hub_*, Mount_*).</summary>
        static void Attach(GameObject chassis, string point, string model, string newName)
        {
            var t = FindDeep(chassis.transform, point);
            if (t == null) { Debug.LogWarning("[F1] Attach point not found: " + point); return; }
            Spawn(CarFolder + "/" + model + ".fbx", t).name = newName;
        }

        static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform c in parent)
            {
                if (c.name == name) return c;
                var hit = FindDeep(c, name);
                if (hit != null) return hit;
            }
            return null;
        }

        // Flat unlit colour (URP/Unlit), for the far backdrop: no lights, no shadows, fog still applies.
        static Material GetOrCreateUnlit(string name, Color color)
        {
            string path = EnvMatFolder + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material GetOrCreateMaterial(string name, Color color, Texture tex, float smoothness,
                                            Color? emission = null, string folder = MatFolder,
                                            MaterialGlobalIlluminationFlags giFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive)
        {
            string path = folder + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                // URP project -> URP/Lit; falls back to Standard for the built-in pipeline
                var shader = GraphicsSettings.currentRenderPipeline != null
                    ? Shader.Find("Universal Render Pipeline/Lit")
                    : Shader.Find("Standard");
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);   // URP
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);           // Built-in
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);   // HDR: >1 makes it glow
                mat.globalIlluminationFlags = giFlags;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }

    /// <summary>When the project opens with the art present but a material missing, run the setup once.</summary>
    [InitializeOnLoad]
    static class F1CarAutoSetup
    {
        static F1CarAutoSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (AssetDatabase.LoadAssetAtPath<GameObject>(F1CarSetup.CarFolder + "/F1_Chassis.fbx") == null) return;
                bool missing = AssetDatabase.LoadAssetAtPath<GameObject>(F1CarSetup.PrefabPath) == null;
                foreach (var m in F1CarSetup.ExpectedMaterials)
                    missing |= AssetDatabase.LoadAssetAtPath<Material>(F1CarSetup.MatPath(m)) == null;
                if (AssetDatabase.IsValidFolder(F1CarSetup.EnvFolder))
                    foreach (var m in F1CarSetup.ExpectedEnvMaterials)
                        missing |= AssetDatabase.LoadAssetAtPath<Material>(F1CarSetup.EnvMatPath(m)) == null;
                if (missing) F1CarSetup.Run();
            };
        }
    }
}
