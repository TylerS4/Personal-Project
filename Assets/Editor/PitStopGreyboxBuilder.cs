using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

/// <summary>
/// Builds the Lab 1 greybox scene (Assets/Scenes/PitStop_Greybox.unity).
/// Menu: Tools > Pit Stop > Build Greybox Scene. Re-running overwrites the scene.
/// Layout (1 unit = 1 m): pit lane runs along X, car faces +X, garage is at -Z, pit wall at +Z.
/// Hierarchy: "--- SYSTEMS / LIGHTING / PLAYER / ENVIRONMENT / CARS / INTERACTABLES ---" organizers at the origin.
/// </summary>
public static class PitStopGreyboxBuilder
{
    const string ScenePath = "Assets/Scenes/PitStop_Greybox.unity";
    const string MaterialFolder = "Assets/Materials/PitStop";
    const string XROriginPrefab = "Assets/Samples/XR Interaction Toolkit/3.1.3/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
    const string F1CarPrefab = "Assets/Prefabs/F1Car.prefab";              // made by Tools > Pit Stop > Set Up F1 Car
    const string WheelModel  = "Assets/Models/F1Car/F1_Wheel_Front.fbx";   // pivot = wheel centre, axle = local X
    const string RackModel   = "Assets/Models/PitProps/TireRack.fbx";      // length along X, Slot_* = wheel centres
    const int WheelLayerIndex = 1;          // interaction layer slot used for "Wheel"
    const string WheelLayerName = "Wheel";

    [MenuItem("Tools/Pit Stop/Build Greybox Scene")]
    public static void Build()
    {
        EnsureWheelInteractionLayer();

        // Materials
        var matFloor  = GetOrCreateMaterial("M_Floor",   new Color(0.55f, 0.55f, 0.55f));
        var matPitBox = GetOrCreateMaterial("M_PitBox",  new Color(0.25f, 0.25f, 0.25f));
        var matWall   = GetOrCreateMaterial("M_Wall",    new Color(0.70f, 0.70f, 0.70f));

        // Fresh scene with the default directional light; the XR Origin brings its own camera.
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var defaultCam = GameObject.Find("Main Camera");
        if (defaultCam != null) Object.DestroyImmediate(defaultCam);

        // ---------- Hierarchy organizers (empty, identity transforms; creation order = Hierarchy order) ----------
        var systems       = Group("--- SYSTEMS ---");
        var lighting      = Group("--- LIGHTING ---");
        var player        = Group("--- PLAYER ---");
        var environment   = Group("--- ENVIRONMENT ---");
        var cars          = Group("--- CARS ---");
        var interactables = Group("--- INTERACTABLES ---");

        new GameObject("XR Interaction Manager", typeof(XRInteractionManager)).transform.SetParent(systems, false);
        var sun = GameObject.Find("Directional Light");
        if (sun != null) sun.transform.SetParent(lighting, true);

        // ---------- Environment: pit lane ----------
        var lane = Group("PitLane", environment);

        // One floor collider covers the whole lane (garage included), so the whole floor is teleportable.
        var floor = Box("Floor", lane, new Vector3(0, -0.05f, 0), new Vector3(30, 0.1f, 12), matFloor);
        var tpArea = floor.AddComponent<TeleportationArea>();
        tpArea.interactionLayers = InteractionLayerMask.GetMask("Teleport");
        tpArea.colliders.Add(floor.GetComponent<Collider>());

        // Pit box marking: thin dark rectangle, no collider so teleport rays hit the floor.
        var pitBox = Box("PitBoxMarking", lane, new Vector3(0, 0.005f, 0), new Vector3(7, 0.01f, 4), matPitBox);
        Object.DestroyImmediate(pitBox.GetComponent<Collider>());

        // Low barriers: pit wall along the track side (+Z), barriers either side of the garage (-Z).
        var barriers = Group("Barriers", lane);
        Box("PitWall", barriers, new Vector3(0, 0.5f, 6.15f), new Vector3(30, 1, 0.3f), matWall);
        Box("Barrier_Left",  barriers, new Vector3(-9.5f, 0.5f, -6.15f), new Vector3(11, 1, 0.3f), matWall);
        Box("Barrier_Right", barriers, new Vector3( 9.5f, 0.5f, -6.15f), new Vector3(11, 1, 0.3f), matWall);

        // ---------- Environment: garage (behind the pit box, no roof) ----------
        var garage = Group("Garage", environment);
        Box("BackWall",  garage, new Vector3(0, 1.5f, -6.15f), new Vector3(8.3f, 3, 0.3f), matWall);
        Box("SideWall_L", garage, new Vector3(-4, 1.5f, -4.25f), new Vector3(0.3f, 3, 3.5f), matWall);
        Box("SideWall_R", garage, new Vector3( 4, 1.5f, -4.25f), new Vector3(0.3f, 3, 3.5f), matWall);

        // ---------- Environment: pit equipment (tire rack next to the pit box, length along the lane) ----------
        var equipment = Group("PitEquipment", environment);
        var rack = Spawn(RackModel, equipment, new Vector3(5, 0, 2.5f), Quaternion.identity, "TireRack");

        // Simple shelf colliders (rack-local, measured from the model): shelf tops at y 0.13 and 0.96,
        // plus the two cradle rails (z = +-0.13) that stop an upright wheel rolling off.
        foreach (float shelfTop in new[] { 0.13f, 0.96f })
        {
            AddBox(rack, new Vector3(0, shelfTop - 0.02f, 0), new Vector3(2.0f, 0.04f, 0.58f));
            AddBox(rack, new Vector3(0, shelfTop + 0.025f,  0.13f), new Vector3(2.0f, 0.05f, 0.03f));
            AddBox(rack, new Vector3(0, shelfTop + 0.025f, -0.13f), new Vector3(2.0f, 0.05f, 0.03f));
        }

        // The environment never moves, so mark it static (helps batching/lighting on Quest).
        foreach (var t in environment.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, (StaticEditorFlags)~0);

        // ---------- Car: F1Car prefab. Model faces +Z, lane faces +X, so turn it 90 deg (its left side ends up at +Z).
        // F1Car root is what will drive in/out later (no Rigidbody yet, it will be moved by script).
        var car = Spawn(F1CarPrefab, cars, Vector3.zero, Quaternion.Euler(0, 90, 0), "F1Car");
        var chassis = car.Find("F1_Chassis");
        var hub = chassis.Find("Hub_FL");

        // Front-left wheel off: the empty hub is the socket target. The other three wheels stay.
        Object.DestroyImmediate(hub.Find("Wheel_FL").gameObject);

        // A few chassis-local box colliders (measured from the model), not mesh colliders.
        AddBox(chassis, new Vector3(0, 0.50f, -0.65f), new Vector3(0.60f, 0.92f, 3.0f));    // tub + engine cover
        AddBox(chassis, new Vector3(-0.52f, 0.28f, -0.30f), new Vector3(0.48f, 0.50f, 1.8f)); // left sidepod
        AddBox(chassis, new Vector3( 0.52f, 0.28f, -0.30f), new Vector3(0.48f, 0.50f, 1.8f)); // right sidepod
        AddBox(chassis, new Vector3(0, 0.42f, 1.75f), new Vector3(0.46f, 0.50f, 1.9f));       // nose

        // Attach point = hub centre with identity rotation, so the wheel sits exactly where Wheel_FL was.
        var attach = Group("WheelAttach", hub);

        var socketTrigger = hub.gameObject.AddComponent<SphereCollider>();
        socketTrigger.isTrigger = true;
        socketTrigger.radius = 0.35f;

        var socket = hub.gameObject.AddComponent<XRSocketInteractor>();
        socket.attachTransform = attach;
        socket.interactionLayers = InteractionLayerMask.GetMask(WheelLayerName); // only wheels fit

        // ---------- Interactables: grabbable spare wheel ----------
        // Upright in the rack's top slot, axle along the rack's length (same as the model's slots).
        var slot = rack.Find("Slot_Top_0");
        var newWheel = Spawn(WheelModel, interactables, slot.position, slot.rotation, "NewWheel").gameObject;
        var mc = newWheel.AddComponent<MeshCollider>();   // convex hull of the tyre (0.72 m across, 0.32 m wide)
        mc.convex = true;

        var rb = newWheel.AddComponent<Rigidbody>();
        rb.mass = 10f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        var grab = newWheel.AddComponent<XRGrabInteractable>();
        grab.interactionLayers = InteractionLayerMask.GetMask("Default", WheelLayerName); // hands use Default, socket uses Wheel
        grab.useDynamicAttach = true;   // keep the wheel in the orientation you grabbed it (sockets still use the pivot)
        grab.matchAttachPosition = true;
        grab.matchAttachRotation = true;
        grab.snapToColliderVolume = true;

        // ---------- Player: XR Origin (left stick = continuous move, right stick = teleport / snap turn) ----------
        var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(XROriginPrefab);
        var rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, player);
        rig.transform.position = new Vector3(1.75f, 0, 4.0f);  // ~3 m from the empty hub
        rig.transform.rotation = Quaternion.Euler(0, 180, 0);    // facing the car (-Z)

        EditorSceneManager.SaveScene(scene, ScenePath);
        AddSceneToBuildSettings(ScenePath);
        Debug.Log("[PitStop] Greybox scene built: " + ScenePath);
    }

    // Names interaction layer slot 1 "Wheel" (same as doing it in Project Settings > XR Interaction Toolkit).
    static void EnsureWheelInteractionLayer()
    {
        var settings = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/XRI/Settings/Resources/InteractionLayerSettings.asset");
        var so = new SerializedObject(settings);
        var names = so.FindProperty("m_LayerNames");
        var slot = names.GetArrayElementAtIndex(WheelLayerIndex);
        if (slot.stringValue != WheelLayerName)
        {
            slot.stringValue = WheelLayerName;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }
    }

    static Material GetOrCreateMaterial(string name, Color color)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Materials", "PitStop");

        string path = $"{MaterialFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Empty GameObject used as a Hierarchy organizer or pivot. Identity local transform.
    static Transform Group(string name, Transform parent = null)
    {
        var t = new GameObject(name).transform;
        if (parent != null) t.SetParent(parent, false);
        return t;
    }

    static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    // Prefab/model instance (stays linked to its asset), placed in world space under a parent.
    static Transform Spawn(string assetPath, Transform parent, Vector3 position, Quaternion rotation, string name)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (asset == null) throw new System.Exception("[PitStop] Missing asset: " + assetPath);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        go.name = name;
        go.transform.SetPositionAndRotation(position, rotation);
        return go.transform;
    }

    static BoxCollider AddBox(Transform t, Vector3 center, Vector3 size)
    {
        var box = t.gameObject.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
        return box;
    }

    static void AddSceneToBuildSettings(string path)
    {
        var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (scenes.Exists(s => s.path == path)) return;
        scenes.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
