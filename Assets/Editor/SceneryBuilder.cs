using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Scenery dressing for the pit stop scene (roadmap prompt 2, art from ArtSource/build_props.py, models in
/// Assets/Models/Environment/Props). Called by PitStopGreyboxBuilder.Build: no gameplay, only looks.
/// Layout (world, 1 unit = 1 m): pit building upper floors on every garage module; our garage dressed (air boom,
/// tool chest, tyre blanket cart, telemetry desk + engineers, helmet shelf, nose rack); neighbours with crew; the
/// timing stand manned; start gantry, pit signs, tyre barriers, marshals, camera tower, sponsor boards, floodlights and
/// grandstand flags; footbridges at x +-66 (cars appear / vanish beyond them, CarPath x +-76); a hill / tree / skyline
/// horizon over a big grass ground plane; a podium with the trophy that GameFlow shows with the end panel.
/// Lighting: big near pieces are lightmapped at a low scale; people, signs and other small or far pieces use light
/// probes and cast no shadows; the horizon is unlit. Groups that never change are merged at load (StaticMeshCombiner).
/// </summary>
public static class SceneryBuilder
{
    const string Props = "Assets/Models/Environment/Props/";
    const string EnvMat = "Assets/Models/Environment/Materials/";
    const float GarageWidth = 12f, ArtLength = 78f;
    public const float BridgeX = 66f;                           // footbridges over lane + track (both ends)
    public const float PathEndX = 76f;                          // CarPath Entry / Exit: beyond the bridges

    /// <summary>What GameFlow needs: the start lights on the gantry and the podium to show at the finish.</summary>
    public struct Result { public Renderer[] startLights; public GameObject podium; }

    // Renderers to treat specially once the environment has been marked static (see ApplyLighting).
    static readonly List<Renderer> probeLit = new List<Renderer>();      // no lightmap: light probes, no shadows
    static readonly List<Renderer> unlit = new List<Renderer>();         // horizon: no GI, no shadows at all
    static readonly Dictionary<Renderer, float> lightmapScale = new Dictionary<Renderer, float>();
    static readonly List<GameObject> dynamicObjects = new List<GameObject>();   // flags (they sway): not static

    public static Result Build(Transform environment, RaceTuning tuning, string[] neighbourTeams, float[] neighbourX)
    {
        probeLit.Clear(); unlit.Clear(); lightmapScale.Clear(); dynamicObjects.Clear();
        BuildPitBuilding(environment, neighbourTeams, neighbourX);
        DressOurGarage(environment);
        DressNeighbours(environment, neighbourTeams, neighbourX);
        DressTimingStand(environment);
        var result = new Result();
        result.startLights = BuildTrackDressing(environment, tuning);
        BuildEnds(environment, tuning);
        BuildHorizon(environment);
        result.podium = BuildPodium(environment, tuning);
        return result;
    }

    // ================================================================ pit building

    // Upper floor + balcony + roof terrace on every 12 m module (open and closed), same origin as its Garage,
    // A/B alternating, balcony banner (ENV_Team) = that garage's team colour (closed modules: Blue, like their slot).
    static void BuildPitBuilding(Transform environment, string[] teams, float[] neighbourX)
    {
        var group = Group("PitBuilding", environment);
        int k = 0;
        for (float x = -72f; x <= 72.01f; x += GarageWidth, k++)
        {
            string team = "Blue";
            for (int i = 0; i < neighbourX.Length; i++) if (Mathf.Approximately(neighbourX[i], x)) team = teams[i];
            var upper = Spawn(Props + (k % 2 == 0 ? "PitBuildingUpper_A" : "PitBuildingUpper_B"), group,
                              new Vector3(x, 0, -4), 0f, $"PitBuildingUpper_{x:+0;-0;0}");
            SetTeam(upper, team);
            Lightmap(upper, Mathf.Approximately(x, 0f) ? 0.3f : 0.12f);
        }
        group.gameObject.AddComponent<StaticMeshCombiner>();
    }

    // ================================================================ our garage

    // Inside our garage (x -5.9..5.9, z -12..-4); nothing on the tyre wall, rack, cabinets, screens, start / corner
    // panels or the way to the box. +X wall from the opening back: nose rack (clear of the pilaster and extinguisher),
    // telemetry desk under the screens with two engineers, helmet shelf behind the results screen. -X side: tool chest
    // in front of the cabinets, tyre blanket cart by the opening (clear of the corner panel at z -6.1). Air boom over
    // the box. Box colliders on what the player can walk into.
    static void DressOurGarage(Transform environment)
    {
        var group = Group("GarageDressing", environment);
        var boom = Spawn(Props + "AirBoom", group, new Vector3(0, 0, -4), 0f, "AirBoom");
        SetTeam(boom, "Blue");
        Lightmap(boom, 0.5f);

        var nose = Spawn(Props + "NoseRack", group, new Vector3(5.35f, 0, -5.25f), -90f, "NoseRack");
        var desk = Spawn(Props + "TelemetryDesk", group, new Vector3(5.4f, 0, -7.0f), -90f, "TelemetryDesk");
        SetTeam(desk, "Blue");
        var shelf = Spawn(Props + "HelmetShelf", group, new Vector3(5.88f, 0, -9.3f), -90f, "HelmetShelf");
        SetTeam(shelf, "Blue");
        var chest = Spawn(Props + "ToolChest", group, new Vector3(-5.3f, 0, -7.6f), 90f, "ToolChest");
        SetTeam(chest, "Blue");
        // Back corner (in front of the cabinets, clear of the tyre wall's -X end): the used-tyre bay has the -X wall
        // by the door since prompt 10.
        var cart = Spawn(Props + "TyreBlanketCart", group, new Vector3(-4.75f, 0, -9.3f), 0f, "TyreBlanketCart");
        SetTeam(cart, "Blue");
        foreach (var t in new[] { nose, desk, chest, cart }) { BoundsCollider(t); Lightmap(t, 0.5f); }
        Lightmap(shelf, 0.5f);

        // Two engineers on the desk's stools (sitters on the desk's +Z side, facing its monitors).
        foreach (float sx in new[] { -0.45f, 0.45f })
        {
            var e = Spawn(Props + "Engineer_Seated", group, desk.TransformPoint(new Vector3(sx, 0, 0.62f)), -90f + 180f, "Engineer_Seated");
            SetTeam(e, "Blue");
            ProbeLit(e, castShadows: true);
        }
        group.gameObject.AddComponent<StaticMeshCombiner>();
    }

    // ================================================================ neighbours

    // Each open neighbour garage: tool chest and tyre blanket cart against the side walls, three crew in team colours
    // standing inside the opening (z <= -4.8), well back from their box (cars stop at z 0). No colliders (out of reach).
    static void DressNeighbours(Transform environment, string[] teams, float[] neighbourX)
    {
        var group = Group("NeighbourDressing", environment);
        string[] poses = { "Crew_Stand", "Crew_ArmsCrossed", "Crew_HandsOnHips", "Crew_Kneel" };
        var rng = new System.Random(7);
        for (int i = 0; i < neighbourX.Length; i++)
        {
            float x = neighbourX[i];
            var chest = Spawn(Props + "ToolChest", group, new Vector3(x - 5.3f, 0, -8.6f), 90f, "ToolChest_" + i);
            var cart = Spawn(Props + "TyreBlanketCart", group, new Vector3(x + 4.9f, 0, -7.2f), 0f, "TyreBlanketCart_" + i);
            foreach (var t in new[] { chest, cart }) { SetTeam(t, teams[i]); Lightmap(t, 0.25f); }
            int crew = 3;
            for (int c = 0; c < crew; c++)
            {
                string pose = poses[(i + c) % poses.Length];
                var pos = new Vector3(x - 2.2f + 2.2f * c + (float)rng.NextDouble() * 0.6f, 0, -4.8f - (float)rng.NextDouble() * 1.4f);
                var fig = Spawn(Props + pose, group, pos, (float)(rng.NextDouble() * 60 - 30), $"{pose}_{i}_{c}");
                SetTeam(fig, teams[i]);
                ProbeLit(fig, castShadows: false);
            }
        }
        group.gameObject.AddComponent<StaticMeshCombiner>();
    }

    // Timing stand (0, 0, 8.75): two engineers on its stools (stool tops 0.86 m, at stand-local x -1.3 and +0.42,
    // z -0.15), facing the track, and one standing beside the stand.
    static void DressTimingStand(Transform environment)
    {
        var group = Group("PitWallCrew", environment);
        foreach (float x in new[] { -1.3f, 0.42f })
        {
            var e = Spawn(Props + "Engineer_Seated", group, new Vector3(x, 0, 8.6f), 0f, "Engineer_Seated");
            SetTeam(e, "Blue");
            ProbeLit(e, castShadows: false);
        }
        var st = Spawn(Props + "Engineer_Stand", group, new Vector3(2.65f, 0, 8.55f), -20f, "Engineer_Stand");
        SetTeam(st, "Blue");
        ProbeLit(st, castShadows: false);
        group.gameObject.AddComponent<StaticMeshCombiner>();
    }

    // ================================================================ lane and track

    // Start gantry over the track at x +20 (origin = post on the pit-wall side, spans toward +Z, lights face -X);
    // pit entry signs on the wall side of the lane facing arriving cars; tyre barriers at the pit exit and at both ends
    // of the track wall; marshals, TV camera tower and sponsor boards behind / along the track wall; floodlights behind
    // the grandstand and the pit building; flags in the near grandstand bays. Returns the five start lights.
    static Renderer[] BuildTrackDressing(Transform environment, RaceTuning tuning)
    {
        var group = Group("TrackDressing", environment);

        var gantry = Spawn(Props + "StartGantry", Group("StartGantry", environment), new Vector3(20f, 0, 9.9f), 0f, "StartGantry");
        Lightmap(gantry, 0.15f);
        var lights = new Renderer[5];
        foreach (var r in gantry.GetComponentsInChildren<Renderer>())
            for (int i = 1; i <= 5; i++) if (r.name.StartsWith("StartLight_" + i)) lights[i - 1] = r;

        // Pit entry (cars come from -X): "PIT" board, then the 80 limit sign. Wall side of the fast lane (z 8.6).
        Spawn(Props + "PitEntrySign", group, new Vector3(-58f, 0, 8.55f), 0f, "PitEntrySign");
        Spawn(Props + "SpeedLimitSign", group, new Vector3(-46f, 0, 8.75f), 0f, "SpeedLimitSign");

        // Tyre barriers (4 m modules, track side -Z): two continuing the pit wall line past the pit exit, two at each
        // far end of the track wall.
        foreach (float x in new[] { 80f, 84f })
            Spawn(Props + "TyreBarrier_4m", group, new Vector3(x, 0, 9.5f), 0f, $"TyreBarrier_PitExit_{x:0}");
        foreach (float side in new[] { -1f, 1f })
            foreach (float x in new[] { 80f, 84f })
                Spawn(Props + "TyreBarrier_4m", group, new Vector3(side * x, 0, 24.3f), 0f, $"TyreBarrier_Track_{side * x:+0;-0}");

        // Behind the track wall (run-off grass z 24..27), facing the track (models face -Z / +Z as noted).
        Spawn(Props + "MarshalPost", group, new Vector3(-30f, 0, 25.4f), 0f, "MarshalPost_W");
        Spawn(Props + "MarshalPost", group, new Vector3(45f, 0, 25.4f), 0f, "MarshalPost_E");
        Spawn(Props + "Marshal_Stand", group, new Vector3(-8f, 0, 25.2f), 180f, "Marshal_Stand_1");
        Spawn(Props + "Marshal_Stand", group, new Vector3(31f, 0, 25.2f), 165f, "Marshal_Stand_2");
        Spawn(Props + "CameraTower", group, new Vector3(10f, 0, 25.7f), 0f, "CameraTower");

        // Sponsor boards along the track wall base (face -Z), team names / colours from RaceTuning.
        int n = 0;
        for (float x = -54f; x <= 54.01f; x += 12f, n++)
        {
            var team = tuning.teams[n % tuning.teams.Length];
            var board = Spawn(Props + "SponsorBoard_6m", group, new Vector3(x, 0, 23.1f), 0f, $"SponsorBoard_{x:+0;-0;0}");
            SetTeam(board, TeamMaterialName(n % tuning.teams.Length));
            var label = FindChild(board, "Label");
            Text(label, team.name.ToUpperInvariant(), 0.55f, 4.2f, Color.white, Quaternion.identity);   // between the end chevrons
        }

        // Floodlights (26 m masts, lamps face -Z): four behind the grandstand, two behind the pit building (turned).
        foreach (var (pos, yaw) in new[] { (new Vector3(-62f, 0, 36f), 0f), (new Vector3(62f, 0, 36f), 0f),
                                           (new Vector3(-22f, 0, 38f), 0f), (new Vector3(22f, 0, 38f), 0f),
                                           (new Vector3(-30f, 0, -16f), 180f), (new Vector3(30f, 0, -16f), 180f) })
            Spawn(Props + "FloodlightTower", group, pos, yaw, "FloodlightTower");

        foreach (var r in group.GetComponentsInChildren<Renderer>()) if (!(r is null)) ProbeLitRenderer(r, false);
        group.gameObject.AddComponent<StaticMeshCombiner>();

        // Flags in the near grandstand bays (x -25..25, rows: step k top y 0.5(k+1) at z 27.5 + k), gently swaying.
        var flags = Group("GrandstandFlags", environment);
        var rng = new System.Random(11);
        string[] flagModels = { "CrowdFlag_A", "CrowdFlag_B", "CrowdFlag_C" };
        for (int i = 0; i < 12; i++)
        {
            int row = 1 + rng.Next(5);
            float x = -24f + 48f * i / 11f + (float)(rng.NextDouble() - 0.5);
            var f = Spawn(Props + flagModels[i % 3], flags, new Vector3(x, 0.5f * (row + 1), 27.5f + row), (float)(rng.NextDouble() * 50 - 25), "Flag_" + i);
            f.gameObject.AddComponent<FlagSway>();
            dynamicObjects.Add(f.gameObject);
            foreach (var r in f.GetComponentsInChildren<Renderer>()) ProbeLitRenderer(r, false);
        }
        return lights;
    }

    // ================================================================ ends of the world

    // Footbridges at x +-66 from the pit building face across lane and track, circuit name on both banners; tree
    // clusters past the bridges, at the grandstand ends and behind the stands.
    static void BuildEnds(Transform environment, RaceTuning tuning)
    {
        var group = Group("Bridges", environment);
        foreach (float side in new[] { -1f, 1f })
        {
            var bridge = Spawn(Props + "Bridge", group, new Vector3(side * BridgeX, 0, -4f), 0f, $"Bridge_{side * BridgeX:+0;-0}");
            SetTeam(bridge, "Blue");
            Lightmap(bridge, 0.12f);
            Text(FindChild(bridge, "Label_PosX"), tuning.circuitName, 0.9f, 14f, Color.white, Quaternion.LookRotation(Vector3.left));
            Text(FindChild(bridge, "Label_NegX"), tuning.circuitName, 0.9f, 14f, Color.white, Quaternion.LookRotation(Vector3.right));
        }
        group.gameObject.AddComponent<StaticMeshCombiner>();
    }

    static void BuildHorizon(Transform environment)
    {
        var group = Group("Horizon", environment);
        var hills = Spawn(Props + "Backdrop_Hills", group, Vector3.zero, 0f, "Backdrop_Hills");
        Unlit(hills);

        var rng = new System.Random(5);
        var spots = new List<Vector3>();
        foreach (float side in new[] { -1f, 1f })
        {
            foreach (float z in new[] { -10f, 2f, 14f, 26f, 38f }) spots.Add(new Vector3(side * (86f + (float)rng.NextDouble() * 6f), 0, z));
            spots.Add(new Vector3(side * 72f, 0, 36f));
            spots.Add(new Vector3(side * 80f, 0, 46f));
            spots.Add(new Vector3(side * 45f, 0, 44f));
            spots.Add(new Vector3(side * 12f, 0, 46f));
            spots.Add(new Vector3(side * 50f, 0, -22f));
        }
        int k = 0;
        foreach (var p in spots)
        {
            var tree = Spawn(Props + "TreeCluster", group, p, (float)(rng.NextDouble() * 360), "TreeCluster_" + k++);
            Unlit(tree);
        }

        var sky1 = Spawn(Props + "Skyline", group, new Vector3(0, 0, 260f), 0f, "Skyline_Stand");
        var sky2 = Spawn(Props + "Skyline", group, new Vector3(270f, 0, 10f), 90f, "Skyline_East");
        Unlit(sky1); Unlit(sky2);

        // Grass ground under everything (the existing floors sit on top at y 0), out to the hills.
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "GroundPlane";
        ground.transform.SetParent(group, false);
        ground.transform.position = new Vector3(0, -0.03f, 0);
        ground.transform.localScale = new Vector3(120f, 1f, 120f);   // 1200 m square
        Object.DestroyImmediate(ground.GetComponent<Collider>());
        ground.GetComponent<Renderer>().sharedMaterial = GroundMaterial();
        ProbeLitRenderer(ground.GetComponent<Renderer>(), false);
        group.gameObject.AddComponent<StaticMeshCombiner>();
    }

    // Matte copy of the run-off grass for the ground plane: M_Grass's default smoothness turns a 1.2 km plane seen at a
    // grazing angle into a grey mirror of the sky.
    static Material GroundMaterial()
    {
        const string path = "Assets/Materials/PitStop/M_GroundGrass.mat";
        var grass = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PitStop/M_Grass.mat");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(grass) { name = "M_GroundGrass" };
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", grass.GetColor("_BaseColor"));
        mat.SetFloat("_Smoothness", 0f);
        mat.SetFloat("_SpecularHighlights", 0f);
        mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        mat.SetFloat("_EnvironmentReflections", 0f);
        mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ================================================================ podium

    // Podium past the -12 neighbour box (x -18.9..-16.4, between its box and the next), turned so its numbers face our
    // box; trophy on the top step; circuit name on the backdrop. Hidden until GameFlow shows the end panel.
    static GameObject BuildPodium(Transform environment, RaceTuning tuning)
    {
        var group = Group("Podium", environment);
        var podium = Spawn(Props + "Podium", group, new Vector3(-17.5f, 0, -1.2f), 180f, "Podium");
        SetTeam(podium, "Blue");
        var top = FindChild(podium, "Stand_P1");
        Spawn(Props + "Trophy", group, top.position, 180f, "Trophy");
        Text(FindChild(podium, "Label"), tuning.circuitName, 0.28f, 2.4f, Color.white, podium.rotation * Quaternion.LookRotation(Vector3.right));
        foreach (var r in group.GetComponentsInChildren<Renderer>()) if (!(r is TMPro.TMP_SubMesh)) ProbeLitRenderer(r, true);
        group.gameObject.SetActive(false);
        return group.gameObject;
    }

    // ================================================================ after the environment is marked static

    /// <summary>Called by the builder after it marked the environment static: per-renderer lightmap scales, probe-lit
    /// and unlit pieces (no lightmap, no shadows), and the swaying flags taken out of static.</summary>
    public static void ApplyLighting()
    {
        foreach (var kv in lightmapScale)
        {
            var so = new SerializedObject(kv.Key);
            so.FindProperty("m_ScaleInLightmap").floatValue = kv.Value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        foreach (var r in probeLit)
        {
            var flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject) & ~StaticEditorFlags.ContributeGI;
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags);
            r.lightProbeUsage = LightProbeUsage.BlendProbes;
        }
        foreach (var r in unlit)
        {
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, GameObjectUtility.GetStaticEditorFlags(r.gameObject) & ~StaticEditorFlags.ContributeGI);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
        foreach (var go in dynamicObjects)
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
    }

    // ================================================================ helpers

    static string TeamMaterialName(int teamIndex) => new[] { "Blue", "Green", "Red", "Orange", "Yellow" }[teamIndex % 5];

    static void Lightmap(Transform t, float scale)
    {
        foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true)) lightmapScale[r] = scale;
    }

    static void ProbeLit(Transform t, bool castShadows)
    {
        foreach (var r in t.GetComponentsInChildren<Renderer>(true)) ProbeLitRenderer(r, castShadows);
    }

    static void ProbeLitRenderer(Renderer r, bool castShadows)
    {
        if (r is TMPro.TMP_SubMesh || r.GetComponent<TMPro.TextMeshPro>() != null) return;
        lightmapScale.Remove(r);
        if (!probeLit.Contains(r)) probeLit.Add(r);
        r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        r.receiveShadows = castShadows;
    }

    static void Unlit(Transform t)
    {
        foreach (var r in t.GetComponentsInChildren<Renderer>(true)) unlit.Add(r);
    }

    // Swap the FBX's ENV_Team slot for a team colour (Blue / Green / Red / Orange / Yellow).
    static void SetTeam(Transform model, string team)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(EnvMat + "ENV_Team_" + team + ".mat");
        foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) if (mats[i] != null && mats[i].name.StartsWith("ENV_Team")) mats[i] = mat;
            r.sharedMaterials = mats;
        }
    }

    // Box collider around the model's meshes, in its own space.
    static void BoundsCollider(Transform t)
    {
        bool first = true; var b = new Bounds();
        foreach (var mf in t.GetComponentsInChildren<MeshFilter>())
            foreach (var v in mf.sharedMesh.vertices)
            {
                var p = t.InverseTransformPoint(mf.transform.TransformPoint(v));
                if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p);
            }
        var box = t.gameObject.AddComponent<BoxCollider>();
        box.center = b.center;
        box.size = b.size;
    }

    // World-space TextMeshPro on an empty (Blender empties end up with ".001" suffixes, hence the prefix match).
    static void Text(Transform at, string text, float letterHeight, float width, Color colour, Quaternion worldRotation)
    {
        if (at == null) { Debug.LogWarning("[Scenery] missing label empty for " + text); return; }
        var tmp = new GameObject("Text", typeof(TMPro.TextMeshPro)).GetComponent<TMPro.TextMeshPro>();
        tmp.transform.SetParent(at, false);
        tmp.transform.rotation = worldRotation;
        tmp.transform.position -= tmp.transform.forward * 0.02f;   // 2 cm toward the reader: no z-fighting with the panel
        tmp.text = text;
        tmp.fontSize = letterHeight * 12f;       // font size 1 ~ 0.1 m line, capitals ~70% of it
        tmp.enableAutoSizing = true;             // long names shrink to fit the width
        tmp.fontSizeMin = 1f;
        tmp.fontSizeMax = letterHeight * 12f;
        tmp.fontStyle = TMPro.FontStyles.Bold;
        tmp.alignment = TMPro.TextAlignmentOptions.Center;
        tmp.enableWordWrapping = false;
        tmp.color = colour;
        tmp.rectTransform.sizeDelta = new Vector2(width, letterHeight * 1.6f);
        var r = tmp.GetComponent<Renderer>();
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    static Transform FindChild(Transform root, string prefix)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t != root && t.name.StartsWith(prefix)) return t;
        return null;
    }

    static Transform Group(string name, Transform parent)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    static Transform Spawn(string path, Transform parent, Vector3 position, float yaw, string name)
    {
        if (!path.EndsWith(".fbx")) path += ".fbx";
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null) throw new System.Exception("[Scenery] Missing asset: " + path);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        go.name = name;
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        return go.transform;
    }
}
