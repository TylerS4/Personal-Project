using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Safety car scene pieces (roadmap prompt 9; called by PitStopGreyboxBuilder after the race, traffic and audio exist):
/// - the pit console (PitProps/PitConsole) just inside our garage opening, buttons facing the box: BOX CAR 1 / BOX CAR 2
///   hit volumes (XRSimpleInteractable) over the caps, labels on the front strip, PitConsole component;
/// - two flashing yellow beacons: on top of the release light and on the pit wall opposite our box;
/// - the marshal posts' flags taken out of the static merge so they can wave;
/// - the SafetyCar model (inactive, under CARS/Traffic) for PitLaneTraffic to lead the train down the straight;
/// - SafetyCarVisuals (beacons, flags, crowd reaction).
/// </summary>
public static class SafetyCarBuilder
{
    const string Props = "Assets/Models/PitProps/";
    const string LampMats = "Assets/Models/F1Car/Materials/";

    // Just inside the garage door between the gun hook / rack (x <= 1.3) and the wing stand (x >= 3.55); the player
    // stands in the garage (z ~ -4.9) looking out at the box and the pit wall over it.
    public static readonly Vector3 ConsolePosition = new Vector3(2.6f, 0f, -4.45f);
    public const float ConsoleYaw = 180f;

    public static void Build(Transform systems, Transform interactables, Transform environment, Transform cars,
                             RaceDirector director, Engineer engineer, Transform releaseLight, AudioSource crowd)
    {
        var off = Lamp("F1_Lamp_Off");
        var amber = Lamp("F1_Lamp_Amber");
        var green = Lamp("F1_Lamp_Green");

        BuildConsole(interactables, engineer, off, amber, green);

        // ---------- Beacons
        var root = RaceBuilder.Group("SafetyCarVisuals", systems);
        var lightBounds = Bounds(releaseLight);
        var beacons = new[]
        {
            Beacon("SC_Beacon_ReleaseLight", root, new Vector3(lightBounds.center.x, lightBounds.max.y, lightBounds.center.z), off),
            Beacon("SC_Beacon_PitWall", root, new Vector3(-4f, 1.12f, 9.5f), off),             // between two fence posts
        };

        // ---------- Marshal flags: not static, not merged
        var flags = new System.Collections.Generic.List<Transform>();
        var dressing = environment.Find("TrackDressing");
        foreach (var post in new[] { "MarshalPost_W", "MarshalPost_E" })
        {
            var p = dressing != null ? dressing.Find(post) : null;
            var flag = p != null ? FindDeep(p, "Flag") : null;
            if (flag == null) { Debug.LogWarning("[SafetyCar] no Flag under " + post); continue; }
            foreach (var t in flag.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            flags.Add(flag);
        }
        var combiner = dressing != null ? dressing.GetComponent<StaticMeshCombiner>() : null;
        if (combiner != null)
        {
            var so = new SerializedObject(combiner);
            var keep = so.FindProperty("keepSeparate");
            foreach (var f in flags)
            {
                keep.arraySize++;
                keep.GetArrayElementAtIndex(keep.arraySize - 1).objectReferenceValue = f;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        var visuals = root.gameObject.AddComponent<SafetyCarVisuals>();
        RaceBuilder.Set(visuals, ("director", director), ("lampOff", off), ("lampOn", amber), ("crowd", crowd));
        RaceBuilder.SetArray(visuals, "beacons", beacons);
        RaceBuilder.SetArray(visuals, "marshalFlags", flags.ToArray());

        // ---------- The safety car on the main straight (PitLaneTraffic drives it)
        var traffic = Object.FindFirstObjectByType<PitLaneTraffic>();
        var trafficRoot = cars.Find("Traffic") ?? cars;
        var carAsset = AssetDatabase.LoadAssetAtPath<GameObject>(Props + "SafetyCar.fbx");
        var sc = (GameObject)PrefabUtility.InstantiatePrefab(carAsset, trafficRoot);
        sc.name = "SafetyCar";
        sc.transform.position = new Vector3(0, -50f, 0);
        Renderer bar = null;
        foreach (var r in sc.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = BuildPlatform.IsQuest ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
            if (r.name.StartsWith("LightBar")) { bar = r; r.sharedMaterial = off; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        }
        sc.SetActive(false);
        if (traffic != null) RaceBuilder.Set(traffic, ("safetyCar", sc.transform), ("safetyLightBar", bar));
        else Debug.LogWarning("[SafetyCar] no PitLaneTraffic: the safety car won't drive down the straight");
    }

    static void BuildConsole(Transform interactables, Engineer engineer, Material off, Material amber, Material green)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Props + "PitConsole.fbx");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, interactables);
        go.name = "PitConsole";
        go.transform.SetPositionAndRotation(ConsolePosition, Quaternion.Euler(0, ConsoleYaw, 0));
        var console = go.transform;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
        // Body: column + head (hands and wheels don't go through it).
        var body = console.gameObject.AddComponent<BoxCollider>();
        body.center = new Vector3(0, 0.5f, 0);
        body.size = new Vector3(0.52f, 1.0f, 0.32f);

        var ask = FindDeep(console, "Button_Ask");
        if (ask != null) SetAll(ask.GetComponent<Renderer>(), off);

        // Which way the buttons face: towards the front label strip.
        // The model's front (label strip, Blender -Y) is the console's +Z: with yaw 180 it faces into the garage.
        Vector3 front = console.forward;

        var hits = new Object[2];
        var caps = new Object[2];
        var lamps = new Object[2];
        var labels = new Object[2];
        // The model's "Car1" cap is on the player's right; CAR 1 should be on the left, so the two are swapped.
        for (int i = 0; i < 2; i++)
        {
            string model = (2 - i).ToString();
            var cap = FindDeep(console, "Button_Car" + model);
            var r = cap.GetComponent<Renderer>();
            SetAll(r, off);
            var hit = new GameObject("Hit_Car" + (i + 1)).transform;
            hit.SetParent(console, false);
            hit.position = r.bounds.center;
            var box = hit.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(0.15f, 0.08f, 0.15f);
            hit.gameObject.AddComponent<XRSimpleInteractable>();
            hits[i] = hit.GetComponent<XRSimpleInteractable>();
            caps[i] = cap;
            lamps[i] = r;

            var empty = FindDeep(console, "Label_Car" + model);
            var tmp = new GameObject("Label", typeof(TMPro.TextMeshPro)).GetComponent<TMPro.TextMeshPro>();
            tmp.transform.SetParent(console, false);            // not the FBX empty (it carries an import scale / rotation)
            tmp.transform.SetPositionAndRotation((empty != null ? empty.position : console.position) + front * 0.004f, Quaternion.LookRotation(-front));
            tmp.text = "BOX CAR " + (i + 1);
            tmp.fontStyle = TMPro.FontStyles.Bold;
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            tmp.enableWordWrapping = false;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.15f;
            tmp.fontSizeMax = 0.42f;
            tmp.rectTransform.sizeDelta = new Vector2(0.2f, 0.07f);
            tmp.color = new Color(0.45f, 0.45f, 0.48f);
            labels[i] = tmp;
        }

        var pc = go.AddComponent<PitConsole>();
        RaceBuilder.Set(pc, ("engineer", engineer), ("lampOff", off), ("lampOffer", amber), ("lampBoxing", green));
        RaceBuilder.SetArray(pc, "buttons", hits);
        RaceBuilder.SetArray(pc, "caps", caps);
        RaceBuilder.SetArray(pc, "lamps", lamps);
        RaceBuilder.SetArray(pc, "labels", labels);
    }

    // A small beacon: dark base + lamp dome (cylinders), base on `bottom`.
    static Renderer Beacon(string name, Transform parent, Vector3 bottom, Material lamp)
    {
        var root = RaceBuilder.Group(name, parent);
        root.position = bottom;
        var dark = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PitStop/M_ButtonBase.mat");
        var bBase = Cyl("Base", root, 0.015f, 0.15f, 0.03f, dark);
        bBase.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var dome = Cyl("Lamp", root, 0.03f + 0.045f, 0.1f, 0.09f, lamp);
        dome.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return dome;
    }

    static Renderer Cyl(string name, Transform parent, float y, float diameter, float height, Material mat)
    {
        var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        c.name = name;
        Object.DestroyImmediate(c.GetComponent<Collider>());
        c.transform.SetParent(parent, false);
        c.transform.localPosition = new Vector3(0, y, 0);
        c.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
        var r = c.GetComponent<Renderer>();
        if (mat != null) r.sharedMaterial = mat;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
        return r;
    }

    static Material Lamp(string name) => AssetDatabase.LoadAssetAtPath<Material>(LampMats + name + ".mat");

    static void SetAll(Renderer r, Material m)
    {
        if (r == null) return;
        var mats = r.sharedMaterials;
        for (int k = 0; k < mats.Length; k++) mats[k] = m;
        r.sharedMaterials = mats;
    }

    static Bounds Bounds(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>();
        var b = rs.Length > 0 ? rs[0].bounds : new Bounds(t.position, Vector3.zero);
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    public static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t)
        {
            var f = FindDeep(c, name);
            if (f != null) return f;
        }
        return null;
    }
}
