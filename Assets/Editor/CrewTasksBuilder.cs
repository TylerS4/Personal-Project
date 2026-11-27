using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

/// <summary>
/// Crew tasks scene pieces (roadmap prompt 10; called by PitStopGreyboxBuilder):
/// - BuildTasks: CrewTasks on SYSTEMS (made early: the debug panel binds to it).
/// - AddFlapAdjusters: on a front wing prefab (High / Low): a knob on each endplate's outer face (FlapAdjuster, +Y =
///   outward) with a small setting indicator beside it, and WingFlap on the wing.
/// - MakePushable: the used-tyre cart moves under INTERACTABLES, gets a Rigidbody (no Y motion, no tipping), a low body
///   collider under the wheel slots and a handle grab volume (GrabZone layer); the jacks' floor constraint pushes it.
/// - Build: the flap wrench on a holder behind the gun hook (socket, Wrench layer), debris prefabs + inlet anchors +
///   SidepodDebris on both cars, a debris bin by the rack, the used-tyre return bay on the garage's -X wall; and the
///   references of the director, pit board, radio and debug panel.
/// </summary>
public static class CrewTasksBuilder
{
    const string Props = "Assets/Models/PitProps/";
    public const int WrenchLayerIndex = 6;
    public const string WrenchLayerName = "Wrench";
    const string GrabZoneLayerName = "GrabZone";

    // Flap adjuster on the endplate's outer face, high at the back where the plate is tallest (wing-local).
    static readonly Vector3 AdjusterLocal = new Vector3(0.975f, 0.12f, -0.22f);
    // Sidepod inlet centres (chassis-local, from the Blender script: x +-0.45, z 0.37, front face y -0.42).
    static readonly Vector3 InletLocal = new Vector3(0.45f, 0.37f, 0.39f);
    public static readonly Vector3 BayPosition = new Vector3(-5.38f, 0f, -5.85f);   // along the -X wall, open side +X
    public static readonly Vector3 BinPosition = new Vector3(-1.45f, 0f, -3.35f);
    public static readonly Vector3 WrenchPosition = new Vector3(1.25f, 1.02f, -3.47f);

    public static CrewTasks BuildTasks(Transform systems, PitBox box, PitStrategy strategy)
    {
        var tasks = new GameObject("CrewTasks").AddComponent<CrewTasks>();
        tasks.transform.SetParent(systems, false);
        RaceBuilder.Set(tasks, ("box", box), ("strategy", strategy));
        return tasks;
    }

    // ---------------------------------------------------------------- wing adjusters (prefab build time)

    public static void AddFlapAdjusters(GameObject wing)
    {
        var flap = wing.AddComponent<WingFlap>();
        var knobMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/F1Car/Materials/F1_Lamp_Off.mat");
        var indicators = new Object[2];
        int k = 0;
        foreach (float side in new[] { -1f, 1f })
        {
            var a = new GameObject(side < 0 ? "FlapAdjuster_L" : "FlapAdjuster_R").transform;
            a.SetParent(wing.transform, false);
            a.localPosition = new Vector3(side * AdjusterLocal.x, AdjusterLocal.y, AdjusterLocal.z);
            a.localRotation = Quaternion.FromToRotation(Vector3.up, Vector3.right * side);   // +Y = outward
            var knob = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            knob.name = "Knob";
            Object.DestroyImmediate(knob.GetComponent<Collider>());
            knob.transform.SetParent(a, false);
            knob.transform.localPosition = new Vector3(0, 0.008f, 0);
            knob.transform.localScale = new Vector3(0.035f, 0.008f, 0.035f);
            var r = knob.GetComponent<Renderer>();
            r.sharedMaterial = knobMat != null ? knobMat : r.sharedMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var adj = a.gameObject.AddComponent<FlapAdjuster>();
            RaceBuilder.Set(adj, ("wing", flap), ("knob", r));

            // Indicator just ahead of the knob on the same face, readable from outside.
            var tmp = new GameObject("Indicator", typeof(TMPro.TextMeshPro)).GetComponent<TMPro.TextMeshPro>();
            tmp.transform.SetParent(wing.transform, false);
            tmp.transform.localPosition = new Vector3(side * (AdjusterLocal.x + 0.001f), AdjusterLocal.y, AdjusterLocal.z + 0.075f);
            tmp.transform.localRotation = Quaternion.LookRotation(Vector3.right * -side);  // faces outward
            tmp.rectTransform.sizeDelta = new Vector2(0.08f, 0.05f);
            tmp.fontSize = 0.35f;
            tmp.fontStyle = TMPro.FontStyles.Bold;
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            tmp.enableWordWrapping = false;
            tmp.text = "0";
            tmp.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            indicators[k++] = tmp;
        }
        RaceBuilder.SetArray(flap, "indicators", indicators);
    }

    // ---------------------------------------------------------------- pushable cart

    public static void MakePushable(Transform cart, Transform interactables)
    {
        cart.SetParent(interactables, true);
        foreach (var t in cart.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
        foreach (var r in cart.GetComponentsInChildren<Renderer>(true))
        {
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        // Low body under the wheel slots (wheels sit from y ~0.17), so socketed wheels never touch it.
        Transform grip = null;
        foreach (Transform c in cart) if (c.name.StartsWith("Handle_Grip")) grip = c;
        var body = cart.gameObject.AddComponent<BoxCollider>();
        Vector3 a = cart.InverseTransformPoint(new Vector3(-4.6f, 0.01f, -3.5f)), b = cart.InverseTransformPoint(new Vector3(-2.62f, 0.16f, -2.7f));
        body.center = (a + b) * 0.5f;
        body.size = new Vector3(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y), Mathf.Abs(a.z - b.z));

        var rb = cart.gameObject.AddComponent<Rigidbody>();
        rb.mass = 40f;
        rb.useGravity = false;                             // stays on the floor: no Y motion at all
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ | RigidbodyConstraints.FreezePositionY;
        rb.linearDamping = 3f;
        rb.angularDamping = 3f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.automaticInertiaTensor = false;
        rb.inertiaTensorRotation = Quaternion.identity;
        rb.inertiaTensor = new Vector3(15f, 15f, 15f);

        var attach = new GameObject("GrabAttach").transform;
        attach.SetParent(cart, false);
        attach.position = grip != null ? grip.position : cart.position + Vector3.up * 0.95f;
        attach.rotation = cart.rotation;
        var zoneT = new GameObject("HandleGrabZone").transform;
        zoneT.SetParent(cart, false);
        zoneT.position = attach.position;
        zoneT.gameObject.layer = LayerMask.NameToLayer(GrabZoneLayerName);
        var zone = zoneT.gameObject.AddComponent<BoxCollider>();
        zone.size = new Vector3(0.22f, 0.25f, 0.85f);

        var grab = cart.gameObject.AddComponent<XRGrabInteractable>();
        grab.interactionLayers = InteractionLayerMask.GetMask("Default");
        grab.attachTransform = attach;
        grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
        grab.throwOnDetach = false;
        grab.colliders.Add(zone);
        var floor = cart.gameObject.AddComponent<JackFloorConstraint>();
        RaceBuilder.Set(floor, ("handleGrip", attach));
        RaceBuilder.SetArray(grab, "m_StartingSingleGrabTransformers", floor);
    }

    // ---------------------------------------------------------------- the rest

    public static void Build(Transform systems, Transform interactables, Transform equipment, Transform gunHook,
                             PitBox box, CrewTasks tasks, RaceDirector director, RaceRadio radio, UsedTireCart cart)
    {
        BuildWrench(interactables, gunHook);
        var debrisPrefabs = BuildDebrisPrefabs();
        foreach (var car in box.Cars) AddDebris(car, debrisPrefabs, interactables);
        BuildBin(interactables);
        BuildBay(interactables, cart);                     // not under PitEquipment: its mesh isn't readable for the merge

        RaceBuilder.Set(director, ("tasks", tasks));
        RaceBuilder.Set(radio, ("tasks", tasks));
        var board = Object.FindFirstObjectByType<PitBoardCalls>();
        if (board != null) RaceBuilder.Set(board, ("box", box), ("tasks", tasks));
    }

    static void BuildWrench(Transform interactables, Transform gunHook)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Props + "FlapWrench.fbx");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, interactables);
        go.name = "FlapWrench";
        var wrench = go.transform;
        var tip = SafetyCarBuilder.FindDeep(wrench, "Tip");
        Vector3 tipLocal = wrench.InverseTransformPoint(tip.position);

        // Hangs tip down by its T-handle on two pegs behind the gun hook post, handle along X.
        Quaternion q = Quaternion.FromToRotation(tipLocal.normalized, Vector3.down);
        Vector3 bar = Vector3.ProjectOnPlane(q * Vector3.right, Vector3.up);
        q = Quaternion.FromToRotation(bar.normalized, Vector3.right) * q;
        wrench.SetPositionAndRotation(WrenchPosition, q);
        foreach (var r in go.GetComponentsInChildren<Renderer>()) r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;

        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.6f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        var handle = go.AddComponent<CapsuleCollider>();
        handle.direction = 0;                              // model X = the T-bar
        handle.radius = 0.02f;
        handle.height = 0.17f;
        var shaftT = new GameObject("Shaft").transform;
        shaftT.SetParent(wrench, false);
        shaftT.localPosition = tipLocal * 0.5f;
        shaftT.localRotation = Quaternion.LookRotation(tipLocal);
        var shaft = shaftT.gameObject.AddComponent<CapsuleCollider>();
        shaft.direction = 2;
        shaft.radius = 0.012f;
        shaft.height = tipLocal.magnitude;

        var grab = go.AddComponent<XRGrabInteractable>();
        grab.interactionLayers = InteractionLayerMask.GetMask("Default", WrenchLayerName);
        grab.useDynamicAttach = true;                      // held where it's grabbed (T-handle or shaft)
        grab.matchAttachPosition = true;
        grab.matchAttachRotation = true;
        grab.throwOnDetach = false;
        grab.colliders.Add(handle);
        grab.colliders.Add(shaft);

        var src = PitAudioSetup.AddSource(go, "SFX", 0.3f, 8f);
        var fw = go.AddComponent<FlapWrench>();
        RaceBuilder.Set(fw, ("tip", tip), ("audioSource", src), ("click", PitAudioSetup.Clip("click_002.ogg")));

        // Holder: two pegs off the gun hook post (+ a short bar back to it) and a socket at the hanging pose.
        var dark = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PitStop/M_Grandstand.mat");
        var holder = RaceBuilder.Group("WrenchHolder", gunHook);
        foreach (float dx in new[] { -0.045f, 0.045f })
            Peg(holder, new Vector3(WrenchPosition.x + dx, WrenchPosition.y - 0.03f, -3.41f), new Vector3(0.015f, 0.015f, 0.14f), dark);
        Peg(holder, new Vector3(WrenchPosition.x, WrenchPosition.y - 0.03f, -3.355f), new Vector3(0.11f, 0.02f, 0.02f), dark);
        var socketT = RaceBuilder.Group("WrenchSocket", holder);
        socketT.SetPositionAndRotation(wrench.position, wrench.rotation);
        var attach = RaceBuilder.Group("Attach", socketT);
        var trigger = socketT.gameObject.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.center = tipLocal * 0.4f;
        trigger.radius = 0.1f;
        var socket = socketT.gameObject.AddComponent<XRSocketInteractor>();
        socket.attachTransform = attach;
        socket.interactionLayers = InteractionLayerMask.GetMask(WrenchLayerName);
        RaceBuilder.Set(socket, ("m_StartingSelectedInteractable", grab));
    }

    static void Peg(Transform parent, Vector3 pos, Vector3 size, Material mat)
    {
        var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
        p.name = "Peg";
        Object.DestroyImmediate(p.GetComponent<Collider>());
        p.transform.SetParent(parent, false);
        p.transform.position = pos;
        p.transform.localScale = size;
        if (mat != null) p.GetComponent<Renderer>().sharedMaterial = mat;
    }

    static GameObject[] BuildDebrisPrefabs()
    {
        string[] names = { "Debris_Paper", "Debris_Rubber", "Debris_TearOff" };
        var prefabs = new GameObject[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Props + names[i] + ".fbx"));
            go.name = names[i];
            var bounds = go.GetComponent<Renderer>().bounds;
            var col = go.AddComponent<BoxCollider>();
            col.center = go.transform.InverseTransformPoint(bounds.center);
            Vector3 s = go.transform.InverseTransformVector(bounds.size);
            col.size = new Vector3(Mathf.Max(0.03f, Mathf.Abs(s.x)), Mathf.Max(0.03f, Mathf.Abs(s.y)), Mathf.Max(0.03f, Mathf.Abs(s.z)));
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.08f;
            rb.isKinematic = true;
            rb.useGravity = false;
            var grab = go.AddComponent<XRGrabInteractable>();
            grab.interactionLayers = InteractionLayerMask.GetMask("Default");
            grab.useDynamicAttach = true;
            grab.retainTransformParent = false;             // let go = loose in the world, not back in the inlet
            go.AddComponent<DebrisPiece>();
            var r = go.GetComponent<Renderer>();
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
            prefabs[i] = PrefabUtility.SaveAsPrefabAsset(go, "Assets/Prefabs/" + names[i] + ".prefab");
            Object.DestroyImmediate(go);
        }
        return prefabs;
    }

    static void AddDebris(PitCarController car, GameObject[] prefabs, Transform interactables)
    {
        var chassis = car.transform.Find("F1_Chassis");
        var inlets = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            // Car's left = chassis -X (the car faces +Z in its own space).
            var t = RaceBuilder.Group(i == 0 ? "Inlet_L" : "Inlet_R", chassis);
            t.localPosition = new Vector3((i == 0 ? -1f : 1f) * InletLocal.x, InletLocal.y, InletLocal.z);
            t.localRotation = Quaternion.identity;
            inlets[i] = t;
        }
        var debris = car.gameObject.AddComponent<SidepodDebris>();
        RaceBuilder.Set(debris, ("looseParent", interactables));
        RaceBuilder.SetArray(debris, "inlets", inlets);
        RaceBuilder.SetArray(debris, "prefabs", prefabs);
        RaceBuilder.Set(car, ("debris", debris));
    }

    static void BuildBin(Transform interactables)
    {
        var root = RaceBuilder.Group("DebrisBin", interactables);
        root.position = BinPosition;
        var dark = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PitStop/M_ButtonBase.mat");
        var grey = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PitStop/M_ButtonGrey.mat");
        var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        body.name = "Body";
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.transform.SetParent(root, false);
        body.transform.localPosition = new Vector3(0, 0.225f, 0);
        body.transform.localScale = new Vector3(0.36f, 0.225f, 0.36f);
        body.GetComponent<Renderer>().sharedMaterial = grey;
        var hole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        hole.name = "Opening";
        Object.DestroyImmediate(hole.GetComponent<Collider>());
        hole.transform.SetParent(root, false);
        hole.transform.localPosition = new Vector3(0, 0.451f, 0);
        hole.transform.localScale = new Vector3(0.3f, 0.002f, 0.3f);
        hole.GetComponent<Renderer>().sharedMaterial = dark;
        foreach (var r in root.GetComponentsInChildren<Renderer>()) r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
        var solid = root.gameObject.AddComponent<CapsuleCollider>();     // wheels / the cart don't go through it
        solid.center = new Vector3(0, 0.2f, 0);
        solid.radius = 0.18f;
        solid.height = 0.4f;

        var zone = RaceBuilder.Group("Zone", root);
        zone.localPosition = new Vector3(0, 0.55f, 0);
        var trigger = zone.gameObject.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(0.34f, 0.3f, 0.34f);
        var bin = zone.gameObject.AddComponent<DebrisBin>();
        var src = PitAudioSetup.AddSource(zone.gameObject, "SFX", 0.5f, 10f);
        RaceBuilder.Set(bin, ("audioSource", src), ("drop", PitAudioSetup.Clip("impactMetal_light_002.ogg")));

        var label = new GameObject("Label", typeof(TMPro.TextMeshPro)).GetComponent<TMPro.TextMeshPro>();
        label.transform.SetParent(root, false);
        label.transform.localPosition = new Vector3(0, 0.3f, 0.183f);
        label.transform.localRotation = Quaternion.LookRotation(Vector3.back);
        label.rectTransform.sizeDelta = new Vector2(0.3f, 0.08f);
        label.fontSize = 0.45f;
        label.fontStyle = TMPro.FontStyles.Bold;
        label.alignment = TMPro.TextAlignmentOptions.Center;
        label.text = "DEBRIS";
    }

    static void BuildBay(Transform parent, UsedTireCart cart)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Props + "UsedTyreBay.fbx");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        go.name = "UsedTyreBay";
        go.transform.SetPositionAndRotation(BayPosition, Quaternion.Euler(0, 90, 0));   // open side (model +Z) faces +X
        var bay = go.transform;
        // Probe-lit (the model has no lightmap UVs).
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
        var back = go.AddComponent<BoxCollider>();                                     // back board
        back.center = new Vector3(0, 0.55f, -0.48f);
        back.size = new Vector3(2.2f, 1.1f, 0.04f);

        var zoneT = RaceBuilder.Group("ReturnZoneTrigger", bay);
        var returnZone = SafetyCarBuilder.FindDeep(bay, "ReturnZone");
        zoneT.position = returnZone != null ? returnZone.position : bay.position + Vector3.up * 0.4f;
        zoneT.rotation = bay.rotation;
        var zone = zoneT.gameObject.AddComponent<BoxCollider>();
        zone.isTrigger = true;
        zone.size = new Vector3(2.1f, 0.8f, 0.9f);
        var src = PitAudioSetup.AddSource(zoneT.gameObject, "SFX", 1f, 15f);
        var bayScript = zoneT.gameObject.AddComponent<UsedTyreBay>();
        RaceBuilder.Set(bayScript, ("zone", zone), ("cart", cart), ("audioSource", src), ("thud", PitAudioSetup.Clip("impactSoft_heavy_001.ogg")));

        var labelEmpty = SafetyCarBuilder.FindDeep(bay, "Label");
        var label = new GameObject("LabelText", typeof(TMPro.TextMeshPro)).GetComponent<TMPro.TextMeshPro>();
        label.transform.SetParent(bay, false);
        Vector3 front = bay.forward;                                                   // open side
        label.transform.SetPositionAndRotation((labelEmpty != null ? labelEmpty.position : bay.position + Vector3.up * 0.86f) + front * 0.01f,
                                               Quaternion.LookRotation(-front));
        label.rectTransform.sizeDelta = new Vector2(1.25f, 0.24f);
        label.fontSize = 1.4f;
        label.fontStyle = TMPro.FontStyles.Bold;
        label.alignment = TMPro.TextAlignmentOptions.Center;
        label.color = new Color(0.08f, 0.08f, 0.08f);
        label.text = "USED TYRES";
    }
}
