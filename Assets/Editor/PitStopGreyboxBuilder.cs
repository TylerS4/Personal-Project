using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

/// <summary>
/// Builds the pit area greybox scene (Assets/Scenes/PitStop_Greybox.unity).
/// Menu: Tools > Pit Stop > Build Greybox Scene. Re-running overwrites the scene.
/// Layout (1 unit = 1 m): pit lane runs along X, car faces +X, garage is at -Z, pit wall at +Z.
/// Zones (z): garages -12..-4, working lane -4..3, fast lane 3..9, pit wall 9.25..9.75,
/// track 10..24, grass 24..27, grandstand from 27. Everything runs x -80..80.
/// Hierarchy: "--- SYSTEMS / LIGHTING / PLAYER / ENVIRONMENT / CARS / INTERACTABLES ---" organizers at the origin.
/// </summary>
public static class PitStopGreyboxBuilder
{
    const string ScenePath = "Assets/Scenes/PitStop_Greybox.unity";
    const string LightingSettingsPath = "Assets/Settings/PitStop_Lighting.lighting";
    const string MaterialFolder = "Assets/Materials/PitStop";
    const string XROriginPrefab = "Assets/Samples/XR Interaction Toolkit/3.1.3/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
    const string AnchorPrefab = "Assets/Samples/XR Interaction Toolkit/3.1.3/Starter Assets/DemoSceneAssets/Prefabs/Teleport/Teleport Anchor.prefab";
    const string VignettePrefab = "Assets/Samples/XR Interaction Toolkit/3.1.3/Starter Assets/TunnelingVignette/TunnelingVignette.prefab";
    const string F1CarPrefab = "Assets/Prefabs/F1Car.prefab";              // made by Tools > Pit Stop > Set Up F1 Car
    const string CarModels   = "Assets/Models/F1Car/";
    const string PropModels  = "Assets/Models/PitProps/";
    const string EnvModels   = "Assets/Models/Environment/";            // garages, walls, stand, grandstands (F1CarSetup)
    const int WheelLayerIndex = 1;          // interaction layer slot used for "Wheel"
    const string WheelLayerName = "Wheel";
    const int JackLayerIndex = 2;           // interaction layer slot used for "Jack"
    const string JackLayerName = "Jack";
    const int GunLayerIndex = 3;            // interaction layer slot used for "Gun" (only the gun hook socket takes it)
    const string GunLayerName = "Gun";
    const int WingLayerIndex = 4;           // interaction layer slot used for "Wing" (front wing mount + stand sockets)
    const string WingLayerName = "Wing";
    const string WingHighPrefab    = "Assets/Prefabs/FrontWing_High.prefab";
    const string WingLowPrefab     = "Assets/Prefabs/FrontWing_Low.prefab";
    const string WingDamagedPrefab = "Assets/Prefabs/FrontWing_Damaged.prefab";
    const int RearWingLayerIndex = 5;       // interaction layer for rear wings (car mount + setup stand): never a front mount
    const string RearWingLayerName = "RearWing";
    const string RearWingHighPrefab = "Assets/Prefabs/RearWing_High.prefab";
    const string RearWingLowPrefab  = "Assets/Prefabs/RearWing_Low.prefab";
    const string WheelFrontPrefab = "Assets/Prefabs/Wheel_Front.prefab";
    const string WheelRearPrefab  = "Assets/Prefabs/Wheel_Rear.prefab";
    static readonly string[] HubNames = { "Hub_FL", "Hub_FR", "Hub_RL", "Hub_RR" };
    // Physics layer for grab-only colliders (big jack handle volume, a holstered gun): the hands' sphere casters see
    // it, physics ignores it, so it never pushes anything.
    const string GrabZoneLayerName = "GrabZone";

    // Garage +X wall screens: inner wall face x 5.88; angled 35 deg toward the opening so they face the box.
    const float ScreenYaw = 35f;
    // Front, near the opening; 5 cm further in than before so its front corner clears the garage art's pilaster
    // (x >= 5.75, z -4.25..-4).
    static readonly Vector3 TvCentre = new Vector3(5.26f, 2.5f, -4.96f);
    static readonly Vector3 ResultsCentre = new Vector3(5.14f, 2.5f, -8.0f);   // further back, clear of the TV from the box

    const float HalfLength = 80f;           // every zone runs x -80..80
    const float GarageWidth = 12f;
    const float ArtLength = 78f;            // modular art (closed garages, pit/track wall) covers x -78..78
    static readonly float[] NeighbourX = { -24f, -12f, 12f, 24f };
    static readonly string[] NeighbourTeams = { "Green", "Red", "Orange", "Yellow" };   // same order as NeighbourX

    // Shared flat materials (created in Build)
    static Material matAsphalt, matTrack, matConcrete, matWhite,
                    matGrandstand, matGrass, matScreen;
    static Material[] matNeighbours;       // one team colour per neighbour garage, same order as NeighbourX

    [MenuItem("Tools/Pit Stop/Build Greybox Scene")]
    public static void Build()
    {
        EnsureInteractionLayer(WheelLayerIndex, WheelLayerName);
        EnsureInteractionLayer(JackLayerIndex, JackLayerName);
        EnsureInteractionLayer(GunLayerIndex, GunLayerName);
        EnsureInteractionLayer(WingLayerIndex, WingLayerName);
        EnsureInteractionLayer(RearWingLayerIndex, RearWingLayerName);
        EnsureInteractionLayer(CrewTasksBuilder.WrenchLayerIndex, CrewTasksBuilder.WrenchLayerName);
        CreateMaterials();
        EnsureGrabZoneLayer();
        PitAudioSetup.ApplyImportSettings();   // Quest import settings for Assets/Audio
        PitAudioSetup.EnsureMixer();           // Assets/Audio/PitStop.mixer: Master > SFX, Car, Ambience
        PitAudioSetup.EnsureExposedVolumes();  // MasterVolume / SFXVolume / CarVolume / AmbienceVolume for the Options menu

        // Wheel prefabs (front/rear) from the FBX models.
        var wheelFront = BuildWheelPrefab("F1_Wheel_Front", WheelFrontPrefab, WheelInfo.WheelSize.Front, 10f);
        var wheelRear  = BuildWheelPrefab("F1_Wheel_Rear",  WheelRearPrefab,  WheelInfo.WheelSize.Rear,  12f);
        var wingHigh    = BuildWingPrefab("F1_FrontWing_High",    WingHighPrefab,    WingInfo.Level.High);
        BuildWingPrefab("F1_FrontWing_Low", WingLowPrefab, WingInfo.Level.Low);
        var wingDamaged = BuildWingPrefab("F1_FrontWing_Damaged", WingDamagedPrefab, WingInfo.Level.Damaged);
        var rearHigh = BuildRearWingPrefab("F1_RearWing_High", RearWingHighPrefab, WingInfo.Level.High);
        var rearLow  = BuildRearWingPrefab("F1_RearWing_Low",  RearWingLowPrefab,  WingInfo.Level.Low);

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

        var manager = new GameObject("XR Interaction Manager", typeof(XRInteractionManager));
        manager.transform.SetParent(systems, false);
        // Which platform this scene is built and baked for (PC VR or the Quest fallback; see BuildPlatform), and physics
        // at the headset's refresh rate.
        BuildPlatform.AddMarker(systems);
        new GameObject("XRRefreshRate", typeof(XRRefreshRate)).transform.SetParent(systems, false);
        var sun = GameObject.Find("Directional Light");
        if (sun != null)
        {
            sun.transform.SetParent(lighting, true);
            var sunLight = sun.GetComponent<Light>();
            sunLight.shadows = LightShadows.Hard;   // the only realtime light; soft shadows cost more on Quest
            // Mixed + Subtractive (LightingSettings below): static scenery gets baked direct light + shadows, the car
            // and the props you pick up get realtime light and cast realtime shadows onto the baked ground.
            sunLight.lightmapBakeType = LightmapBakeType.Mixed;
        }
        // Colour a realtime shadow darkens the baked ground to; picked to match the baked shadows (sky bounce).
        RenderSettings.subtractiveShadowColor = new Color(0.45f, 0.49f, 0.58f);
        SetupLightingSettings();
        // Ambient: a three-colour gradient instead of the skybox, baked into the lightmaps and the ambient probe. Its
        // brighter ground colour stands in for extra bounce off the floors.
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.68f, 0.78f);
        RenderSettings.ambientEquatorColor = new Color(0.50f, 0.50f, 0.50f);
        RenderSettings.ambientGroundColor = new Color(0.36f, 0.35f, 0.33f);

        // ---------- Environment ----------
        BuildGarages(environment);
        BuildPitLane(environment);
        BuildNeighbourBoxes(environment);
        BuildPitWall(environment);
        BuildTrack(environment);
        BuildGrandstand(environment);
        var rack = BuildPitEquipment(environment);
        // Scenery dressing (pit building, garage props, crews, track dressing, bridges, horizon, podium).
        var tuningAsset = AssetDatabase.LoadAssetAtPath<RaceTuning>("Assets/Settings/RaceTuning.asset") ?? ScriptableObject.CreateInstance<RaceTuning>();
        var scenery = SceneryBuilder.Build(environment, tuningAsset, NeighbourTeams, NeighbourX);

        // The environment never moves, so mark it static (helps batching/lighting on Quest).
        foreach (var t in environment.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, (StaticEditorFlags)~0);
        // Pieces under a StaticMeshCombiner are merged at load; build-time static batching would replace their meshes
        // with its own combined buffer first, so they stay out of it (the static pit props keep it).
        foreach (var c in environment.GetComponentsInChildren<StaticMeshCombiner>())
            foreach (var t in c.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject,
                    GameObjectUtility.GetStaticEditorFlags(t.gameObject) & ~StaticEditorFlags.BatchingStatic);
        SceneryBuilder.ApplyLighting();   // probe-lit / unlit scenery, lightmap scales, swaying flags not static

        // ---------- Car: F1Car prefab. Model faces +Z, lane faces +X, so turn it 90 deg (its left side ends up at +Z).
        // F1Car root is what will drive in/out later (no Rigidbody yet, it will be moved by script).
        // Two of them share the box: car 1 parked at Stop, car 2 waits hidden at the pit entry until the race calls it.
        var car = SpawnCar(cars, "F1Car", 1, Vector3.zero, out var chassis, out var corners, out var wingMount, out var rearMount);
        var car2 = SpawnCar(cars, "F1Car_2", 2, new Vector3(-SceneryBuilder.PathEndX, 0, 6), out var chassis2, out var corners2,
                            out var wingMount2, out var rearMount2);
        foreach (var r in car2.GetComponentsInChildren<Renderer>()) r.enabled = false;   // shown when it is sent in

        // ---------- Systems: wheel factory (the one place wheels are made) + pit strategy (called compound, pit board) ----------
        var factory = new GameObject("WheelFactory").AddComponent<WheelFactory>();
        factory.transform.SetParent(systems, false);
        SetRefs(factory, ("frontPrefab", wheelFront), ("rearPrefab", wheelRear), ("wheelParent", interactables));
        var strategy = new GameObject("PitStrategy").AddComponent<PitStrategy>();
        strategy.transform.SetParent(systems, false);
        var pitBoardScreen = environment.Find("PitWall/TimingStand/PitBoard_Screen");
        SetRefs(strategy, ("pitBoard", PitBoard(pitBoardScreen)), ("wingLine", PitBoardWingLine(pitBoardScreen)));

        // ---------- Rack: sockets on every slot (top = car 1, bottom = car 2 later); slots 0-1 front, 2-3 rear.
        // The filler puts called-compound wheels in the empty top sockets at the start of play.
        var topSockets = new XRSocketInteractor[4];
        for (int i = 0; i < 4; i++)
        {
            var size = i < 2 ? WheelInfo.WheelSize.Front : WheelInfo.WheelSize.Rear;
            topSockets[i] = SlotSocket(rack.Find("Slot_Top_" + i), 0.2f, size);
            SlotSocket(rack.Find("Slot_Bottom_" + i), 0.2f, size);
        }
        var filler = rack.gameObject.AddComponent<TireRackFiller>();
        SetRefArray(filler, "topSockets", topSockets);
        SetRefs(filler, ("strategy", strategy));

        // ---------- Used-tyre cart: a socket on each UsedSlot (any wheel); pushable by its handle (crew tasks) ----------
        var cartT = rack.parent.Find("UsedTireCart");
        var cartSockets = new XRSocketInteractor[4];
        for (int i = 0; i < 4; i++) cartSockets[i] = SlotSocket(cartT.Find("UsedSlot_" + i), 0.22f, null);
        var cart = cartT.gameObject.AddComponent<UsedTireCart>();
        SetRefArray(cart, "slots", cartSockets);
        CrewTasksBuilder.MakePushable(cartT, interactables);

        // ---------- TireWall: infinite supply from each bay + a low collider so nobody walks into the stacks ----------
        BuildTyreWall(rack.parent.Find("TireWall"));

        // ---------- Wing stand: two levels, spare High wing on top, empty slot below for the damaged one ----------
        var wingStand = BuildWingStand(rack.parent.Find("WingStand"), wingHigh, interactables);
        // ---------- Race setup: rear wing stand (High + Low) and the briefing board in the garage ----------
        var rearStand = BuildSetupArea(interactables, rearHigh, rearLow, out var briefingScreen);

        // ---------- Interactables: wheel gun (starts hung on its hook socket) ----------
        var gun = WheelGun(interactables, rack.parent.Find("WheelGunHook"));

        // ---------- Jacks: sockets at the parked car's jack points + grabbable jacks with a lever ----------
        // Sockets are not parented to the car (the car lifts, the sockets stay on the floor spot).
        var jpFront = chassis.Find("JackPoint_Front");
        var jpRear  = chassis.Find("JackPoint_Rear");
        var jackSockets = Group("JackSockets", systems);
        var frontSocket = JackSocket("JackSocket_Front", jackSockets, jpFront);
        var rearSocket  = JackSocket("JackSocket_Rear",  jackSockets, jpRear);

        // Parked beside the car on the garage side, out of the car's swept path in and out. The front jack sits
        // ~0.3 m ahead of its jack point so pushing it straight in (+Z) passes in front of the front wing;
        // the socket (r 0.3) pulls it the last bit. Same height/rotation as their JackPoint_* (origin = cradle contact).
        // Handle_Grip in the FBX is misplaced, so it is moved to the measured handle end (arm space).
        // Colliders (root space, measured from the models): the jack stands on two wheel spheres at its axle; the
        // frame box above them stays ~8 cm off the floor, so the jack rolls over small edges like the anchor discs.
        var frontJack = Jack(PropModels + "FrontJack.fbx", interactables, new Vector3( 3.10f, jpFront.position.y, -1.6f), jpFront.rotation, "FrontJack",
            gripArm: new Vector3(0, 0.81f, 1.25f), frameCenter: new Vector3(0, -0.035f, 0.09f), frameSize: new Vector3(0.38f, 0.17f, 0.40f),
            wheel: new Vector3(0.15f, -0.135f, 0.38f), wheelRadius: 0.075f, frontSocket, centerOfMass: new Vector3(0, 0.1141f, 0.4683f));
        var rearJack  = Jack(PropModels + "RearJack.fbx",  interactables, new Vector3(-2.40f, jpRear.position.y,  -1.6f), jpRear.rotation,  "RearJack",
            gripArm: new Vector3(0, 0.75f, -1.05f), frameCenter: new Vector3(0, -0.025f, -0.11f), frameSize: new Vector3(0.36f, 0.15f, 0.38f),
            wheel: new Vector3(0.13f, -0.11f, -0.43f), wheelRadius: 0.07f, rearSocket, centerOfMass: new Vector3(0, 0.1390f, -0.5025f));

        // ---------- Car path + driving ----------
        // Entry / Exit beyond the footbridges (x +-66), so cars appear and vanish out of sight (RaceTuning.aiPitLane
        // includes the 2 x 16 m added when they moved out from +-60).
        var path = Group("CarPath", systems);
        var entry   = Point("Entry",   path, new Vector3(-SceneryBuilder.PathEndX, 0, 6));
        var turnIn  = Point("TurnIn",  path, new Vector3(-12, 0, 6));
        var stop    = Point("Stop",    path, new Vector3(  0, 0, 0));
        var turnOut = Point("TurnOut", path, new Vector3( 12, 0, 6));
        var exit    = Point("Exit",    path, new Vector3( SceneryBuilder.PathEndX, 0, 6));

        var queue   = Point("Queue",   path, new Vector3(-22, 0, 6));   // double-stack: car 2 waits here, on the fast lane

        // Both cars start away: the game flow parks car 1 for Practice and the race sends them in.
        var carController = DriveCar(car, chassis, corners, wingMount, rearMount, 1, false);
        var carController2 = DriveCar(car2, chassis2, corners2, wingMount2, rearMount2, 2, false);
        PitCarController DriveCar(Transform carT, Transform chassisT, WheelCorner[] carCorners, FrontWingMount mount, RearWingMount rear,
                                  int number, bool startInBox)
        {
            // Kinematic body: the car's colliders move every frame, driven by the controller.
            carT.gameObject.AddComponent<Rigidbody>().isKinematic = true;
            var c = carT.gameObject.AddComponent<PitCarController>();
            SetRefs(c, ("entry", entry), ("turnIn", turnIn), ("stop", stop), ("turnOut", turnOut), ("exit", exit),
                ("strategy", strategy), ("queuePoint", queue));
            SetRefArray(c, "hubs", chassisT.Find("Hub_FL"), chassisT.Find("Hub_FR"), chassisT.Find("Hub_RL"), chassisT.Find("Hub_RR"));
            SetRefArray(c, "corners", carCorners);
            SetRefs(c, ("frontJack", frontJack), ("rearJack", rearJack), ("jackPointFront", chassisT.Find("JackPoint_Front")),
                ("jackPointRear", chassisT.Find("JackPoint_Rear")), ("frontWing", mount), ("rearWing", rear));
            SetRefs(rear, ("car", c), ("highPrefab", rearHigh), ("lowPrefab", rearLow), ("wingParent", interactables));
            var so = new SerializedObject(c);
            so.FindProperty("carNumber").intValue = number;
            so.FindProperty("startInBox").boolValue = startInBox;
            so.ApplyModifiedPropertiesWithoutUndo();
            SetRefs(mount, ("car", c), ("frontJack", frontJack), ("highPrefab", wingHigh),
                ("damagedPrefab", wingDamaged), ("wingParent", interactables));
            foreach (var corner in carCorners) SetRefs(corner, ("car", c));
            return c;
        }

        // The box: which of the two cars the light, button, gun, timer and sounds follow, and the queue.
        var box = Group("PitBox", systems).gameObject.AddComponent<PitBox>();
        SetRefArray(box, "cars", carController, carController2);
        SetRefs(strategy, ("box", box));
        SetRefs(gun, ("box", box));

        // ---------- Release light + RELEASE button on its post, stop timer + screens (TV, results, pit board line) ----------
        var releaseLight = BuildReleaseLight(rack.parent.Find("ReleaseLight"), box, interactables);
        var timer = BuildStopTimer(systems, box, rack.parent, pitBoardScreen);
        SetRefs(timer, ("releaseLight", releaseLight), ("frontJack", frontJack), ("rearJack", rearJack), ("gun", gun));   // breakdown

        // ---------- Sound: PitAudio listens to the existing events; sources on the objects that make the sound ----------
        BuildAudio(systems, box, new[] { carController, carController2 }, gun, frontJack, rearJack, frontSocket, rearSocket, releaseLight,
                   interactables.Find("ReleaseButton/Button"), timer, rack.parent.Find("TV_RaceMap"));

        var tasks = CrewTasksBuilder.BuildTasks(systems, box, strategy);
        BuildDebugPanel(systems, box, releaseLight, filler, strategy, cart, wingStand, tasks);

        // ---------- Race: director + sim, TV circuit map and standings tower over the two garage screens ----------
        var director = RaceBuilder.BuildDirector(systems);
        // Tyre allocation: the wall takes from the race's allocation (none in practice).
        var allocation = new GameObject("TyreAllocation").AddComponent<TyreAllocation>();
        allocation.transform.SetParent(systems, false);
        SetRefs(allocation, ("director", director));
        var engineer = RaceBuilder.BuildPitLink(systems, director, box, strategy, timer, cart, wingStand, pitBoardScreen);
        // Pit lane life: other teams' stops in the neighbour boxes and cars passing on the main straight, from the sim.
        TrafficBuilder.Build(systems, cars, director, box, NeighbourX);

        // Radio: the engineer's voice (Voice mixer group with the radio band-pass), lines from the VoiceBank asset.
        var radioGo = new GameObject("RadioVoice");
        radioGo.transform.SetParent(systems, false);
        var radioSource = PitAudioSetup.AddSource(radioGo, "Voice", 1f, 10f, spatial: 0f);
        var radio = radioGo.AddComponent<RadioVoice>();
        SetRefs(radio, ("bank", VoiceLineTools.EnsureBank()), ("source", radioSource));
        var raceRadio = radioGo.AddComponent<RaceRadio>();
        SetRefs(raceRadio, ("director", director), ("engineer", engineer), ("voice", radio));
        RaceBuilder.BuildScreens(systems, director, timer,
            rack.parent.Find("TV_Text").GetComponent<TMPro.TextMeshPro>(), rack.parent.Find("Results_Text").GetComponent<TMPro.TextMeshPro>(),
            TvCentre, ResultsCentre, WallScreenRotation());

        // ---------- Player: XR Origin (left stick = continuous move, right stick = teleport / snap turn) ----------
        var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(XROriginPrefab);
        var rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, player);
        rig.transform.position = new Vector3(1.8f, 0, -3.8f);   // beside the rack
        rig.transform.rotation = Quaternion.identity;            // facing the car (+Z)
        AddGrabZoneToHandCasters(rig);
        // No grabbing from afar (the ray still presses the 3D buttons and the panels), and the body ignores props.
        foreach (var nf in rig.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor>(true))
            nf.gameObject.AddComponent<NearOnlyGrabFilter>();
        rig.AddComponent<PlayerPropCollision>();
        BuildHolster(rig.transform, gun);
        BuildOptions(systems, rig, environment);
        // Game flow: start / end / corner panels, race vs practice.
        FlowBuilder.Build(systems, rig.GetComponentInChildren<Camera>(), director, box, timer, filler, cart, wingStand,
                          rearStand, briefingScreen);
        // Easy races: the next step of the stop on the pit board (StopHints), on a line under LAST.
        var raceBoard = GameObject.Find("PitBoardRace").GetComponent<TMPro.TextMeshPro>();
        var hintText = Object.Instantiate(raceBoard, raceBoard.transform.parent);
        hintText.name = "PitBoardHint";
        foreach (var extra in hintText.GetComponents<MonoBehaviour>()) if (!(extra is TMPro.TextMeshPro)) Object.DestroyImmediate(extra);
        hintText.transform.localPosition = new Vector3(raceBoard.transform.localPosition.x, -0.40f, raceBoard.transform.localPosition.z);
        hintText.enableAutoSizing = false;
        hintText.fontSize = 1.1f;
        hintText.color = new Color(0.35f, 0.85f, 1f);
        hintText.text = "";
        var hints = new GameObject("StopHints").AddComponent<StopHints>();
        hints.transform.SetParent(systems, false);
        SetRefs(hints, ("director", director), ("box", box), ("frontJack", frontJack), ("rearJack", rearJack), ("text", hintText));

        // Safety car: pit console (BOX CAR 1 / 2), beacons, waving marshal flags, the safety car on the straight.
        SafetyCarBuilder.Build(systems, interactables, environment, cars, director, engineer, releaseLight.transform,
                               GameObject.Find("Ambience_Crowd").GetComponent<AudioSource>());
        // Crew tasks: flap wrench + wing adjusters, sidepod debris + bin, used-tyre return bay (cart made pushable above).
        CrewTasksBuilder.Build(systems, interactables, rack.parent, rack.parent.Find("WheelGunHook"), box, tasks, director, raceRadio, cart);

        // Start lights on the gantry follow the TV's lights-out sequence; the podium shows with the end panel.
        var flow = Object.FindFirstObjectByType<GameFlow>();
        SetRefArray(flow, "gantryLights", scenery.startLights);
        SetRefs(flow, ("podium", scenery.podium),
            ("gantryLampOff", EnvMaterial("ENV_Lamp_Off")), ("gantryLampRed", EnvMaterial("ENV_Lamp_Red")));
        // The horizon (hills to 540 m, skyline at 270 m) needs a long far clip.
        var rigCamera = rig.GetComponentInChildren<Camera>();
        rigCamera.farClipPlane = 1000f;
        // PC: post-processing (tonemapping, mild bloom, slight colour) from a global Volume. Off on the Quest fallback.
        UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(rigCamera).renderPostProcessing = !BuildPlatform.IsQuest;
        if (!BuildPlatform.IsQuest) BuildPostProcessing(lighting);
        // Weather visuals: rain around the player, fog / sky / light mood, wet asphalt, rain loop.
        WeatherBuilder.Build(systems, director, rig.GetComponentInChildren<Camera>(), GameObject.Find("Directional Light").GetComponent<Light>(), environment);
        // Effects: sparks, smoke, spray, brake glow, rubber marks, pops (after the weather, traffic and screens exist).
        EffectsBuilder.Build(systems, new[] { carController, carController2 }, gun, timer, rig.GetComponentInChildren<Camera>());
        BuildPlayArea(player);

        TrimShadows(environment);
        BuildLightProbes(lighting);
        SetLightmapScales(environment);

        EditorSceneManager.SaveScene(scene, ScenePath);
        AddSceneToBuildSettings(ScenePath);
        Debug.Log("[PitStop] Greybox scene built: " + ScenePath + " (not baked: use Tools > Pit Stop > Rebuild + Bake)");
    }

    // Rebuilding makes a new scene, which has no lightmaps: always bake afterwards.
    [MenuItem("Tools/Pit Stop/Rebuild + Bake")]
    public static void RebuildAndBake()
    {
        Build();
        BakeLighting();
    }

    // Bakes lightmaps, light probes, reflection probes and the ambient probe in the background (progress bar bottom
    // right), then saves the scene. Takes about a minute with the GPU lightmapper.
    [MenuItem("Tools/Pit Stop/Bake Lighting")]
    public static void BakeLighting()
    {
        Lightmapping.bakeCompleted -= OnBakeCompleted;
        Lightmapping.bakeCompleted += OnBakeCompleted;
        if (Lightmapping.BakeAsync()) Debug.Log("[PitStop] Baking lighting...");
        else { Lightmapping.bakeCompleted -= OnBakeCompleted; Debug.LogError("[PitStop] Lighting bake did not start"); }
    }

    static void OnBakeCompleted()
    {
        Lightmapping.bakeCompleted -= OnBakeCompleted;
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[PitStop] Lighting baked: {LightmapSettings.lightmaps.Length} lightmap(s), " +
                  $"{LightmapSettings.lightProbes?.count ?? 0} light probes; scene saved");
    }

    // F1Car prefab instance: model faces +Z, lane faces +X, so turn it 90 deg (its left side ends up at +Z). A few
    // chassis-local box colliders (measured from the model), wheel sockets on the hubs, the front wing mount.
    // Car 1 / car 2 are told apart like real team cars: T-cam on the airbox black (1) or yellow (2), and the number
    // on the nose and on both sides of the engine cover fin.
    static Transform SpawnCar(Transform cars, string name, int number, Vector3 position, out Transform chassis, out WheelCorner[] corners,
                              out FrontWingMount wingMount, out RearWingMount rearMount)
    {
        var car = Spawn(F1CarPrefab, cars, position, Quaternion.Euler(0, 90, 0), name);
        chassis = car.Find("F1_Chassis");
        AddBox(chassis, new Vector3(0, 0.50f, -0.65f), new Vector3(0.60f, 0.92f, 3.0f));    // tub + engine cover
        AddBox(chassis, new Vector3(-0.52f, 0.28f, -0.30f), new Vector3(0.48f, 0.50f, 1.8f)); // left sidepod
        AddBox(chassis, new Vector3( 0.52f, 0.28f, -0.30f), new Vector3(0.48f, 0.50f, 1.8f)); // right sidepod
        AddBox(chassis, new Vector3(0, 0.42f, 1.75f), new Vector3(0.46f, 0.50f, 1.9f));       // nose

        // Hubs: the prefab's static wheels come off; every hub gets a wheel socket + WheelCorner. The car's own wheels
        // are Wheel_Front/Rear instances spawned into these sockets at runtime.
        corners = new WheelCorner[4];
        for (int i = 0; i < 4; i++)
            corners[i] = WheelHub(chassis.Find(HubNames[i]), HubNames[i].Substring(4), i < 2 ? WheelInfo.WheelSize.Front : WheelInfo.WheelSize.Rear);
        // Front wing mount: the prefab's static wing comes off; socket (Wing layer) + FrontWingMount.
        wingMount = WingMount(chassis.Find("Mount_FrontWing"));
        // Rear wing mount: the prefab's static rear wing comes off too; socket (RearWing layer) + RearWingMount.
        rearMount = RearMount(chassis.Find("Mount_RearWing"));

        // Per-driver helmet (Driver_Helmet_Car1 / _Car2, same origin as the chassis' own Driver_Helmet, which is
        // switched off: inactive, so the car's show / hide of its renderers never turns it back on).
        var helmet = chassis.Find("Driver_Helmet");
        if (helmet != null)
        {
            helmet.gameObject.SetActive(false);
            var own = Spawn(CarModels + $"Driver_Helmet_Car{number}.fbx", chassis, helmet.position, helmet.rotation, "Driver_Helmet_Car" + number);
            own.localScale = helmet.localScale;
        }

        // T-cam (chassis space: x right, y up, z forward; airbox top at y 0.96, z -0.42).
        var id = Group("CarId", chassis);
        var tcamMat = number == 1 ? GetOrCreateMaterial("M_TCam_Black", new Color(0.03f, 0.03f, 0.03f))
                                  : GetOrCreateMaterial("M_TCam_Yellow", new Color(1f, 0.85f, 0.05f));
        foreach (var part in new[] { Box("TCam_Stem", id, new Vector3(0, 0.985f, -0.42f), new Vector3(0.035f, 0.07f, 0.07f), tcamMat),
                                     Box("TCam_Bar", id, new Vector3(0, 1.03f, -0.42f), new Vector3(0.22f, 0.04f, 0.10f), tcamMat) })
        {
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        // Numbers: on the nose top (sloping down to the front, read from the front) and on each side of the fin.
        Vector3 noseNormal = new Vector3(0, 1f, 0.168f).normalized;
        CarNumber(id, number, new Vector3(0, 0.535f, 1.72f), Quaternion.LookRotation(-noseNormal, new Vector3(0, 0.168f, -1f)), 0.16f);
        CarNumber(id, number, new Vector3(-0.009f, 0.79f, -1.02f), Quaternion.LookRotation(Vector3.right), 0.2f);
        CarNumber(id, number, new Vector3( 0.009f, 0.79f, -1.02f), Quaternion.LookRotation(Vector3.left), 0.2f);
        return car;
    }

    static void CarNumber(Transform parent, int number, Vector3 localPos, Quaternion localRot, float height)
    {
        var tmp = new GameObject("Number", typeof(TMPro.TextMeshPro)).GetComponent<TMPro.TextMeshPro>();
        tmp.transform.SetParent(parent, false);
        tmp.transform.localPosition = localPos;
        tmp.transform.localRotation = localRot;
        tmp.text = number.ToString();
        tmp.fontSize = height * 12f;                    // font size 1 is about 0.1 m of line; digits fill ~70% of it
        tmp.fontStyle = TMPro.FontStyles.Bold;
        tmp.alignment = TMPro.TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.rectTransform.sizeDelta = new Vector2(height * 1.2f, height * 1.4f);
    }

    // ================================================================ environment zones

    // Garage row z -12..-4 (Garage.fbx, origin = floor at the centre of the opening, interior to local z -8): ours (x 0,
    // team Blue) and open neighbours at x +-12, +-24 in their team colours; closed modules (door down) at x +-36..+-72
    // fill the building to x +-78. Colliders: floor, side walls, back wall, cabinets (open) / one solid block (closed).
    static void BuildGarages(Transform environment)
    {
        var garages = Group("Garages", environment);
        Garage(garages, "Garage_Ours", 0, "Blue");
        for (int i = 0; i < NeighbourX.Length; i++)
            Garage(garages, "Garage_Neighbour_" + i, NeighbourX[i], NeighbourTeams[i]);
        for (float x = 36f; x < ArtLength; x += GarageWidth)
            foreach (float side in new[] { -1f, 1f })
            {
                var closed = Spawn(EnvModels + "Garage_Closed.fbx", garages, new Vector3(side * x, 0, -4), Quaternion.identity,
                                   $"Garage_Closed_{side * x:+0;-0}");
                AddBox(closed, new Vector3(0, 2.3f, -4.1f), new Vector3(GarageWidth, 4.6f, 8.0f));   // door (z -0.1) to back wall
            }
        garages.gameObject.AddComponent<StaticMeshCombiner>();
    }

    static void Garage(Transform parent, string name, float x, string team)
    {
        var g = Spawn(EnvModels + "Garage.fbx", parent, new Vector3(x, 0, -4), Quaternion.identity, name);
        SetTeamMaterial(g, "ENV_Team", EnvMaterial("ENV_Team_" + team));
        if (x == 0)
        {
            // Our garage gets its own palette/glow copies: Options > DISPLAY > Garage lights scales them (WorldSettings).
            SetTeamMaterial(g, "ENV_Palette", EnvMaterial("ENV_Palette_Garage"));
            SetTeamMaterial(g, "ENV_Glow", EnvMaterial("ENV_Glow_Garage"));
        }
        AddBox(g, new Vector3(0, -0.05f, -4f), new Vector3(GarageWidth, 0.1f, 8f));       // floor slab, top at y 0
        AddBox(g, new Vector3(-5.95f, 2.3f, -4f), new Vector3(0.1f, 4.6f, 8f));           // side walls (inner face +-5.9)
        AddBox(g, new Vector3( 5.95f, 2.3f, -4f), new Vector3(0.1f, 4.6f, 8f));
        AddBox(g, new Vector3(0, 2.3f, -8.05f), new Vector3(GarageWidth, 4.6f, 0.1f));    // back wall (inner face z -8)
        AddBox(g, new Vector3(-5.585f, 0.5f, -6.1f), new Vector3(0.63f, 1.0f, 3.4f));     // cabinets x -5.9..-5.27, z -7.8..-4.4
    }

    // Swap every material slot whose name starts with slotPrefix (the FBX team slot) for the given team material.
    static void SetTeamMaterial(Transform model, string slotPrefix, Material team)
    {
        foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null && mats[i].name.StartsWith(slotPrefix)) mats[i] = team;
            r.sharedMaterials = mats;
        }
    }

    static Material EnvMaterial(string name) => AssetDatabase.LoadAssetAtPath<Material>(EnvModels + "Materials/" + name + ".mat");

    // Working lane z -4..3 and fast lane z 3..9 (one asphalt slab), our box markings, fast-lane line.
    static void BuildPitLane(Transform environment)
    {
        var lane = Group("PitLane", environment);
        // Three slabs so the lightmap can spend its texels on our box (x -12..12) and few on the rest of the lane.
        Floor("LaneFloor_Box", lane, 0, 24f, -4, 9.25f, matAsphalt);
        Floor("LaneFloor_West", lane, -(HalfLength + 12f) / 2f, HalfLength - 12f, -4, 9.25f, matAsphalt);
        Floor("LaneFloor_East",  lane,  (HalfLength + 12f) / 2f, HalfLength - 12f, -4, 9.25f, matAsphalt);
        BoxMarking("OurBox", lane, 0, matWhite);
        Line("FastLaneLine", lane, new Vector3(0, 0, 3), new Vector2(2 * HalfLength, 0.15f), matWhite);
        lane.gameObject.AddComponent<StaticMeshCombiner>();
    }

    // Neighbour pit boxes: same markings in their team colour. Empty: the other teams' cars only come in for their
    // stops during a race (PitLaneTraffic, 2026-11-26; the parked placeholder LOD cars are gone).
    static void BuildNeighbourBoxes(Transform environment)
    {
        var boxes = Group("NeighbourBoxes", environment);
        for (int i = 0; i < NeighbourX.Length; i++)
            BoxMarking("Box_" + i, boxes, NeighbourX[i], matNeighbours[i]);
        boxes.gameObject.AddComponent<StaticMeshCombiner>();
    }

    // Pit wall z 9.25..9.75: PitWall_4m modules (1.1 m concrete + debris fence, origin = wall centre) every 4 m over
    // x -78..78, one long collider. Timing stand (origin = floor centre) backed onto it at (0, 0, 8.75), z 8.3..9.2: it
    // stops short of the wall, so no gap is needed. The pit board text goes on its "PitBoard_Screen" empty.
    static void BuildPitWall(Transform environment)
    {
        var wall = Group("PitWall", environment);
        for (float x = -ArtLength + 2f; x < ArtLength; x += 4f)
            Spawn(EnvModels + "PitWall_4m.fbx", wall, new Vector3(x, 0, 9.5f), Quaternion.identity, $"PitWall_{x:+0;-0;0}");
        AddBox(Group("WallCollider", wall), new Vector3(0, 0.58f, 9.5f), new Vector3(2 * ArtLength, 1.16f, 0.5f));
        var stand = Spawn(EnvModels + "TimingStand.fbx", wall, new Vector3(0, 0, 8.75f), Quaternion.identity, "TimingStand");
        AddBox(stand, new Vector3(0, 0.52f, 0), new Vector3(4.0f, 1.04f, 0.9f));         // platform + desk
        wall.gameObject.AddComponent<StaticMeshCombiner>();
    }

    // Main straight z 10..24 (darker asphalt, white edge lines), concrete strip to the wall, run-off grass 24..27.
    static void BuildTrack(Transform environment)
    {
        var track = Group("Track", environment);
        Floor("WallStrip", track, 0, 2 * HalfLength, 9.25f, 10, matConcrete);
        Floor("TrackSurface", track, 0, 2 * HalfLength, 10, 24, matTrack);
        Line("EdgeLine_Pit",   track, new Vector3(0, 0, 10.075f), new Vector2(2 * HalfLength, 0.15f), matWhite);
        Line("EdgeLine_Stand", track, new Vector3(0, 0, 23.925f), new Vector2(2 * HalfLength, 0.15f), matWhite);
        Floor("RunOffGrass", track, 0, 2 * HalfLength, 24, 27, matGrass);

        // Concrete barrier + debris fence on the far edge (TrackWall_4m every 4 m along z 24), one long collider.
        var trackWall = Group("TrackWall", track);
        for (float x = -ArtLength + 2f; x < ArtLength; x += 4f)
            Spawn(EnvModels + "TrackWall_4m.fbx", trackWall, new Vector3(x, 0, 24f), Quaternion.identity, $"TrackWall_{x:+0;-0;0}");
        AddBox(Group("WallCollider", trackWall), new Vector3(0, 0.5f, 24f), new Vector3(2 * ArtLength, 1f, 0.6f));
        track.gameObject.AddComponent<StaticMeshCombiner>();   // surfaces, lines and the wall modules
    }

    // Grandstand from z 27: 10 m bays with a seated crowd (A/B alternate so it doesn't repeat), x -60..60, origin =
    // front-bottom centre, rows rise toward +Z. The outer bays (|x| >= 35, 30+ m from the box) use the cheaper
    // Grandstand_10m_Far (block crowd). No colliders (out of reach).
    static void BuildGrandstand(Transform environment)
    {
        var stand = Group("Grandstand", environment);
        for (int k = 0; k < 12; k++)
        {
            float x = -55f + 10f * k;
            // PC: near-detail bays everywhere; the Quest fallback keeps the cheap block crowd for |x| >= 35.
            string model = BuildPlatform.IsQuest && Mathf.Abs(x) >= 35f ? "Grandstand_10m_Far.fbx"
                         : k % 2 == 0 ? "Grandstand_10m_A.fbx" : "Grandstand_10m_B.fbx";
            Spawn(EnvModels + model, stand, new Vector3(x, 0, 27f), Quaternion.identity, $"Grandstand_{x:+0;-0;0}");
        }
        stand.gameObject.AddComponent<StaticMeshCombiner>();
    }

    // Static pit props around our box. Returns the tire rack (the spare wheel starts in it).
    static Transform BuildPitEquipment(Transform environment)
    {
        var equipment = Group("PitEquipment", environment);

        // Ready rack between the garage and the car, long side along X, slots facing the car.
        var rack = Spawn(PropModels + "TireRack.fbx", equipment, new Vector3(0, 0, -3.0f), Quaternion.identity, "TireRack");
        // Simple shelf colliders (rack-local, measured from the model): shelf tops at y 0.13 and 0.96,
        // plus the two cradle rails (z = +-0.13) that stop an upright wheel rolling off.
        foreach (float shelfTop in new[] { 0.13f, 0.96f })
        {
            AddBox(rack, new Vector3(0, shelfTop - 0.02f, 0), new Vector3(2.0f, 0.04f, 0.58f));
            AddBox(rack, new Vector3(0, shelfTop + 0.025f,  0.13f), new Vector3(2.0f, 0.05f, 0.03f));
            AddBox(rack, new Vector3(0, shelfTop + 0.025f, -0.13f), new Vector3(2.0f, 0.05f, 0.03f));
        }

        // Wheel gun hook at the rack's +X end (the gun itself is under INTERACTABLES).
        var hook = Group("WheelGunHook", equipment);
        Box("Base", hook, new Vector3(1.25f, 0.01f, -3.35f), new Vector3(0.25f, 0.02f, 0.25f), matGrandstand);
        Box("Post", hook, new Vector3(1.25f, 0.6f,  -3.35f), new Vector3(0.04f, 1.2f, 0.04f), matGrandstand);
        Box("Arm",  hook, new Vector3(1.25f, 1.18f, -3.15f), new Vector3(0.03f, 0.03f, 0.4f), matGrandstand);
        // The gun hangs with the arm through its top handle loop (bar bottom 0.241 above the grip, arm top 1.195 -> grip at 0.954).

        // Used-tyre cart: the model's push handle is at +X, so turn it 180 deg to put the handle toward -X.
        Spawn(PropModels + "UsedTireCart.fbx", equipment, new Vector3(-3.6f, 0, -3.1f), Quaternion.Euler(0, 180, 0), "UsedTireCart");

        // Two-level front wing stand (frame here; sockets + WingStand added by BuildWingStand).
        var wingStand = Group("WingStand", equipment);
        Box("Base", wingStand, new Vector3(3.55f, 0.01f, -3.1f), new Vector3(0.5f, 0.02f, 1.3f), matGrandstand);
        foreach (float z in new[] { -3.65f, -2.55f })
        {
            Box("Post", wingStand, new Vector3(3.36f, 0.55f, z), new Vector3(0.05f, 1.1f, 0.05f), matGrandstand);
            foreach (float y in new[] { WingSlotLowY, WingSlotHighY })
                Box("Arm", wingStand, new Vector3(3.74f, y - 0.165f, z), new Vector3(0.78f, 0.025f, 0.04f), matGrandstand);
        }

        // Release light ahead of the car: post on the garage side, lamps over the car's line facing along X.
        Spawn(PropModels + "ReleaseLight.fbx", equipment, new Vector3(5.2f, 0, 0), Quaternion.Euler(0, -90, 0), "ReleaseLight");

        // Tyre wall against our garage's back wall, bays open toward the car.
        Spawn(PropModels + "TireWall.fbx", equipment, new Vector3(0, 0, -10.4f), Quaternion.identity, "TireWall");

        // TV (live timer) on our garage's +X wall near the opening, angled toward the box.
        Flat("TV_RaceMap", equipment, TvCentre, new Vector2(1.6f, 0.9f), matScreen, WallScreenRotation());
        // Static props merged at load too (one draw for the wing stand + gun hook boxes etc.); the release light stays
        // separate because ReleaseLight swaps its lamp materials at runtime.
        var propCombiner = equipment.gameObject.AddComponent<StaticMeshCombiner>();
        SetRefArray(propCombiner, "keepSeparate", equipment.Find("ReleaseLight"));
        return rack;
    }

    // ================================================================ wheels + wheel gun

    // Wheel prefab from an FBX: grabbable (dynamic attach, Default + Wheel, two hands allowed), Rigidbody, convex
    // collider, WheelInfo (slick + grooved meshes, compound materials) and a NutPoint. The hex nut is on the model's
    // -X face (measured: radius 4-7 cm, tip = mesh min x; front -0.170, rear -0.205), which faces outward on every
    // hub. NutPoint forward = outward along the axle. The grooved mesh has the same pivot, bounds and nut tip.
    static GameObject BuildWheelPrefab(string model, string prefabPath, WheelInfo.WheelSize size, float mass)
    {
        string slickPath = CarModels + model + ".fbx", groovedPath = CarModels + model + "_Grooved.fbx";

        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(slickPath));
        go.name = System.IO.Path.GetFileNameWithoutExtension(prefabPath);
        // Collider = a 24-sided cylinder of the tyre's size (the 2026-11-26 wheel meshes have > 255 faces, too many for
        // a full convex hull). Same outline for slick and grooved.
        var renderBounds = go.GetComponent<MeshFilter>().sharedMesh.bounds;
        go.AddComponent<MeshCollider>().sharedMesh = WheelColliderMesh(model, renderBounds.size.y * 0.5f, renderBounds.size.x);
        go.GetComponent<MeshCollider>().convex = true;

        var rb = go.AddComponent<Rigidbody>();
        rb.mass = mass;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        var grab = go.AddComponent<XRGrabInteractable>();
        grab.interactionLayers = InteractionLayerMask.GetMask("Default", WheelLayerName); // hands use Default, hub sockets Wheel
        grab.useDynamicAttach = true;   // keep the wheel in the orientation you grabbed it (sockets still use the pivot)
        grab.matchAttachPosition = true;
        grab.matchAttachRotation = true;
        grab.snapToColliderVolume = true;
        grab.selectMode = InteractableSelectMode.Multiple;   // two hands; one hand = WheelCarry makes it heavy

        // Grab transformers: normal grab (one and two hands), then the one-hand "heavy" feel.
        var general = go.AddComponent<UnityEngine.XR.Interaction.Toolkit.Transformers.XRGeneralGrabTransformer>();
        var carry = go.AddComponent<WheelCarry>();
        SetRefArray(grab, "m_StartingSingleGrabTransformers", general, carry);
        SetRefArray(grab, "m_StartingMultipleGrabTransformers", general);

        // NutPoint = tip of the separate Nut mesh (pivot at the wheel centre, outward = -X), as its child so it follows
        // the nut when it backs out.
        var nutMesh = go.transform.Find("Nut");
        nutMesh.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // too small to see
        var nut = Group("NutPoint", nutMesh);
        nut.localPosition = new Vector3(nutMesh.GetComponent<MeshFilter>().sharedMesh.bounds.min.x, 0, 0);
        nut.localRotation = Quaternion.LookRotation(Vector3.left);

        var info = go.AddComponent<WheelInfo>();
        info.size = size;
        info.compound = TyreCompound.Soft;                   // the FBX's F1_TyreCompound stripe is soft red
        info.nutPoint = nut;
        info.nut = nutMesh;
        var so = new SerializedObject(info);
        so.FindProperty("slickMesh").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Mesh>(slickPath);
        so.FindProperty("groovedMesh").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Mesh>(groovedPath);
        var mats = so.FindProperty("compoundMaterials");
        mats.arraySize = 5;
        for (int i = 0; i < 5; i++)
            mats.GetArrayElementAtIndex(i).objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Material>($"{CarModels}Materials/F1_Tyre_{(TyreCompound)i}.mat");
        // Wear dot (tyre allocation): a small lamp-material disc on the outer sidewall (-X), up near the shoulder.
        float outer = go.GetComponent<MeshFilter>().sharedMesh.bounds.min.x;
        var dot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        dot.name = "WearDot";
        Object.DestroyImmediate(dot.GetComponent<Collider>());
        dot.transform.SetParent(go.transform, false);
        dot.transform.localPosition = new Vector3(outer - 0.003f, 0.29f, 0f);
        dot.transform.localRotation = Quaternion.Euler(0, 0, 90);                  // disc axis along the axle
        dot.transform.localScale = new Vector3(0.055f, 0.002f, 0.055f);
        var dotR = dot.GetComponent<Renderer>();
        dotR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        dotR.sharedMaterial = LampMaterial("Green");
        dotR.enabled = false;
        so.FindProperty("wearDot").objectReferenceValue = dotR;
        so.FindProperty("dotGreen").objectReferenceValue = LampMaterial("Green");
        so.FindProperty("dotYellow").objectReferenceValue = LampMaterial("Amber");
        so.FindProperty("dotRed").objectReferenceValue = LampMaterial("Red");
        so.ApplyModifiedPropertiesWithoutUndo();

        // Sound: thud when a socket takes it from a hand, rubber bump on hard hits.
        PitAudioSetup.AddSource(go, "SFX", 0.5f, 15f);
        var audio = go.AddComponent<WheelAudio>();
        SetRefs(audio, ("snapThud", PitAudioSetup.Clip("impactSoft_heavy_001.ogg")), ("bump", PitAudioSetup.Clip("impactSoft_medium_000.ogg")));

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        Object.DestroyImmediate(go);
        return prefab;
    }

    // Low-poly cylinder along the X axle (the wheel models' axle), centred on the pivot, saved as a mesh asset next to
    // the prefabs so the prefab can reference it. 24 sides = 92 triangles, well under PhysX's 255-face convex limit.
    static Mesh WheelColliderMesh(string model, float radius, float width)
    {
        const int sides = 24;
        var verts = new Vector3[sides * 2];
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            float y = Mathf.Cos(a) * radius, z = Mathf.Sin(a) * radius;
            verts[i] = new Vector3(-width * 0.5f, y, z);
            verts[i + sides] = new Vector3(width * 0.5f, y, z);
        }
        var tris = new System.Collections.Generic.List<int>();
        for (int i = 0; i < sides; i++)
        {
            int n = (i + 1) % sides;
            tris.AddRange(new[] { i, n, i + sides, n, n + sides, i + sides });            // side
        }
        for (int i = 1; i < sides - 1; i++)
        {
            tris.AddRange(new[] { 0, i + 1, i });                                         // -X cap
            tris.AddRange(new[] { sides, sides + i, sides + i + 1 });                     // +X cap
        }
        var mesh = new Mesh { name = model + "_Collider", vertices = verts, triangles = tris.ToArray() };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        string path = "Assets/Prefabs/" + model + "_Collider.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) { EditorUtility.CopySerialized(mesh, existing); EditorUtility.SetDirty(existing); return existing; }
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // ================================================================ front wings

    // Wing stand slot heights (wing origin = mount pivot; the wing spans about y -0.17..0.23 around it).
    const float WingSlotLowY = 0.38f, WingSlotHighY = 0.98f;
    const float GunHookY = 0.954f;  // wheel gun's grip height on its hook: handle bar bottom (0.241 above the grip) on the arm top (1.195)

    // Front wing prefab from an FBX (origin = Mount_FrontWing pivot, span along X 1.92 m, forward +Z): grabbable with
    // two hands (dynamic attach, Default + Wing, Multiple; WheelCarry makes one hand sag/trail), Rigidbody 7 kg,
    // boxes for the main plane, the flap stack and both endplates (from the Blender script), WingInfo, hover tint,
    // thud/bump sound, and Grip_L / Grip_R / Grip_Mid empties on the endplates and the middle.
    static GameObject BuildWingPrefab(string model, string prefabPath, WingInfo.Level level)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CarModels + model + ".fbx"));
        go.name = System.IO.Path.GetFileNameWithoutExtension(prefabPath);
        AddBox(go.transform, new Vector3(0, -0.11f, 0.12f), new Vector3(1.88f, 0.06f, 0.34f));    // main plane
        AddBox(go.transform, new Vector3(0, -0.02f, -0.17f), new Vector3(1.88f, 0.16f, 0.42f));   // flap stack
        foreach (float x in new[] { -0.956f, 0.956f })
            AddBox(go.transform, new Vector3(x, 0.03f, -0.035f), new Vector3(0.03f, 0.40f, 0.69f)); // endplates

        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 7f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        var grab = go.AddComponent<XRGrabInteractable>();
        grab.interactionLayers = InteractionLayerMask.GetMask("Default", WingLayerName);
        grab.useDynamicAttach = true;
        grab.matchAttachPosition = true;
        grab.matchAttachRotation = true;
        grab.snapToColliderVolume = true;
        grab.selectMode = InteractableSelectMode.Multiple;
        var general = go.AddComponent<UnityEngine.XR.Interaction.Toolkit.Transformers.XRGeneralGrabTransformer>();
        var carry = go.AddComponent<WheelCarry>();                                   // same heavy feel, wing-sized
        var so = new SerializedObject(carry);
        so.FindProperty("oneHandDrop").floatValue = 0.15f;
        so.FindProperty("oneHandSmoothing").floatValue = 3f;
        so.ApplyModifiedPropertiesWithoutUndo();
        SetRefArray(grab, "m_StartingSingleGrabTransformers", general, carry);
        SetRefArray(grab, "m_StartingMultipleGrabTransformers", general);

        Group("Grip_L", go.transform).localPosition = new Vector3(-0.956f, 0.1f, -0.03f);
        Group("Grip_R", go.transform).localPosition = new Vector3( 0.956f, 0.1f, -0.03f);
        Group("Grip_Mid", go.transform).localPosition = new Vector3(0, -0.05f, 0.05f);

        go.AddComponent<WingInfo>().level = level;
        if (level != WingInfo.Level.Damaged) CrewTasksBuilder.AddFlapAdjusters(go);   // flap adjust task (prompt 10)
        var tint = go.AddComponent<HoverTint>();
        SetRefArray(tint, "renderers", go.GetComponent<Renderer>());

        PitAudioSetup.AddSource(go, "SFX", 0.5f, 15f);
        var audio = go.AddComponent<WheelAudio>();
        SetRefs(audio, ("snapThud", PitAudioSetup.Clip("impactSoft_heavy_001.ogg")), ("bump", PitAudioSetup.Clip("impactSoft_medium_000.ogg")));

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        Object.DestroyImmediate(go);
        return prefab;
    }

    // Mount_FrontWing: drop the prefab's static wing, socket (Wing layer, attach = mount, identity) + FrontWingMount.
    static FrontWingMount WingMount(Transform mount)
    {
        var old = new System.Collections.Generic.List<GameObject>();
        foreach (Transform c in mount) old.Add(c.gameObject);
        foreach (var o in old) Object.DestroyImmediate(o);

        var attach = Group("WingAttach", mount);
        var trigger = mount.gameObject.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0, 0.03f, -0.04f);
        trigger.radius = 0.3f;
        var socket = mount.gameObject.AddComponent<XRSocketInteractor>();
        socket.attachTransform = attach;
        socket.interactionLayers = InteractionLayerMask.GetMask(WingLayerName);
        var wingMount = mount.gameObject.AddComponent<FrontWingMount>();
        SetRefs(wingMount, ("socket", socket));
        return wingMount;
    }

    // ================================================================ rear wings (race setup)

    // Rear wing prefab (origin = Mount_RearWing, span x +-0.514, y -0.04..0.69, tail toward -Z): like the front wings
    // (two-hand carry, WheelCarry sag, hover tint, thud), on the RearWing interaction layer. Boxes: both endplates, the
    // main plane + flap, the beam wing and the pylon (from build_rear_wing in ArtSource/build_f1_car.py).
    static GameObject BuildRearWingPrefab(string model, string prefabPath, WingInfo.Level level)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CarModels + model + ".fbx"));
        go.name = System.IO.Path.GetFileNameWithoutExtension(prefabPath);
        foreach (float x in new[] { -0.507f, 0.507f })
            AddBox(go.transform, new Vector3(x, 0.355f, -0.125f), new Vector3(0.03f, 0.67f, 0.55f));   // endplates
        AddBox(go.transform, new Vector3(0, 0.47f, -0.18f), new Vector3(0.98f, 0.18f, 0.42f));          // main plane + flap
        AddBox(go.transform, new Vector3(0, 0.06f, -0.08f), new Vector3(0.98f, 0.08f, 0.18f));          // beam wing
        AddBox(go.transform, new Vector3(0, 0.22f, -0.05f), new Vector3(0.04f, 0.42f, 0.22f));          // pylon

        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 5f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        var grab = go.AddComponent<XRGrabInteractable>();
        grab.interactionLayers = InteractionLayerMask.GetMask("Default", RearWingLayerName);
        grab.useDynamicAttach = true;
        grab.matchAttachPosition = true;
        grab.matchAttachRotation = true;
        grab.snapToColliderVolume = true;
        grab.selectMode = InteractableSelectMode.Multiple;
        var general = go.AddComponent<UnityEngine.XR.Interaction.Toolkit.Transformers.XRGeneralGrabTransformer>();
        var carry = go.AddComponent<WheelCarry>();
        var so = new SerializedObject(carry);
        so.FindProperty("oneHandDrop").floatValue = 0.12f;
        so.FindProperty("oneHandSmoothing").floatValue = 3f;
        so.ApplyModifiedPropertiesWithoutUndo();
        SetRefArray(grab, "m_StartingSingleGrabTransformers", general, carry);
        SetRefArray(grab, "m_StartingMultipleGrabTransformers", general);

        Group("Grip_L", go.transform).localPosition = new Vector3(-0.507f, 0.45f, -0.12f);
        Group("Grip_R", go.transform).localPosition = new Vector3( 0.507f, 0.45f, -0.12f);

        go.AddComponent<WingInfo>().level = level;
        var tint = go.AddComponent<HoverTint>();
        SetRefArray(tint, "renderers", go.GetComponent<Renderer>());

        PitAudioSetup.AddSource(go, "SFX", 0.5f, 15f);
        var audio = go.AddComponent<WheelAudio>();
        SetRefs(audio, ("snapThud", PitAudioSetup.Clip("impactSoft_heavy_001.ogg")), ("bump", PitAudioSetup.Clip("impactSoft_medium_000.ogg")));

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        Object.DestroyImmediate(go);
        return prefab;
    }

    // Mount_RearWing: drop the prefab's static rear wing, socket (RearWing layer, attach = mount, identity) + RearWingMount.
    static RearWingMount RearMount(Transform mount)
    {
        var old = new System.Collections.Generic.List<GameObject>();
        foreach (Transform c in mount) old.Add(c.gameObject);
        foreach (var o in old) Object.DestroyImmediate(o);
        var socket = RearWingSocket(mount);
        var rear = mount.gameObject.AddComponent<RearWingMount>();
        SetRefs(rear, ("socket", socket));
        return rear;
    }

    // Socket for a rear wing on an empty whose pose = the wing's origin: Attach (identity), trigger around the wing body.
    static XRSocketInteractor RearWingSocket(Transform t)
    {
        var attach = Group("WingAttach", t);
        var trigger = t.gameObject.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0, 0.35f, -0.15f);
        trigger.radius = 0.3f;
        var socket = t.gameObject.AddComponent<XRSocketInteractor>();
        socket.attachTransform = attach;
        socket.interactionLayers = InteractionLayerMask.GetMask(RearWingLayerName);
        return socket;
    }

    // Garage, behind the box: the RearWingStand (High at Slot_High, Low at Slot_Low, labels above) on the -X side and the
    // BriefingBoard (screen 1.9 x 1.1, centre y 1.45, facing +Z = the garage opening) in the middle; the setup panel is
    // built on its Screen by FlowBuilder. Not static (probe-lit, the stand has sockets). Clear of the debug pedestal
    // (z -4.6), the tool chest / blanket cart (x < -4.4), the tyre wall (z < -9.9) and the telemetry desk (x > 4.5).
    static readonly Vector3 RearStandPos = new Vector3(-2.6f, 0, -6.6f);
    static readonly Vector3 BriefingBoardPos = new Vector3(0.7f, 0, -7.3f);

    static RearWingStand BuildSetupArea(Transform interactables, GameObject high, GameObject low, out Transform boardScreen)
    {
        var group = Group("RaceSetup", interactables);
        var stand = Spawn(PropModels + "RearWingStand.fbx", group, RearStandPos, Quaternion.identity, "RearWingStand");
        AddBox(stand, new Vector3(0, 0.1f, -0.12f), new Vector3(2.36f, 0.2f, 0.66f));                       // base frame
        XRSocketInteractor Slot(string name, WingInfo.Level level, string label)
        {
            var t = stand.Find(name);
            var socket = RearWingSocket(t);
            socket.showInteractableHoverMeshes = true;
            var filter = new SerializedObject(t.gameObject.AddComponent<WingSlotFilter>());
            filter.FindProperty("level").enumValueIndex = (int)level;
            filter.ApplyModifiedPropertiesWithoutUndo();
            // Label above the wing, readable from the garage opening (+Z).
            var text = new GameObject("Label", typeof(TMPro.TextMeshPro)).GetComponent<TMPro.TextMeshPro>();
            text.transform.SetParent(stand, false);
            text.transform.SetPositionAndRotation(t.position + new Vector3(0, 0.82f, 0.05f), Quaternion.Euler(0, 180, 0));
            text.rectTransform.sizeDelta = new Vector2(1.2f, 0.12f);
            text.fontSize = 0.6f;
            text.fontStyle = TMPro.FontStyles.Bold;
            text.alignment = TMPro.TextAlignmentOptions.Center;
            text.color = level == WingInfo.Level.Low ? new Color(1f, 0.54f, 0.1f) : new Color(0.35f, 0.63f, 1f);
            text.text = label;
            return socket;
        }
        var highSlot = Slot("Slot_High", WingInfo.Level.High, "HIGH DOWNFORCE");
        var lowSlot = Slot("Slot_Low", WingInfo.Level.Low, "LOW DOWNFORCE");
        var rs = stand.gameObject.AddComponent<RearWingStand>();
        SetRefs(rs, ("highSlot", highSlot), ("lowSlot", lowSlot), ("highPrefab", high), ("lowPrefab", low), ("wingParent", interactables));

        var board = Spawn(PropModels + "BriefingBoard.fbx", group, BriefingBoardPos, Quaternion.identity, "BriefingBoard");
        AddBox(board, new Vector3(0, 1.45f, -0.1f), new Vector3(2.0f, 1.2f, 0.08f));                          // screen frame
        AddBox(board, new Vector3(0, 0.1f, -0.1f), new Vector3(1.6f, 0.2f, 0.6f));                            // wheeled base
        boardScreen = board.Find("Screen.001") ?? board.Find("Screen");

        foreach (var r in group.GetComponentsInChildren<MeshRenderer>(true))
        {
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
        return rs;
    }

    // Two wing sockets on the stand (Wing layer, hover preview on), wing turned like on the old stand (span along Z,
    // nose toward +X): top = spare (filled at Start), bottom = empty slot for the damaged wing.
    static WingStand BuildWingStand(Transform stand, GameObject sparePrefab, Transform interactables)
    {
        XRSocketInteractor Slot(string name, float y)
        {
            var t = Group(name, stand);
            t.SetPositionAndRotation(new Vector3(3.8f, y, -3.1f), Quaternion.Euler(0, 90, 0));
            var attach = Group("Attach", t);
            var trigger = t.gameObject.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0, 0.03f, -0.04f);
            trigger.radius = 0.28f;
            var socket = t.gameObject.AddComponent<XRSocketInteractor>();
            socket.attachTransform = attach;
            socket.interactionLayers = InteractionLayerMask.GetMask(WingLayerName);
            socket.showInteractableHoverMeshes = true;
            return socket;
        }
        var top = Slot("Slot_Spare", WingSlotHighY);
        var bottom = Slot("Slot_Damaged", WingSlotLowY);
        var ws = stand.gameObject.AddComponent<WingStand>();
        SetRefs(ws, ("topSocket", top), ("bottomSocket", bottom), ("sparePrefab", sparePrefab), ("wingParent", interactables));
        return ws;
    }

    // Wheel socket on an empty (rack slot / cart slot): Attach (identity), trigger, layer Wheel, optional size filter.
    static XRSocketInteractor SlotSocket(Transform slot, float radius, WheelInfo.WheelSize? size)
    {
        var attach = Group("Attach", slot);
        var trigger = slot.gameObject.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = radius;
        var socket = slot.gameObject.AddComponent<XRSocketInteractor>();
        socket.attachTransform = attach;
        socket.interactionLayers = InteractionLayerMask.GetMask(WheelLayerName);
        if (size.HasValue)
        {
            var filter = new SerializedObject(slot.gameObject.AddComponent<WheelSocketFilter>());
            filter.FindProperty("size").enumValueIndex = (int)size.Value;
            filter.ApplyModifiedPropertiesWithoutUndo();
        }
        return socket;
    }

    // TireWall: on each Grab_<Compound>_<Front|Rear> empty (top of a flat stack), an invisible grab target the size of
    // the top tyre (lying flat: 0.72 across, tyre width tall, centred half a width below the empty) that hands out a new
    // wheel. Plus a low box over the wall's footprint so you can't walk into the stacks.
    static void BuildTyreWall(Transform wall)
    {
        // Allocation (prompt 11): an empty-stack buzz / put-back thud source, a count per bay, a put-back volume per stack.
        var wallAudio = PitAudioSetup.AddSource(wall.gameObject, "SFX", 1f, 15f);
        var buzz = PitAudioSetup.Clip("error_006.ogg");
        var thud = PitAudioSetup.Clip("impactSoft_medium_000.ogg");
        var bays = new System.Collections.Generic.Dictionary<TyreCompound, float>();
        foreach (Transform grab in wall.Cast<Transform>().ToList())
        {
            if (!grab.name.StartsWith("Grab_")) continue;
            var parts = grab.name.Split('_');                       // Grab, <Compound>, <Front|Rear>
            var compound = (TyreCompound)System.Enum.Parse(typeof(TyreCompound), parts[1]);
            var size = parts[2] == "Front" ? WheelInfo.WheelSize.Front : WheelInfo.WheelSize.Rear;
            float width = size == WheelInfo.WheelSize.Front ? 0.32f : 0.405f;

            var target = Group("GrabTarget", grab);
            target.localPosition = new Vector3(0, -width / 2f, 0);   // top tyre centre; spawned wheel stands upright here
            AddBox(target, Vector3.zero, new Vector3(0.72f, width, 0.72f));
            var simple = target.gameObject.AddComponent<XRSimpleInteractable>();
            simple.interactionLayers = InteractionLayerMask.GetMask("Default");
            var spawnerC = target.gameObject.AddComponent<TyreStackSpawner>();
            var spawner = new SerializedObject(spawnerC);
            spawner.FindProperty("size").enumValueIndex = (int)size;
            spawner.FindProperty("compound").enumValueIndex = (int)compound;
            spawner.FindProperty("audioSource").objectReferenceValue = wallAudio;
            spawner.FindProperty("emptyBuzz").objectReferenceValue = buzz;
            spawner.ApplyModifiedPropertiesWithoutUndo();

            // Put-back: from above the top tyre down to the wall's collider top (0.65 m), where a dropped wheel falls.
            var back = Group("PutBack", grab);
            float top = target.position.y + 0.45f, bottom = 0.7f;
            back.position = new Vector3(target.position.x, (top + bottom) * 0.5f, target.position.z + 0.05f);
            back.rotation = Quaternion.identity;
            var trig = back.gameObject.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.size = new Vector3(0.75f, top - bottom, 0.85f);
            var ret = back.gameObject.AddComponent<TyreStackReturn>();
            SetRefs(ret, ("stack", spawnerC), ("audioSource", wallAudio), ("thud", thud));
            bays[compound] = bays.TryGetValue(compound, out var x0) ? (x0 + grab.position.x) * 0.5f : grab.position.x;
        }
        // Count on each bay's coloured header sign (face at z -10.91, y ~2.15..2.45): "x2" in white on the sign, F / R
        // underneath on the backing when uneven, facing the garage (+Z).
        foreach (var kv in bays)
        {
            var counter = Group("Count_" + kv.Key, wall);
            counter.SetPositionAndRotation(new Vector3(kv.Value, 2.3f, -10.895f), Quaternion.Euler(0, 180, 0));
            var sets = CountText("Sets", counter, new Vector3(0, 0.02f, 0), 1.7f, new Vector2(0.9f, 0.24f));
            var wheels = CountText("Wheels", counter, new Vector3(0, -0.22f, -0.04f), 0.75f, new Vector2(0.9f, 0.1f));
            var c = counter.gameObject.AddComponent<TyreBayCounter>();
            var so2 = new SerializedObject(c);
            so2.FindProperty("compound").enumValueIndex = (int)kv.Key;
            so2.ApplyModifiedPropertiesWithoutUndo();
            SetRefs(c, ("setsText", sets), ("wheelsText", wheels));
        }
        // Wall footprint: x +-4.18, z -0.6..0.42 (back panel to front), 0.65 m tall: blocks walking, and stays below
        // a freshly spawned upright front wheel (bottom at 0.70 m).
        AddBox(wall, new Vector3(0, 0.325f, -0.09f), new Vector3(8.36f, 0.65f, 1.02f));
    }

    static TMPro.TextMeshPro CountText(string name, Transform parent, Vector3 local, float size, Vector2 rect)
    {
        var tmp = new GameObject(name, typeof(TMPro.TextMeshPro)).GetComponent<TMPro.TextMeshPro>();
        tmp.transform.SetParent(parent, false);
        tmp.transform.localPosition = local;
        tmp.rectTransform.sizeDelta = rect;
        tmp.fontSize = size;
        tmp.fontStyle = TMPro.FontStyles.Bold;
        tmp.alignment = TMPro.TextAlignmentOptions.Center;
        tmp.enableWordWrapping = false;
        tmp.text = "";
        tmp.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return tmp;
    }

    // Pit board: "BOX: <COMPOUND>" on the timing stand's lane-facing screen (PitBoard_Screen empty = screen centre,
    // 1.76 x 0.96 m, 5 mm in front of it), facing the box (-Z). Lines: BOX +0.24, FRONT WING -0.06, LAST -0.30.
    static TMPro.TextMeshPro PitBoard(Transform screen)
    {
        var go = new GameObject("PitBoard", typeof(TMPro.TextMeshPro));
        go.transform.SetParent(screen, false);
        go.transform.SetPositionAndRotation(screen.position + Vector3.up * 0.24f, Quaternion.identity);
        var tmp = go.GetComponent<TMPro.TextMeshPro>();
        tmp.text = "BOX: MEDIUM";
        tmp.fontStyle = TMPro.FontStyles.Bold;
        tmp.alignment = TMPro.TextAlignmentOptions.Center;
        tmp.rectTransform.sizeDelta = new Vector2(1.7f, 0.4f);
        tmp.enableAutoSizing = true;          // "BOX: MEDIUM" just fits at 2.2; shrinks if a longer word ever comes
        tmp.fontSizeMin = 1.2f;
        tmp.fontSizeMax = 2.2f;
        return tmp;
    }

    // "FRONT WING" (orange) under the pit board's "BOX: ..." line; PitStrategy shows it while a damaged car comes in.
    static TMPro.TextMeshPro PitBoardWingLine(Transform screen)
    {
        var tmp = new GameObject("PitBoardWing", typeof(TMPro.TextMeshPro)).GetComponent<TMPro.TextMeshPro>();
        tmp.transform.SetParent(screen, false);
        tmp.transform.SetPositionAndRotation(screen.position + Vector3.up * -0.06f, Quaternion.identity);
        tmp.text = "FRONT WING";
        tmp.fontSize = 1.4f;
        tmp.fontStyle = TMPro.FontStyles.Bold;
        tmp.alignment = TMPro.TextAlignmentOptions.Center;
        tmp.color = new Color(1f, 0.5f, 0.05f);
        tmp.rectTransform.sizeDelta = new Vector2(1.7f, 0.25f);
        tmp.enabled = false;
        return tmp;
    }

    // Hub: drop the prefab's static wheel, add WheelAttach (identity), trigger r 0.35, socket (Wheel layer), the
    // front/rear filter and the WheelCorner.
    static WheelCorner WheelHub(Transform hub, string cornerName, WheelInfo.WheelSize size)
    {
        var old = new System.Collections.Generic.List<GameObject>();
        foreach (Transform c in hub) if (c.name.StartsWith("Wheel_")) old.Add(c.gameObject);
        foreach (var o in old) Object.DestroyImmediate(o);

        var attach = Group("WheelAttach", hub);
        var trigger = hub.gameObject.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.35f;

        var socket = hub.gameObject.AddComponent<XRSocketInteractor>();
        socket.attachTransform = attach;
        socket.interactionLayers = InteractionLayerMask.GetMask(WheelLayerName); // only wheels fit

        var filter = new SerializedObject(hub.gameObject.AddComponent<WheelSocketFilter>());
        filter.FindProperty("size").enumValueIndex = (int)size;
        filter.ApplyModifiedPropertiesWithoutUndo();

        var corner = hub.gameObject.AddComponent<WheelCorner>();
        var so = new SerializedObject(corner);
        so.FindProperty("cornerName").stringValue = cornerName;
        so.FindProperty("socket").objectReferenceValue = socket;
        so.ApplyModifiedPropertiesWithoutUndo();
        return corner;
    }

    // Wheel gun (2026-11-26 model): pistol grip at the origin, barrel +Z, nut socket r 0.083 at the front (tip z 0.20),
    // top carry handle 0.22-0.28 m above the grip (Attach_FrontGrip at its middle), a thin hose stub hanging below the
    // grip (no collider). Measured from the mesh: body x +-0.08, y 0.02-0.22, z -0.18..0.20; grip y -0.14..0.02.
    // Grab at the pistol grip, a second hand can hold the top handle (steadies it, doesn't steer it), 4 kg, a ring cue
    // for the nut, and a socket on its hook (Gun layer only) that it starts in, hanging by the top handle.
    static WheelGun WheelGun(Transform parent, Transform hook)
    {
        // Turned 90 deg (barrel +X, away from the rack) so the hook arm (along Z) runs through the handle loop.
        var gun = Spawn(PropModels + "WheelGun.fbx", parent, new Vector3(1.25f, GunHookY, -3.0f), Quaternion.Euler(0, 90, 0), "WheelGun");
        var body = AddBox(gun, new Vector3(0, 0.105f, -0.03f), new Vector3(0.15f, 0.17f, 0.29f));    // motor housing, top y 0.19
        var nose = AddBox(gun, new Vector3(0, 0.11f, 0.155f), new Vector3(0.166f, 0.166f, 0.09f));   // nut socket
        var grip = AddBox(gun, new Vector3(0, -0.06f, 0.025f), new Vector3(0.045f, 0.17f, 0.09f));   // pistol grip
        // Top handle: round bar along Z (r 0.018, centre y 0.259, z -0.07..0.10 with its end blocks). Only the bar gets a
        // box, so the loop under it (y 0.19-0.24) stays open for the hook arm.
        var handle = AddBox(gun, new Vector3(0, 0.26f, 0.015f), new Vector3(0.036f, 0.036f, 0.17f));

        var rb = gun.gameObject.AddComponent<Rigidbody>();
        rb.mass = 4f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        var gripAttach = Group("GripAttach", gun);       // origin = pistol grip, identity = barrel along the hand's forward
        var frontGrip = gun.Find("Attach_FrontGrip");     // second hand on the top handle
        var grab = gun.gameObject.AddComponent<XRGrabInteractable>();
        grab.interactionLayers = InteractionLayerMask.GetMask("Default", GunLayerName);
        grab.attachTransform = gripAttach;
        grab.secondaryAttachTransform = frontGrip;
        grab.selectMode = InteractableSelectMode.Multiple;
        // The first hand alone aims the gun; a second hand on the handle only holds it (no two-hand steering).
        var transformer = gun.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.Transformers.XRGeneralGrabTransformer>();
        transformer.allowTwoHandedRotation = UnityEngine.XR.Interaction.Toolkit.Transformers.XRGeneralGrabTransformer.TwoHandedRotationMode.FirstHandOnly;
        SetRefArray(grab, "m_StartingSingleGrabTransformers", transformer);
        SetRefArray(grab, "m_StartingMultipleGrabTransformers", transformer);
        grab.colliders.Add(body);
        grab.colliders.Add(nose);
        grab.colliders.Add(grip);
        grab.colliders.Add(handle);

        // Ring cue (5.5 cm radius) in the cue's local XY plane, i.e. around its forward axis = the nut's axle.
        var cue = new GameObject("NutCue", typeof(LineRenderer));
        cue.transform.SetParent(gun, false);
        var line = cue.GetComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = true;
        line.widthMultiplier = 0.005f;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.sharedMaterial = GetOrCreateMaterial("M_NutCue", new Color(1f, 0.85f, 0.1f));
        line.positionCount = 32;
        for (int i = 0; i < 32; i++)
        {
            float a = i * Mathf.PI * 2f / 32f;
            line.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.055f);
        }
        cue.SetActive(false);

        var wheelGun = gun.gameObject.AddComponent<WheelGun>();
        SetRefs(wheelGun, ("grab", grab), ("nozzle", gun.Find("Nozzle_Tip")), ("nutCue", cue.transform),
            ("statusLight", gun.Find("StatusLight").GetComponent<Renderer>()),
            ("lampOff", LampMaterial("Off")), ("lampAmber", LampMaterial("Amber")),
            ("lampGreen", LampMaterial("Green")), ("lampOrange", LampMaterial("Orange")));

        // Hook socket at the gun's hanging pose; only the Gun layer, so wheels/jacks never snap onto it.
        var hookSocket = Group("GunHookSocket", hook);
        hookSocket.SetPositionAndRotation(gun.position, gun.rotation);
        var hookAttach = Group("Attach", hookSocket);
        var trigger = hookSocket.gameObject.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0, 0.11f, 0.01f);   // the gun body's centre
        trigger.radius = 0.15f;
        var socket = hookSocket.gameObject.AddComponent<XRSocketInteractor>();
        socket.attachTransform = hookAttach;
        socket.interactionLayers = InteractionLayerMask.GetMask(GunLayerName);
        SetRefs(socket, ("m_StartingSelectedInteractable", grab));
        return wheelGun;
    }

    // ================================================================ jacks

    // Jack socket at a jack point's world pose: trigger r 0.3, Jack layer only, attach = jack origin (cradle contact).
    static XRSocketInteractor JackSocket(string name, Transform parent, Transform jackPoint)
    {
        var t = Group(name, parent);
        t.SetPositionAndRotation(jackPoint.position, jackPoint.rotation);
        var attach = Group("Attach", t);
        var trigger = t.gameObject.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.3f;
        var socket = t.gameObject.AddComponent<XRSocketInteractor>();
        socket.attachTransform = attach;
        socket.interactionLayers = InteractionLayerMask.GetMask(JackLayerName);
        socket.showInteractableHoverMeshes = true;
        t.gameObject.AddComponent<JackSocketFilter>();
        return socket;
    }

    // Heavy rolling jack: Rigidbody (25 kg, upright), box colliders, grab (Default + Jack) at the handle with the
    // floor constraint, and a lever on the handle grip that works only while the jack sits in its socket.
    static JackLever Jack(string model, Transform parent, Vector3 pos, Quaternion rot, string name,
                          Vector3 gripArm, Vector3 frameCenter, Vector3 frameSize, Vector3 wheel, float wheelRadius,
                          XRSocketInteractor socket, Vector3 centerOfMass)
    {
        var jack = Spawn(model, parent, pos, rot, name);
        Transform arm = null;
        foreach (Transform c in jack) if (c.name.StartsWith("Arm")) arm = c;
        Transform grip = null, cradle = null;
        foreach (Transform c in arm) { if (c.name.StartsWith("Handle_Grip")) grip = c; if (c.name.StartsWith("Cradle")) cradle = c; }

        grip.localPosition = gripArm;
        grip.localRotation = Quaternion.identity;
        PrefabUtility.RecordPrefabInstancePropertyModifications(grip);

        // Colliders: two wheel spheres + frame box (root), handle shaft (on the arm, ends short of the grip), lever box on the grip.
        var wheels = new Collider[2];
        for (int i = 0; i < 2; i++)
        {
            var s = jack.gameObject.AddComponent<SphereCollider>();
            s.center = new Vector3(i == 0 ? -wheel.x : wheel.x, wheel.y, wheel.z);
            s.radius = wheelRadius;
            wheels[i] = s;
        }
        var frame = AddBox(jack, frameCenter, frameSize);
        var shaft = Group("ShaftCollider", arm);
        shaft.localPosition = gripArm * 0.425f;
        shaft.localRotation = Quaternion.LookRotation(gripArm);
        var shaftBox = AddBox(shaft, Vector3.zero, new Vector3(0.06f, 0.06f, gripArm.magnitude * 0.85f));

        // Big handle volume (GrabZone layer: hands find it, physics ignores it): a box around the whole T-bar and a
        // capsule up the upper half of the shaft. It belongs to the handle interactable (lever / hand-off to the grab).
        int grabZone = LayerMask.NameToLayer(GrabZoneLayerName);
        grip.gameObject.layer = grabZone;
        var tbarZone = AddBox(grip, Vector3.zero, new Vector3(0.65f, 0.25f, 0.25f));
        var shaftZoneT = Group("ShaftGrabZone", arm);
        shaftZoneT.gameObject.layer = grabZone;
        shaftZoneT.localPosition = gripArm * 0.75f;
        shaftZoneT.localRotation = Quaternion.LookRotation(gripArm);
        var shaftZone = shaftZoneT.gameObject.AddComponent<CapsuleCollider>();
        shaftZone.direction = 2;                                                        // along the shaft (local Z)
        shaftZone.radius = 0.1f;
        shaftZone.height = gripArm.magnitude * 0.5f + 0.2f;

        var rb = jack.gameObject.AddComponent<Rigidbody>();
        rb.mass = 25f;
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        // Fixed inertia aligned with the jack (the automatic one is tilted by the diagonal shaft collider, which
        // makes the X/Z freeze act on tilted axes, so yawing would tip the jack over). ~25 kg over 1.7 m.
        rb.inertiaTensorRotation = Quaternion.identity;
        rb.inertiaTensor = new Vector3(6f, 6f, 0.5f);
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        // Pinned centre of mass: the grab volumes would otherwise shift the automatic one and change how it rolls.
        rb.automaticCenterOfMass = false;
        rb.centerOfMass = centerOfMass;

        // Grab attach = the handle grip's rest pose, but on the root so it doesn't swing with the arm.
        // The socket's attach gets the same offset, so a socketed jack has its origin (cradle) on the jack point
        // and stays put while the lever turns the arm.
        var grabAttach = Group("GrabAttach", jack);
        grabAttach.localPosition = jack.InverseTransformPoint(grip.position);
        socket.attachTransform.localPosition = grabAttach.localPosition;

        var grab = jack.gameObject.AddComponent<XRGrabInteractable>();
        grab.interactionLayers = InteractionLayerMask.GetMask("Default", JackLayerName); // hands use Default, sockets Jack
        grab.attachTransform = grabAttach;
        grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;           // heavy: pushes against things
        grab.throwOnDetach = false;
        grab.colliders.AddRange(wheels);
        grab.colliders.Add(frame);
        grab.colliders.Add(shaftBox);

        var floor = jack.gameObject.AddComponent<JackFloorConstraint>();
        SetRefs(floor, ("handleGrip", grabAttach));
        SetRefArray(grab, "m_StartingSingleGrabTransformers", floor);

        var lever = grip.gameObject.AddComponent<XRSimpleInteractable>();
        lever.interactionLayers = InteractionLayerMask.GetMask("Default");
        lever.colliders.Add(tbarZone);
        lever.colliders.Add(shaftZone);

        var jackLever = jack.gameObject.AddComponent<JackLever>();
        SetRefs(jackLever, ("jackGrab", grab), ("socket", socket), ("lever", lever), ("arm", arm), ("cradle", cradle),
            ("handleRenderer", arm.GetComponent<Renderer>()));
        SetRefs(socket.GetComponent<JackSocketFilter>(), ("allowedJack", grab));
        return jackLever;
    }

    // ================================================================ release light, release button, stop timer

    // ReleaseLight component on the light (lamps swap F1_Lamp_Off/Red/Green) + a mushroom RELEASE button on the -X face
    // of its post (post 9 cm square at x 5.2, z -1.55), 1.1 m up, facing the box. The button isn't static (its cap
    // moves), so it lives under INTERACTABLES.
    static ReleaseLight BuildReleaseLight(Transform lightT, PitBox box, Transform interactables)
    {
        const string lampMats = CarModels + "Materials/";
        var light = lightT.gameObject.AddComponent<ReleaseLight>();
        SetRefs(light, ("box", box),
            ("lampOff",   AssetDatabase.LoadAssetAtPath<Material>(lampMats + "F1_Lamp_Off.mat")),
            ("lampRed",   AssetDatabase.LoadAssetAtPath<Material>(lampMats + "F1_Lamp_Red.mat")),
            ("lampGreen", AssetDatabase.LoadAssetAtPath<Material>(lampMats + "F1_Lamp_Green.mat")));
        SetRefArray(light, "redLamps",   lightT.Find("Lamp_Red_L").GetComponent<Renderer>(),   lightT.Find("Lamp_Red_R").GetComponent<Renderer>());
        SetRefArray(light, "greenLamps", lightT.Find("Lamp_Green_L").GetComponent<Renderer>(), lightT.Find("Lamp_Green_R").GetComponent<Renderer>());

        var matDark = GetOrCreateMaterial("M_ButtonBase", new Color(0.05f, 0.05f, 0.05f));
        var root = Group("ReleaseButton", interactables);
        // Mounting box on the post face (x 5.155), then the button facing -X: local +Y (press axis) = world -X.
        Box("Mount", root, new Vector3(5.125f, 1.1f, -1.55f), new Vector3(0.06f, 0.24f, 0.2f), matDark);
        var button = Group("Button", root);
        button.SetPositionAndRotation(new Vector3(5.095f, 1.1f, -1.55f), Quaternion.Euler(0, 0, 90));
        Cylinder("Collar", button, new Vector3(0, 0.015f, 0), 0.14f, 0.03f, matDark);
        var cap = Group("Cap", button);
        Cylinder("Stem", cap, new Vector3(0, 0.045f, 0), 0.05f, 0.04f, matDark);
        Cylinder("Mushroom", cap, new Vector3(0, 0.08f, 0), 0.12f, 0.04f, GetOrCreateMaterial("M_ReleaseButton", new Color(0.1f, 0.8f, 0.2f)));
        AddBox(button, new Vector3(0, 0.05f, 0), new Vector3(0.14f, 0.1f, 0.14f));
        button.gameObject.AddComponent<XRSimpleInteractable>();
        var press = button.gameObject.AddComponent<ReleaseButton>();
        SetRefs(press, ("box", box), ("cap", cap));

        // Label on the post above the button, readable from the box (-X side).
        var label = new GameObject("Label", typeof(TMPro.TextMeshPro)).GetComponent<TMPro.TextMeshPro>();
        label.transform.SetParent(root, false);
        label.transform.SetPositionAndRotation(new Vector3(5.09f, 1.3f, -1.55f), Quaternion.Euler(0, 90, 0));
        label.text = "RELEASE";
        label.fontSize = 0.7f;
        label.fontStyle = TMPro.FontStyles.Bold;
        label.alignment = TMPro.TextAlignmentOptions.Center;
        label.rectTransform.sizeDelta = new Vector2(0.4f, 0.1f);
        return light;
    }

    // Stop timer on SYSTEMS + its screens: TV_RaceMap (+X garage wall) gets the live timer text, a results panel sits
    // behind it on the same wall, and the pit board gets a "LAST 19.2 s" line under "BOX: <COMPOUND>".
    static PitStopTimer BuildStopTimer(Transform systems, PitBox box, Transform equipment, Transform pitBoardScreen)
    {
        var timer = new GameObject("PitStopTimer").AddComponent<PitStopTimer>();
        timer.transform.SetParent(systems, false);

        // TV (1.6 x 0.9 on the +X wall): text 2 cm in front of it.
        var tv = ScreenText("TV_Text", equipment, TvCentre + ScreenFacing() * 0.02f, new Vector2(1.5f, 0.85f), 3.2f,
                            TMPro.TextAlignmentOptions.Center);
        tv.text = "--:--.-";

        // Results list: second dark panel further back on the same wall, same angle.
        var resultsPanel = Flat("ResultsPanel", equipment, ResultsCentre, new Vector2(2.3f, 1.25f), matScreen, WallScreenRotation());
        GameObjectUtility.SetStaticEditorFlags(resultsPanel, (StaticEditorFlags)~0);   // made after the environment static pass
        var results = ScreenText("Results_Text", equipment, ResultsCentre + ScreenFacing() * 0.02f, new Vector2(2.15f, 1.12f), 1.05f,
                                 TMPro.TextAlignmentOptions.TopLeft);
        results.enableAutoSizing = true;
        results.fontSizeMin = 0.6f;
        results.fontSizeMax = 1.05f;
        results.text = "LAST STOPS";

        // Pit board bottom line (screen y 1.42..2.38; "BOX" at +0.24, "FRONT WING" at -0.06 from the centre).
        var last = new GameObject("PitBoardLast", typeof(TMPro.TextMeshPro)).GetComponent<TMPro.TextMeshPro>();
        last.transform.SetParent(pitBoardScreen, false);
        last.transform.SetPositionAndRotation(pitBoardScreen.position + Vector3.up * -0.30f, Quaternion.identity);
        last.fontSize = 1.2f;
        last.fontStyle = TMPro.FontStyles.Bold;
        last.alignment = TMPro.TextAlignmentOptions.Center;
        last.rectTransform.sizeDelta = new Vector2(1.7f, 0.3f);
        last.text = "";

        SetRefs(timer, ("box", box), ("tvText", tv), ("pitBoardLastText", last), ("resultsText", results));
        return timer;
    }

    // ================================================================ sound

    // AudioSources (routed to the PitStop mixer) on the things that make the sound, plus PitAudio on SYSTEMS wired to the
    // existing events. 3D everywhere except the stop chime (2D) and the track bed (2D); the crowd is mostly 3D from the
    // grandstand so it comes from that side, quiet and low-passed. Clips: Kenney CC0, OpenGameArt CC0, or generated
    // (ArtSource/Audio/generate_sfx.py); see ASSETS.md.
    static void BuildAudio(Transform systems, PitBox box, PitCarController[] carList, WheelGun gun, JackLever frontJack, JackLever rearJack,
                           XRSocketInteractor frontSocket, XRSocketInteractor rearSocket, ReleaseLight light, Transform button,
                           PitStopTimer timer, Transform tv)
    {
        var root = Group("PitAudio", systems);
        var pitAudio = root.gameObject.AddComponent<PitAudio>();

        var gunLoop = PitAudioSetup.AddSource(gun.gameObject, "SFX", 0.6f, 15f);
        var gunShot = PitAudioSetup.AddSource(gun.gameObject, "SFX", 0.6f, 15f);
        var frontShot = PitAudioSetup.AddSource(frontJack.gameObject, "SFX", 0.6f, 15f);
        var rearShot = PitAudioSetup.AddSource(rearJack.gameObject, "SFX", 0.6f, 15f);
        var frontRattle = PitAudioSetup.AddSource(frontJack.gameObject, "SFX", 0.6f, 12f, volume: 0f);
        var rearRattle = PitAudioSetup.AddSource(rearJack.gameObject, "SFX", 0.6f, 12f, volume: 0f);
        var lightSrc = PitAudioSetup.AddSource(light.gameObject, "SFX", 2f, 30f);
        var buttonSrc = PitAudioSetup.AddSource(button.gameObject, "SFX", 0.5f, 12f);
        var engines = new Object[carList.Length];                                              // small Doppler for the pass-by
        for (int i = 0; i < carList.Length; i++) engines[i] = PitAudioSetup.AddSource(carList[i].gameObject, "Car", 4f, 150f, doppler: 0.3f);
        var chime = PitAudioSetup.AddSource(tv.gameObject, "SFX", 1f, 30f, spatial: 0f);

        // Ambience: track bed everywhere (2D), crowd from the grandstand side.
        var track = Group("Ambience_Track", root);
        PitAudioSetup.AddSource(track.gameObject, "Ambience", 1f, 100f, spatial: 0f,
            loopClip: PitAudioSetup.Clip("track_distant_loop.wav"), volume: 0.25f);
        var crowd = Group("Ambience_Crowd", root);
        crowd.position = new Vector3(0, 3f, 30f);                     // middle of the grandstand (rows z 27..33)
        PitAudioSetup.AddSource(crowd.gameObject, "Ambience", 25f, 300f, spatial: 0.6f,
            loopClip: PitAudioSetup.Clip("crowd_shouting_0.ogg"), volume: 0.3f);
        crowd.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 1800f;   // distant, softer

        SetRefArray(pitAudio, "engines", engines);
        SetRefs(pitAudio, ("box", box), ("gun", gun), ("gunNozzle", gun.transform.Find("Nozzle_Tip")),
            ("releaseLight", light), ("releaseButton", button.GetComponent<XRSimpleInteractable>()), ("timer", timer),
            ("gunLoop", gunLoop), ("gunShot", gunShot), ("lightSource", lightSrc), ("buttonSource", buttonSrc),
            ("chimeSource", chime),
            ("gunWhine", PitAudioSetup.Clip("gun_whine_loop.wav")), ("gunBrrap", PitAudioSetup.Clip("gun_brrap.wav")),
            ("jackLifted", PitAudioSetup.Clip("impactMetal_heavy_000.ogg")), ("jackLowered", PitAudioSetup.Clip("impactMetal_medium_001.ogg")),
            ("jackSeat", PitAudioSetup.Clip("impactMetal_light_002.ogg")), ("jackRattleLoop", PitAudioSetup.Clip("jack_rattle_loop.wav")),
            ("greenBeep", PitAudioSetup.Clip("confirmation_001.ogg")), ("buttonClick", PitAudioSetup.Clip("click_002.ogg")),
            ("unsafeBuzzer", PitAudioSetup.Clip("error_006.ogg")), ("stopChime", PitAudioSetup.Clip("bong_001.ogg")),
            ("engineLoop", PitAudioSetup.Clip("engine_limiter_loop.wav")));
        SetRefArray(pitAudio, "jacks", frontJack, rearJack);
        SetRefArray(pitAudio, "jackSockets", frontSocket, rearSocket);
        SetRefArray(pitAudio, "jackShot", frontShot, rearShot);
        SetRefArray(pitAudio, "jackRattle", frontRattle, rearRattle);
    }

    // Direction the +X wall screens face: away from the wall (-X), turned ScreenYaw toward the opening (+Z).
    static Vector3 ScreenFacing() => new Vector3(-Mathf.Cos(ScreenYaw * Mathf.Deg2Rad), 0, Mathf.Sin(ScreenYaw * Mathf.Deg2Rad));

    // Quads and TextMeshPro read from their -Z side, so look along the opposite of the facing direction.
    static Quaternion WallScreenRotation() => Quaternion.LookRotation(-ScreenFacing());

    // TextMeshPro on a +X wall screen, facing the box.
    static TMPro.TextMeshPro ScreenText(string name, Transform parent, Vector3 pos, Vector2 size, float fontSize,
                                        TMPro.TextAlignmentOptions align)
    {
        var tmp = new GameObject(name, typeof(TMPro.TextMeshPro)).GetComponent<TMPro.TextMeshPro>();
        tmp.transform.SetParent(parent, false);
        tmp.transform.SetPositionAndRotation(pos, WallScreenRotation());
        tmp.fontSize = fontSize;
        tmp.fontStyle = TMPro.FontStyles.Bold;
        tmp.alignment = align;
        tmp.color = Color.white;
        tmp.rectTransform.sizeDelta = size;
        return tmp;
    }

    // ================================================================ debug panel (dev tool, remove later)

    // Pedestal just inside our garage opening with five buttons and a two-line status label.
    static void BuildDebugPanel(Transform systems, PitBox box, ReleaseLight light, TireRackFiller rack, PitStrategy strategy,
                                UsedTireCart cart, WingStand wingStand, CrewTasks tasks)
    {
        var root = Group("PitDebugPanel", systems);
        root.position = new Vector3(-2.0f, 0, -4.4f);   // garage side, clear of the rack, cart and anchors

        var matPanel = GetOrCreateMaterial("M_DebugPanel", new Color(0.15f, 0.15f, 0.17f));
        Box("Pedestal", root, new Vector3(0, 0.4f, 0), new Vector3(1.64f, 0.8f, 0.35f), matPanel);

        // Top plate tilted 30 deg toward the lane (+Z), so it faces someone standing in front of it.
        var plate = Group("Top", root);
        plate.localPosition = new Vector3(0, 0.97f, 0);
        plate.localRotation = Quaternion.Euler(30, 0, 0);
        Box("Plate", plate, new Vector3(0, -0.02f, 0), new Vector3(1.76f, 0.04f, 0.45f), matPanel);

        // Viewed from the lane (looking -Z), +X is on the left: SEND CAR, RELEASE, FILL RACK, CALL, EMPTY CART, DAMAGE,
        // FLAP, DEBRIS (crew tasks practice).
        var send    = Button("Button_SendCar",   plate, new Vector3( 0.77f, 0, 0.08f), "SEND CAR",   GetOrCreateMaterial("M_ButtonGreen",  new Color(0.1f, 0.75f, 0.2f)),  out _);
        var release = Button("Button_Release",   plate, new Vector3( 0.55f, 0, 0.08f), "RELEASE",    GetOrCreateMaterial("M_ButtonRed",    new Color(0.85f, 0.1f, 0.1f)),  out _);
        var fill    = Button("Button_FillRack",  plate, new Vector3( 0.33f, 0, 0.08f), "FILL RACK",  GetOrCreateMaterial("M_ButtonBlue",   new Color(0.15f, 0.4f, 0.95f)), out _);
        var call    = Button("Button_Call",      plate, new Vector3( 0.11f, 0, 0.08f), "CALL: ---",  GetOrCreateMaterial("M_ButtonYellow", new Color(0.95f, 0.8f, 0.1f)),  out var callLabel);
        var empty   = Button("Button_EmptyCart", plate, new Vector3(-0.11f, 0, 0.08f), "EMPTY CART", GetOrCreateMaterial("M_ButtonGrey",   new Color(0.55f, 0.55f, 0.6f)), out _);
        var damage  = Button("Button_Damage",    plate, new Vector3(-0.33f, 0, 0.08f), "DAMAGE: OFF", GetOrCreateMaterial("M_ButtonOrange", new Color(1f, 0.5f, 0.05f)), out var damageLabel);
        var flapB   = Button("Button_Flap",      plate, new Vector3(-0.55f, 0, 0.08f), "FLAP CALL",  GetOrCreateMaterial("M_ButtonYellow", new Color(0.95f, 0.8f, 0.1f)),  out _);
        var debrisB = Button("Button_Debris",    plate, new Vector3(-0.77f, 0, 0.08f), "DEBRIS",     GetOrCreateMaterial("M_ButtonGrey",   new Color(0.55f, 0.55f, 0.6f)), out _);
        var status  = Label("StatusLabel", plate, new Vector3(0, 0.005f, -0.165f), "CAR: ---", 0.4f, new Vector2(1.65f, 0.12f));
        status.enableAutoSizing = true;                 // "CAR: STOPPED  LIGHT: RED (FR LOOSE)" is long
        status.fontSizeMin = 0.25f;
        status.fontSizeMax = 0.4f;

        var panel = root.gameObject.AddComponent<PitDebugPanel>();
        SetRefs(panel, ("tasks", tasks), ("flapButton", flapB.GetComponent<XRSimpleInteractable>()), ("flapCap", flapB.Find("Cap")),
            ("debrisButton", debrisB.GetComponent<XRSimpleInteractable>()), ("debrisCap", debrisB.Find("Cap")));
        SetRefs(panel, ("wingStand", wingStand), ("damageButton", damage.GetComponent<XRSimpleInteractable>()),
            ("damageCap", damage.Find("Cap")), ("damageLabel", damageLabel));
        SetRefs(panel, ("box", box), ("releaseLight", light), ("rack", rack), ("strategy", strategy), ("cart", cart),
            ("sendButton", send.GetComponent<XRSimpleInteractable>()), ("releaseButton", release.GetComponent<XRSimpleInteractable>()),
            ("fillButton", fill.GetComponent<XRSimpleInteractable>()), ("callButton", call.GetComponent<XRSimpleInteractable>()),
            ("emptyButton", empty.GetComponent<XRSimpleInteractable>()),
            ("sendCap", send.Find("Cap")), ("releaseCap", release.Find("Cap")), ("fillCap", fill.Find("Cap")),
            ("callCap", call.Find("Cap")), ("emptyCap", empty.Find("Cap")), ("statusLabel", status), ("callLabel", callLabel));
    }

    // Chunky push button: dark base + coloured cap (child "Cap" dips when pressed) + label behind it.
    static Transform Button(string name, Transform parent, Vector3 localPos, string text, Material capMat, out TMPro.TextMeshPro label)
    {
        var button = Group(name, parent);
        button.localPosition = localPos;
        var baseBox = Box("Base", button, new Vector3(0, 0.0125f, 0), new Vector3(0.2f, 0.025f, 0.2f), GetOrCreateMaterial("M_ButtonBase", new Color(0.05f, 0.05f, 0.05f)));
        Object.DestroyImmediate(baseBox.GetComponent<Collider>());
        var cap = Group("Cap", button);
        var capMesh = Box("CapMesh", cap, new Vector3(0, 0.05f, 0), new Vector3(0.15f, 0.06f, 0.15f), capMat);
        Object.DestroyImmediate(capMesh.GetComponent<Collider>());

        // One collider on the button root covers base + cap; select (grip/trigger or poke) = press.
        AddBox(button, new Vector3(0, 0.045f, 0), new Vector3(0.2f, 0.09f, 0.2f));
        button.gameObject.AddComponent<XRSimpleInteractable>();
        label = Label(name + "_Label", parent, localPos + new Vector3(0, 0.005f, -0.15f), text, 0.24f, new Vector2(0.21f, 0.06f));
        return button;
    }

    // TextMeshPro lying on the plate, readable from the front (+Z side).
    static TMPro.TextMeshPro Label(string name, Transform parent, Vector3 localPos, string text, float fontSize, Vector2 size)
    {
        var go = new GameObject(name, typeof(TMPro.TextMeshPro));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(90, 180, 0);
        var tmp = go.GetComponent<TMPro.TextMeshPro>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = TMPro.FontStyles.Bold;
        tmp.alignment = TMPro.TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.rectTransform.sizeDelta = size;
        return tmp;
    }

    // ================================================================ player: hip holster

    // Hip holster under the XR Origin: follows the body (HipHolster), socket for the gun only (Gun layer), hover
    // preview on, the gun hanging barrel-down / slightly forward with the grip toward the front, and a thin dark clip.
    static void BuildHolster(Transform rig, WheelGun gun)
    {
        var holster = Group("HipHolster", rig);
        holster.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");            // teleport rays pass through
        var socketT = Group("Socket", holster);
        socketT.gameObject.layer = holster.gameObject.layer;
        var attach = Group("Attach", socketT);
        // Upright like on the hook: top handle up (~1.2 m, easy to reach), barrel forward and tipped 20 deg down,
        // pistol grip at hip height, hose stub hanging along the thigh. (The 2026-11-26 gun is 0.61 m tall with its
        // handle and hose; hung barrel-down like the old one, the hose would stick 0.33 m out in front of the hip.)
        attach.localRotation = Quaternion.Euler(20f, 0, 0);
        var trigger = socketT.gameObject.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0, 0.1f, 0);       // around the gun body above the grip
        trigger.radius = 0.14f;
        var socket = socketT.gameObject.AddComponent<XRSocketInteractor>();
        socket.attachTransform = attach;
        socket.interactionLayers = InteractionLayerMask.GetMask(GunLayerName);
        socket.showInteractableHoverMeshes = true;

        var matClip = GetOrCreateMaterial("M_ButtonBase", new Color(0.05f, 0.05f, 0.05f));
        var clip = Box("Clip", holster, new Vector3(0, 0.1f, -0.2f), new Vector3(0.05f, 0.16f, 0.015f), matClip);   // behind the gun
        Object.DestroyImmediate(clip.GetComponent<Collider>());
        var strap = Box("Strap", holster, new Vector3(0, 0.17f, -0.12f), new Vector3(0.06f, 0.015f, 0.16f), matClip);
        Object.DestroyImmediate(strap.GetComponent<Collider>());

        var hip = holster.gameObject.AddComponent<HipHolster>();
        SetRefs(hip, ("rig", rig), ("head", rig.GetComponentInChildren<Camera>().transform), ("socket", socket));
    }

    // The starter rig's near-far sphere casters only look at the Default physics layer; add GrabZone so hands can grab
    // the jack handle volumes and a holstered gun.
    static void AddGrabZoneToHandCasters(GameObject rig)
    {
        int bit = 1 << LayerMask.NameToLayer(GrabZoneLayerName);
        foreach (var c in rig.GetComponentsInChildren<Component>(true))
        {
            if (c == null || c.GetType().Name != "SphereInteractionCaster") continue;
            var so = new SerializedObject(c);
            var mask = so.FindProperty("m_PhysicsLayerMask");
            mask.intValue |= bit;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }
    }

    // ================================================================ options menu + settings

    // Settings appliers + the Options menu (left Menu button / Esc). RigSettings on the XR Origin (sticks, turn, move,
    // vignette, seated, haptics), AudioSettingsApplier on PitAudio (mixer volumes), WorldSettings on SYSTEMS (garage
    // lights, brightness, debug panel). The comfort vignette is the starter assets' TunnelingVignette under the camera.
    static void BuildOptions(Transform systems, GameObject rig, Transform environment)
    {
        var cam = rig.GetComponentInChildren<Camera>();
        var vignette = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(VignettePrefab), cam.transform))
            .GetComponent<UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort.TunnelingVignetteController>();
        var move = rig.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement.ContinuousMoveProvider>();
        var smoothTurn = rig.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning.ContinuousTurnProvider>();
        foreach (var provider in new UnityEngine.XR.Interaction.Toolkit.Locomotion.LocomotionProvider[] { move, smoothTurn })
            vignette.locomotionVignetteProviders.Add(new UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort.LocomotionVignetteProvider
                { locomotionProvider = provider, enabled = true });
        PrefabUtility.RecordPrefabInstancePropertyModifications(vignette);
        vignette.gameObject.SetActive(false);   // Off by default (GameSettings.Vignette)

        var controllers = rig.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets.ControllerInputActionManager>(true);
        var rigSettings = rig.AddComponent<RigSettings>();
        rig.AddComponent<UIHaptics>();   // hover tick + press pulse on the canvas panels (XRI has none for uGUI)
        SetRefs(rigSettings, ("origin", rig.GetComponent<Unity.XR.CoreUtils.XROrigin>()),
            ("leftController", System.Array.Find(controllers, c => c.name == "Left Controller")),
            ("rightController", System.Array.Find(controllers, c => c.name == "Right Controller")),
            ("snapTurn", rig.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning.SnapTurnProvider>()),
            ("smoothTurn", smoothTurn), ("move", move), ("vignette", vignette),
            ("inputActions", rig.GetComponent<UnityEngine.XR.Interaction.Toolkit.Inputs.InputActionManager>()));
        SetRefArray(rigSettings, "haptics", rig.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics.HapticImpulsePlayer>(true));

        var audio = systems.Find("PitAudio").gameObject.AddComponent<AudioSettingsApplier>();
        SetRefs(audio, ("mixer", PitAudioSetup.EnsureMixer()));

        var world = Group("WorldSettings", systems).gameObject.AddComponent<WorldSettings>();   // organizers stay empty
        SetRefs(world, ("garages", environment.Find("Garages")), ("garagePalette", EnvMaterial("ENV_Palette_Garage")),
            ("garageGlow", EnvMaterial("ENV_Glow_Garage")), ("sun", GameObject.Find("Directional Light").GetComponent<Light>()),
            ("debugPanel", systems.Find("PitDebugPanel").gameObject));

        // Menu click / audio test sound: SFX group, 2D, keeps playing while the game (and AudioListener) is paused.
        var click = Group("MenuClick", systems).gameObject;
        var clickSource = PitAudioSetup.AddSource(click, "SFX", 1f, 10f, spatial: 0f);
        clickSource.clip = PitAudioSetup.Clip("click_002.ogg");
        clickSource.playOnAwake = false;
        clickSource.ignoreListenerPause = true;
        var menu = OptionsMenuBuilder.Build(systems, cam, rigSettings, clickSource);
        // Sample line for the Radio voice slider: Voice group, keeps playing while the game is paused.
        var voiceTest = Group("VoiceTest", menu.transform).gameObject;
        var voiceTestSource = PitAudioSetup.AddSource(voiceTest, "Voice", 1f, 10f, spatial: 0f);
        voiceTestSource.clip = VoiceLineTools.EnsureBank().Get("radio_check");
        voiceTestSource.playOnAwake = false;
        voiceTestSource.ignoreListenerPause = true;
        SetRefs(menu, ("voiceTestSource", voiceTestSource));
        menu.transform.Find("MenuRoot").gameObject.SetActive(false);
    }

    // ================================================================ player area

    static void BuildPlayArea(Transform player)
    {
        var area = Group("PlayArea", player);

        // Teleport only onto our garage floor + our box: invisible colliders 2 mm above the floor,
        // so teleport rays land on them first. The garage part runs from the cabinets (x -5.25) to the +X wall (5.85).
        var tp = Group("TeleportArea", area).gameObject;
        // Garage part ends at z -9.9, just in front of the TireWall (its bays stay within reach from there).
        var garageZone = AddBox(tp.transform, new Vector3(0.3f, -0.008f, -6.95f), new Vector3(11.1f, 0.02f, 5.9f)); // z -9.9..-4
        var boxZone    = AddBox(tp.transform, new Vector3(0, -0.008f, -0.5f),  new Vector3(14f, 0.02f, 7f));    // x -7..7, z -4..3
        var tpArea = tp.AddComponent<TeleportationArea>();
        tpArea.interactionLayers = InteractionLayerMask.GetMask("Teleport");
        tpArea.colliders.Add(garageZone);
        tpArea.colliders.Add(boxZone);

        // Anchors ~1 m outside each wheel, facing it.
        var anchors = Group("TeleportAnchors", area);
        Spawn(AnchorPrefab, anchors, new Vector3( 1.75f, 0,  1.9f), Quaternion.Euler(0, 180, 0), "Anchor_FL");
        Spawn(AnchorPrefab, anchors, new Vector3( 1.75f, 0, -1.9f), Quaternion.identity,          "Anchor_FR");
        Spawn(AnchorPrefab, anchors, new Vector3(-1.75f, 0,  1.9f), Quaternion.Euler(0, 180, 0), "Anchor_RL");
        Spawn(AnchorPrefab, anchors, new Vector3(-1.75f, 0, -1.9f), Quaternion.identity,          "Anchor_RR");

        // Invisible walls so continuous move can't leave the play area (Ignore Raycast: teleport rays pass through).
        var bounds = Group("Boundary", area);
        Boundary("Boundary_FastLane", bounds, new Vector3(0, 1, 3.25f),     new Vector3(15.1f, 2, 0.1f));
        Boundary("Boundary_West",     bounds, new Vector3(-7.55f, 1, -4.4f), new Vector3(0.1f, 2, 15.4f));
        Boundary("Boundary_East",     bounds, new Vector3( 7.55f, 1, -4.4f), new Vector3(0.1f, 2, 15.4f));
    }

    static void Boundary(string name, Transform parent, Vector3 center, Vector3 size)
    {
        var go = Group(name, parent).gameObject;
        go.layer = LayerMask.NameToLayer("Ignore Raycast");
        AddBox(go.transform, center, size);
    }

    // ================================================================ performance (Quest)

    // Shadows (baked lighting, Subtractive): static scenery casts into the lightmaps (free at runtime); once merged at load
    // it no longer casts realtime shadows (StaticMeshCombiner). Far pieces don't receive realtime shadows (no dynamic
    // object comes near them); flat things (floors, quads, text) never cast. See Docs/PERFORMANCE.md.
    static void TrimShadows(Transform environment)
    {
        void Off(Renderer r, bool receiveToo)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (receiveToo) r.receiveShadows = false;
        }
        // Quest only: far scenery doesn't receive realtime shadows. On PC everything receives (BuildPlatform).
        if (BuildPlatform.IsQuest)
        {
            foreach (var group in new[] { "NeighbourBoxes", "Grandstand", "Track", "PitWall" })
                foreach (var r in environment.Find(group).GetComponentsInChildren<Renderer>(true)) r.receiveShadows = false;
            foreach (var r in environment.Find("Garages").GetComponentsInChildren<Renderer>(true))
                if (!r.name.StartsWith("Garage_Ours")) r.receiveShadows = false;
        }
        foreach (var r in environment.Find("PitLane").GetComponentsInChildren<Renderer>(true)) Off(r, false);   // floor + markings
        // Dev panel, teleport anchor discs, release button, holster clip/strap, gun status ring: small, not worth a
        // shadow-pass draw each.
        foreach (var name in new[] { "--- SYSTEMS ---/PitDebugPanel", "--- PLAYER ---/PlayArea", "--- INTERACTABLES ---/ReleaseButton",
                                     "--- PLAYER ---/XR Origin (XR Rig)/HipHolster" })
            foreach (var r in GameObject.Find(name).GetComponentsInChildren<Renderer>(true)) Off(r, false);
        foreach (var f in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            if (f.sharedMesh != null && f.sharedMesh.name == "Quad") Off(f.GetComponent<Renderer>(), false);
        Off(GameObject.Find("--- INTERACTABLES ---/WheelGun/StatusLight").GetComponent<Renderer>(), false);
        foreach (var t in Object.FindObjectsByType<TMPro.TextMeshPro>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Off(t.GetComponent<Renderer>(), true);
    }

    // ================================================================ lighting (baked, see Docs/PERFORMANCE.md "Lighting setup")

    // Scene lighting settings (asset Assets/Settings/PitStop_Lighting.lighting, re-tuned on every build): baked GI only,
    // Subtractive, GPU lightmapper, 10 texels/m, one 1024 atlas, compressed, 32/128 samples, 2 bounces, subtle AO,
    // non-directional (cheapest on Quest). PC: 20 texels/m, 2048 atlases, 64/1024/512 samples, OIDN, HQ compression.
    static void SetupLightingSettings()
    {
        var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingSettingsPath);
        if (ls == null)
        {
            ls = new LightingSettings { name = "PitStop_Lighting" };
            AssetDatabase.CreateAsset(ls, LightingSettingsPath);
        }
        ls.bakedGI = true;
        ls.realtimeGI = false;
        ls.mixedBakeMode = MixedLightingMode.Subtractive;
        ls.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
        // Quest: 10 texels/m in one 1024 atlas (~0.8M texels): fewer lightmaps = fewer merged draws (StaticMeshCombiner
        // splits by lightmap); Unity's default repacking split it into three 512s to save memory.
        // PC (BuildPlatform): 20 texels/m, 2048 atlases (sharper contact shadows; memory is no issue on the PC).
        ls.lightmapResolution = BuildPlatform.IsQuest ? 10f : 20f;
        ls.lightmapMaxSize = BuildPlatform.IsQuest ? 1024 : 2048;
        ls.lightmapPackingMode = LightingSettings.LightmapPackingMode.Custom;
        ls.repackUnderutilizedLightmaps = false;
        ls.lightmapPadding = 2;
        // PC (2026-12-02 playtest: blotchy patches on the garage walls and floor): the garage is lit mostly by bounced
        // light, and 128 indirect samples at 20 texels/m left noise the denoiser smeared into blotches. PC bakes with
        // 8x the indirect samples, explicit OIDN denoising + a light Gaussian on indirect, and high-quality compression.
        bool pc = !BuildPlatform.IsQuest;
        ls.lightmapCompression = pc ? LightmapCompression.HighQuality : LightmapCompression.NormalQuality;
        ls.directSampleCount = pc ? 64 : 32;
        ls.indirectSampleCount = pc ? 1024 : 128;
        ls.environmentSampleCount = pc ? 512 : 128;
        if (pc)
        {
            ls.filteringMode = LightingSettings.FilterMode.Advanced;
            ls.denoiserTypeDirect = LightingSettings.DenoiserType.OpenImage;
            ls.denoiserTypeIndirect = LightingSettings.DenoiserType.OpenImage;
            ls.denoiserTypeAO = LightingSettings.DenoiserType.OpenImage;
            ls.filterTypeDirect = LightingSettings.FilterType.None;
            ls.filterTypeIndirect = LightingSettings.FilterType.Gaussian;
            ls.filteringGaussianRadiusIndirect = 1f;
            ls.filterTypeAO = LightingSettings.FilterType.None;
        }
        else ls.filteringMode = LightingSettings.FilterMode.Auto;
        ls.maxBounces = 2;
        ls.ao = true;
        ls.aoMaxDistance = 0.6f;
        ls.aoExponentIndirect = 0.6f;     // subtle
        ls.aoExponentDirect = 0f;
        ls.directionalityMode = LightmapsMode.NonDirectional;
        ls.autoGenerate = false;
        EditorUtility.SetDirty(ls);
        Lightmapping.lightingSettings = ls;
    }

    // Light probes for everything that moves: a 1.5 m grid over our garage, box and the fast-lane edge at 0.4 and 1.6 m
    // (wheels, jacks, gun, wing, the car while stopped), a coarser grid over the car's S-curves and a sparse line along
    // the fast lane for the drive in/out. Kept out of walls, cabinets and the tyre wall (a probe inside geometry is dark).
    // Plus baked box-projected reflection probes in our garage and over the box.
    static void BuildLightProbes(Transform lighting)
    {
        var points = new System.Collections.Generic.List<Vector3>();
        foreach (float y in new[] { 0.4f, 1.6f })
        {
            for (float x = -5.25f; x <= 5.26f; x += 1.5f)
                for (float z = -9.25f; z <= 4.26f; z += 1.5f) points.Add(new Vector3(x, y, z));
            for (float x = -12f; x <= 12.01f; x += 3f)
            {
                foreach (float z in new[] { 5.75f, 7.5f }) points.Add(new Vector3(x, y, z));
                if (Mathf.Abs(x) > 6.5f) foreach (float z in new[] { -2.5f, 0f, 2.5f }) points.Add(new Vector3(x, y, z));
            }
            for (float x = -72f; x <= 72.01f; x += 6f)
                if (Mathf.Abs(x) > 12.5f) points.Add(new Vector3(x, y, 6.5f));
        }
        var group = Group("LightProbes", lighting).gameObject.AddComponent<LightProbeGroup>();
        group.probePositions = points.ToArray();

        ReflectionProbe("ReflectionProbe_Garage", lighting, new Vector3(0, 2.25f, -8f), new Vector3(11.8f, 4.5f, 8f));
        ReflectionProbe("ReflectionProbe_Box", lighting, new Vector3(0, 2f, 0.5f), new Vector3(16f, 4f, 9f));
    }

    // PC only: a global Volume with Assets/Settings/PC_PostProcess.asset (re-tuned on every build): neutral tonemapping,
    // mild bloom so lamps, screens, the garage light strips and the gun status light glow, slight contrast/saturation.
    // No motion blur, depth of field, vignette, chromatic aberration or film grain (VR comfort).
    static void BuildPostProcessing(Transform lighting)
    {
        const string path = "Assets/Settings/PC_PostProcess.asset";
        var profile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(path);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
        }
        T Get<T>() where T : UnityEngine.Rendering.VolumeComponent
        {
            if (!profile.TryGet(out T c)) { c = profile.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, profile); }
            return c;
        }
        var tone = Get<UnityEngine.Rendering.Universal.Tonemapping>();
        tone.mode.Override(UnityEngine.Rendering.Universal.TonemappingMode.Neutral);
        var bloom = Get<UnityEngine.Rendering.Universal.Bloom>();
        bloom.threshold.Override(1.1f);       // only HDR emissives (lamps x2-x4, light strips x3, screens) bloom
        bloom.intensity.Override(0.35f);
        bloom.scatter.Override(0.6f);
        bloom.highQualityFiltering.Override(false);
        var colour = Get<UnityEngine.Rendering.Universal.ColorAdjustments>();
        colour.contrast.Override(8f);
        colour.saturation.Override(6f);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        var volume = Group("PostProcess", lighting).gameObject.AddComponent<UnityEngine.Rendering.Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile;
    }

    static void ReflectionProbe(string name, Transform parent, Vector3 position, Vector3 size)
    {
        var probe = Point(name, parent, position).gameObject.AddComponent<ReflectionProbe>();
        probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Baked;
        probe.boxProjection = true;
        probe.resolution = BuildPlatform.IsQuest ? 128 : 256;
        probe.hdr = false;
        probe.size = size;
    }

    // Lightmap texel density per renderer (x 10 texels/m): our garage and box get the most, far scenery very little.
    static void SetLightmapScales(Transform environment)
    {
        void Scale(Renderer r, float s)
        {
            var so = new SerializedObject(r);
            so.FindProperty("m_ScaleInLightmap").floatValue = s;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        foreach (var r in environment.GetComponentsInChildren<MeshRenderer>(true))
        {
            float s = 1f;
            if (r.name == "Garage_Ours") s = 1.5f;
            else if (r.name.StartsWith("Garage_Neighbour")) s = 0.5f;
            else if (r.name.StartsWith("Garage_Closed")) s = 0.25f;
            else if (r.name == "LaneFloor_Box") s = 1.5f;
            else if (r.name.StartsWith("LaneFloor") || r.name == "FastLaneLine") s = 0.3f;
            else if (r.transform.IsChildOf(environment.Find("NeighbourBoxes"))) s = 0.4f;
            else if (r.name.StartsWith("PitWall_")) s = Mathf.Abs(r.transform.position.x) > 30f ? 0.25f : 0.6f;
            else if (r.name == "TimingStand") s = 0.6f;
            else if (r.transform.IsChildOf(environment.Find("Track")) || r.transform.IsChildOf(environment.Find("Grandstand"))) s = 0.2f;
            if (s != 1f) Scale(r, s);
        }
    }

    // ================================================================ helpers

    static void CreateMaterials()
    {
        matAsphalt     = GetOrCreateMaterial("M_Asphalt",     new Color(0.20f, 0.20f, 0.21f));
        matTrack       = GetOrCreateMaterial("M_TrackAsphalt", new Color(0.11f, 0.11f, 0.12f));
        matConcrete    = GetOrCreateMaterial("M_Concrete",    new Color(0.62f, 0.61f, 0.58f));
        matWhite       = GetOrCreateMaterial("M_WhiteLine",   new Color(0.95f, 0.95f, 0.95f));
        matGrandstand  = GetOrCreateMaterial("M_Grandstand",  new Color(0.35f, 0.37f, 0.42f));
        matGrass       = GetOrCreateMaterial("M_Grass",       new Color(0.20f, 0.42f, 0.15f));
        matScreen      = GetOrCreateMaterial("M_Screen",      new Color(0.02f, 0.02f, 0.03f));
        matNeighbours = new[]
        {
            GetOrCreateMaterial("M_TeamGreen",  new Color(0.05f, 0.45f, 0.30f)),
            GetOrCreateMaterial("M_TeamRed",    new Color(0.75f, 0.06f, 0.06f)),
            GetOrCreateMaterial("M_TeamOrange", new Color(1.00f, 0.50f, 0.05f)),
            GetOrCreateMaterial("M_TeamYellow", new Color(0.95f, 0.80f, 0.10f)),
        };
    }

    static Material LampMaterial(string colour) => AssetDatabase.LoadAssetAtPath<Material>($"{CarModels}Materials/F1_Lamp_{colour}.mat");

    // Physics layer "GrabZone" in the first free user slot, colliding with nothing (Tags and Layers + collision matrix).
    static void EnsureGrabZoneLayer()
    {
        int layer = LayerMask.NameToLayer(GrabZoneLayerName);
        if (layer < 0)
        {
            var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tags.FindProperty("layers");
            for (int i = 8; i < 32 && layer < 0; i++)
                if (string.IsNullOrEmpty(layers.GetArrayElementAtIndex(i).stringValue))
                {
                    layers.GetArrayElementAtIndex(i).stringValue = GrabZoneLayerName;
                    layer = i;
                }
            tags.ApplyModifiedPropertiesWithoutUndo();
        }
        for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(layer, i, true);
        AssetDatabase.SaveAssets();
    }

    // Names an interaction layer slot (same as doing it in Project Settings > XR Interaction Toolkit).
    static void EnsureInteractionLayer(int index, string layerName)
    {
        var settings = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/XRI/Settings/Resources/InteractionLayerSettings.asset");
        var so = new SerializedObject(settings);
        var names = so.FindProperty("m_LayerNames");
        var slot = names.GetArrayElementAtIndex(index);
        if (slot.stringValue != layerName)
        {
            slot.stringValue = layerName;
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

    static Transform Point(string name, Transform parent, Vector3 position)
    {
        var t = Group(name, parent);
        t.position = position;
        return t;
    }

    // Assign [SerializeField] object references on a component (so the builder can wire private fields).
    static void SetRefs(Component c, params (string field, Object value)[] refs)
    {
        var so = new SerializedObject(c);
        foreach (var (field, value) in refs) so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetRefArray(Component c, string field, params Object[] values)
    {
        var so = new SerializedObject(c);
        var prop = so.FindProperty(field);
        prop.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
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

    // 10 cm thick floor slab with its top at y = 0, centred on x, spanning z0..z1.
    static void Floor(string name, Transform parent, float x, float width, float z0, float z1, Material mat) =>
        Box(name, parent, new Vector3(x, -0.05f, (z0 + z1) / 2f), new Vector3(width, 0.1f, z1 - z0), mat);

    // Cylinder primitive without collider: diameter d, height h, centred at localPos (axis = local Y).
    static GameObject Cylinder(string name, Transform parent, Vector3 localPos, float d, float h, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = new Vector3(d, h / 2f, d);   // the primitive is 2 units tall
        go.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    // Quad without collider. Default quad faces -Z; pass the rotation that points it where it should face.
    static GameObject Flat(string name, Transform parent, Vector3 pos, Vector2 size, Material mat, Quaternion rotation)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, rotation);
        go.transform.localScale = new Vector3(size.x, size.y, 1);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    // Floor line: flat quad lying at y = 0.005 (above the floor, no z-fighting). size = (x length, z width).
    static void Line(string name, Transform parent, Vector3 center, Vector2 size, Material mat) =>
        Flat(name, parent, new Vector3(center.x, 0.005f, center.z), size, mat, Quaternion.Euler(90, 0, 0));

    // Pit box outline: 10 cm lines around x -4.5..4.5, z -1.5..1.5 (relative to the box centre x).
    static void BoxMarking(string name, Transform parent, float x, Material mat)
    {
        var box = Group(name, parent);
        Line("Front", box, new Vector3(x, 0,  1.45f), new Vector2(9f, 0.1f), mat);
        Line("Back",  box, new Vector3(x, 0, -1.45f), new Vector2(9f, 0.1f), mat);
        Line("Left",  box, new Vector3(x - 4.45f, 0, 0), new Vector2(0.1f, 2.8f), mat);
        Line("Right", box, new Vector3(x + 4.45f, 0, 0), new Vector2(0.1f, 2.8f), mat);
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

    static Bounds RendererBounds(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static void AddSceneToBuildSettings(string path)
    {
        var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (scenes.Exists(s => s.path == path)) return;
        scenes.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
