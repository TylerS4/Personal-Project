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
    const int WheelLayerIndex = 1;          // interaction layer slot used for "Wheel"
    const string WheelLayerName = "Wheel";

    const float WheelDiameter = 0.66f;
    const float WheelWidth = 0.35f;

    [MenuItem("Tools/Pit Stop/Build Greybox Scene")]
    public static void Build()
    {
        EnsureWheelInteractionLayer();

        // Materials
        var matFloor  = GetOrCreateMaterial("M_Floor",   new Color(0.55f, 0.55f, 0.55f));
        var matPitBox = GetOrCreateMaterial("M_PitBox",  new Color(0.25f, 0.25f, 0.25f));
        var matWall   = GetOrCreateMaterial("M_Wall",    new Color(0.70f, 0.70f, 0.70f));
        var matCar    = GetOrCreateMaterial("M_CarBody", new Color(0.75f, 0.08f, 0.08f));
        var matTire   = GetOrCreateMaterial("M_Tire",    new Color(0.10f, 0.10f, 0.10f));
        var matHub    = GetOrCreateMaterial("M_Hub",     new Color(0.85f, 0.85f, 0.85f));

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

        // ---------- Environment: pit equipment (tire rack next to the pit box, waist height) ----------
        var equipment = Group("PitEquipment", environment);
        var rack = Group("TireRack", equipment);
        rack.position = new Vector3(5, 0, 2.5f);
        Box("Shelf",   rack, new Vector3(0, 0.8f, 0), new Vector3(1.2f, 0.05f, 0.9f), matWall);
        Box("Leg_L",   rack, new Vector3(-0.55f, 0.4f, 0), new Vector3(0.08f, 0.8f, 0.9f), matWall);
        Box("Leg_R",   rack, new Vector3( 0.55f, 0.4f, 0), new Vector3(0.08f, 0.8f, 0.9f), matWall);

        // The environment never moves, so mark it static (helps batching/lighting on Quest).
        foreach (var t in environment.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, (StaticEditorFlags)~0);

        // ---------- Car (faces +X, so its left side is +Z). RaceCar root is what will drive in/out later. ----------
        var car = Group("RaceCar", cars);
        Box("Body", car, new Vector3(0, 0.7f, 0), new Vector3(4.5f, 1, 2), matCar);

        var carWheels = Group("Wheels", car);
        float r = WheelDiameter / 2f;
        StaticWheel("Wheel_FR", carWheels, new Vector3( 1.6f, r, -1.2f), matTire);
        StaticWheel("Wheel_RL", carWheels, new Vector3(-1.6f, r,  1.2f), matTire);
        StaticWheel("Wheel_RR", carWheels, new Vector3(-1.6f, r, -1.2f), matTire);

        // Empty front-left hub with the socket.
        var hub = Group("FrontLeftHub", carWheels);
        hub.localPosition = new Vector3(1.6f, r, 1.05f);

        var hubMesh = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        hubMesh.name = "HubMesh";
        hubMesh.transform.SetParent(hub, false);
        hubMesh.transform.localRotation = Quaternion.Euler(90, 0, 0); // cylinder Y axis -> axle (Z)
        hubMesh.transform.localScale = new Vector3(0.2f, 0.05f, 0.2f);
        hubMesh.GetComponent<Renderer>().sharedMaterial = matHub;
        Object.DestroyImmediate(hubMesh.GetComponent<Collider>());

        // Attach point = where the wheel centre sits (same spot as the other wheels), axle along Z.
        var attach = Group("WheelAttach", hub);
        attach.localPosition = new Vector3(0, 0, 0.15f);

        var socketTrigger = hub.gameObject.AddComponent<SphereCollider>();
        socketTrigger.isTrigger = true;
        socketTrigger.center = attach.localPosition;
        socketTrigger.radius = 0.35f;

        var socket = hub.gameObject.AddComponent<XRSocketInteractor>();
        socket.attachTransform = attach;
        socket.interactionLayers = InteractionLayerMask.GetMask(WheelLayerName); // only wheels fit

        // ---------- Interactables: grabbable spare wheel ----------
        // Root pivot = wheel centre, axle along local Z (same as the socket attach), so it lines up on the hub.
        var newWheel = Group("NewWheel", interactables).gameObject;
        var tire = WheelMesh("TireMesh", newWheel.transform, Vector3.zero, matTire);
        var mc = tire.AddComponent<MeshCollider>();
        mc.convex = true;

        // Lying flat on the rack shelf (axle pointing up).
        newWheel.transform.position = rack.position + new Vector3(0, 0.825f + WheelWidth / 2f + 0.01f, 0);
        newWheel.transform.rotation = Quaternion.Euler(90, 0, 0);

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
        rig.transform.position = new Vector3(1.6f, 0, 4.2f);   // ~3 m from the empty hub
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

    // Cylinder primitive turned so its axle is along the parent's Z axis. No collider.
    static GameObject WheelMesh(string name, Transform parent, Vector3 localPos, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(90, 0, 0);
        go.transform.localScale = new Vector3(WheelDiameter, WheelWidth / 2f, WheelDiameter); // cylinder is 2 units tall
        go.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static void StaticWheel(string name, Transform car, Vector3 localPos, Material mat)
    {
        var w = WheelMesh(name, car, localPos, mat);
        w.AddComponent<MeshCollider>().convex = true;
    }

    static void AddSceneToBuildSettings(string path)
    {
        var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (scenes.Exists(s => s.path == path)) return;
        scenes.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
