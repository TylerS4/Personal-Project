# Pit Stop VR – CSCI 379 Final Project

## Concept
You're on a race team's pit crew. A car pulls into the pit box, you grab a new wheel from the tire rack, put it on the car's empty hub, and the car drives away.

## Current scope (Lab 1)
Greybox pit lane you can walk around in VR, one grabbable wheel, one socket on the car's hub. Grey boxes only.

## Planned later
- Car drives in and out (triggered by the socket)
- Wheel gun to lock the wheel on
- Pit stop timer
- Tire compounds (soft/medium/hard) with a board telling you which to fit
- All four wheels
- Cars on a loop
- Main menu with comfort settings

## Outside assets (IMPORTANT)
- Online assets (models, textures, HDRIs, sounds, fonts) are allowed **only if the license is CC0**
  (public domain). Good sources: Poly Haven, ambientCG, Kenney, Quaternius, Freesound (CC0 filter).
- If the license is anything else (CC-BY, "free for personal use", unclear, no license shown), do NOT use it.
  Tell me instead and suggest a CC0 alternative or a Blender-script model.
- Every asset that comes from the web gets a row in `ASSETS.md` **in the same step it is added**:
  file path in the project, asset name, author, source page URL, license, date added.
- Never buy anything or add paid/Asset Store items. Unity packages still need my OK first (see Rules).
- Before ending a session, check that every new file under `Assets/` that came from the web is logged.

## Rules
- Unity + XR Interaction Toolkit, Meta Quest 3 (Android/OpenXR).
- Follow Unity Learn VR Development pathway methods: XR Origin, XRGrabInteractable, XRSocketInteractor, teleport + continuous move. No other frameworks or packages without asking.
- Real-world scale (1 unit = 1 m). Primitives are fine for blockouts; final art comes from the
  Blender-script models in `Assets/Models/` (source in `ArtSource/`) or CC0 online assets (below).
- Scripts in `Assets/Scripts/`, editor scripts in `Assets/Editor/`. Small, commented scripts.
- Check the Unity console after every change and fix errors.
- Commit to git after each working step.

## Current status
_Last updated 2026-10-29 (car drive in/out + debug panel)_
- Scene `Assets/Scenes/PitStop_Greybox.unity` (in Build Settings) is built by `Assets/Editor/PitStopGreyboxBuilder.cs` (menu **Tools > Pit Stop > Build Greybox Scene**). Re-running the builder overwrites the scene, so do hand edits in the scene *or* the builder, not both.
- Layout: lane runs along X, car faces +X (its left is +Z), garage at -Z, pit wall at +Z. Car is at the origin.
  Zones (z, all x -80..80): garages -12..-4 | working lane -4..3 | fast lane 3..9 (white line at z 3) |
  pit wall 9.25..9.75 (1.1 m + 3 m fence posts every 4 m) | track 10..24 (edge lines) | grass 24..27 | grandstand from 27
  (6 steps of 0.5 m x 1 m, x -60..60, roof on posts).
  - Garages 12 m wide, 4.5 m walls, no roof: ours x -6..6 (light floor, blue fascia panel), open neighbours at x +-12, +-24
    (dark interiors, green/red/orange/yellow), closed building beyond x +-30. Fascia z -4, y 3.5..4.5.
  - Pit boxes: ours = white outline x -4.5..4.5, z -1.5..1.5 (quads at y 0.005); neighbours same in team colour + 5.4x1x2 placeholder car.
  - Timing stand: x -2..2, z 8.3..9.2 against the pit wall (uses the outer ~0.7 m of the fast lane, OK'd), 2.5 m, roof + ledge + screen.
  - Env groups under `--- ENVIRONMENT ---`: Garages, PitLane, NeighbourBoxes, PitWall, Track, Grandstand, PitEquipment (all static).
  - Materials in `Assets/Materials/PitStop/` (M_Asphalt, M_TrackAsphalt, M_Concrete, M_GarageFloor, M_GarageDark, M_WhiteLine,
    M_TeamBlue/Green/Red/Orange/Yellow, M_Grandstand, M_Grass, M_Screen).
- Props (world pos): TireRack (0,0,-3) | WheelGun on a hook at (1.25,1.0,-3.0) | UsedTireCart (-3.6,0,-3.1) rot 180
  (model handle is at +X, so 180 puts it at -X) | spare F1_FrontWing_Low on a 0.8 m stand (3.8,0,-3.1) rot 90 |
  FrontJack (2.82, 0.21, -1.6) / RearJack (-2.40, 0.18, -1.6), JackPoint rotation, parked beside the car on the garage side
  (moved there so the car's path in/out clears them by >= 0.23 m) | ReleaseLight (5.2,0,0) rot -90 (post at z -1.75, lamps face -X) |
  TireWall (0,0,-10.4), back at z -11.0 | TV_RaceMap quad (0,3,-3.95) facing +Z.
  WheelGun + jacks are under `--- INTERACTABLES ---` (not static, will move later); the rest under PitEquipment.
- `--- SYSTEMS ---/CarPath` empties: Entry (-60,0,6), TurnIn (-12,0,6), Stop (0,0,0), TurnOut (12,0,6), Exit (60,0,6).
- Player area (`--- PLAYER ---/PlayArea`): TeleportArea = invisible colliders 2 mm above the floor over our garage
  (x -5.85..5.85, z -11.5..-4) + our box (x -7..7, z -4..3); 4 starter-asset Teleport Anchors at (+-1.75, 0, +-1.9) facing
  the wheels; invisible boundary walls (Ignore Raycast) at z 3.2 and x +-7.5. XR Origin starts at (1.8,0,-3.8) facing +Z.
- Hierarchy: empty organizers at the origin, `--- SYSTEMS ---`, `--- LIGHTING ---`, `--- PLAYER ---`, `--- ENVIRONMENT ---` (all static), `--- CARS ---`, `--- INTERACTABLES ---`. Keep new objects under the matching organizer and keep organizers at identity transforms.
- Car: `--- CARS ---/F1Car` = `F1Car.prefab` instance, parked at Stop (origin, rotation (0, 90, 0)). `Wheel_FL` is removed
  (other 3 wheels stay). 4 BoxColliders on `F1_Chassis` (tub, both sidepods, nose) + a kinematic Rigidbody (moved by script).
- `Assets/Scripts/PitCarController.cs` on F1Car (all refs wired by the builder):
  - States `Away / Arriving / Stopped / Leaving`; `State` property. Public `SendCarIn()` (from Away) and `ReleaseCar()`
    (from Stopped), both also in the component's context menu. UnityEvents `OnArrived` (parked) and `OnDeparted` (released).
  - Path from the CarPath empties: straights + cubic Hermite S-curves TurnIn->Stop->TurnOut (tangents +X), sampled into an
    arc-length table; yaw follows the tangent. Cruise 22 m/s, constant-decel brake to 0 over 15 m, accelerate over 15 m.
  - Spins `Hub_*` (distance / 0.36 m; sign per hub from its X vs car right), so a socketed wheel spins too.
  - At Exit: car jumps to Entry hidden (renderers off), state Away. `startInBox` (default true) starts it Stopped at the marker.
  - `autoReleaseOnWheelFitted` (default true): Hub_FL socket selectEntered while Stopped -> 1 s -> ReleaseCar(). At Exit a fitted
    wheel is released from the socket (SelectExit, socket briefly `socketActive = false` so it doesn't re-grab it) and put back
    upright in `TireRack/Slot_Top_0`. Runs before the XR Interaction Manager (DefaultExecutionOrder) so the wheel doesn't lag the hub.
- `Assets/Scripts/PitDebugPanel.cs` on `--- SYSTEMS ---/PitDebugPanel` (dev tool, remove later): pedestal at (-2, 0, -4.4) inside
  the garage opening, plate tilted toward the lane, SEND CAR (green) / RELEASE (red) XRSimpleInteractable buttons (cap dips,
  haptic pulse via the controller's HapticImpulsePlayer) + TMP status label "CAR: <STATE>". Editor keys: N = send, R = release.
- Socket: `F1Car/F1_Chassis/Hub_FL` has the XRSocketInteractor (layer Wheel only) + trigger sphere (r 0.35);
  attach = child `WheelAttach` at the hub, identity rotation.
- `NewWheel` = `F1_Wheel_Front.fbx` instance (XRGrabInteractable, dynamic attach, layers Default + Wheel, Rigidbody 10 kg,
  convex MeshCollider) upright in `TireRack/Slot_Top_0`. Rack has BoxColliders for both shelves + cradle rails.
- Verified in Play mode via MCP (2026-10-29): car stops on Stop with 0.000 mm error and yaw exactly 90; all four wheels roll
  forward; min clearance on the way in/out >= 0.24 m (jacks), light post 1.55 m, neighbour cars 2.6 m. Two full loops
  (fit wheel -> auto-release after 1.01 s -> wheel stays on the hub at speed (0.00 mm) -> exit/reset -> wheel back asleep in
  Slot_Top_0 -> send car -> park) passed. N key and RELEASE button drive the car; status label updates.
  Teleport raycasts land on our garage/box/anchors only. Not yet tested by hand (XR Device Simulator or headset): button
  press feel, cap dip and haptics are untested.
- Interaction layer 1 = "Wheel". The starter rig's hands use Default and teleport uses Teleport (31).
- Rig: starter-assets `XR Origin (XR Rig)`. Left stick = continuous move, right stick = teleport / snap turn. Continuous move stays on for the left controller (not yet tested in a headset).
- Known: `com.unity.xr.oculus` logs a NullReferenceException in `OculusLoader.EditorLoadOVRPlugin` on domain reload. It's a package-side issue and harmless (the OpenXR loader is the active one).
- Build Settings still lists missing template scenes (disabled). Harmless.
- Next: jacks (socket the jack under JackPoint_Front/Rear, pull the lever, car lifts and drops).
- Final art (Blender-script generated, see ASSETS.md) is in `Assets/Models/F1Car/` and `Assets/Models/PitProps/`;
  `Assets/Editor/F1CarSetup.cs` (Tools > Pit Stop > Set Up F1 Car) makes materials + `Assets/Prefabs/F1Car.prefab`.
  The car, one front wheel, the low front wing and all pit props are placed by the builder (see Props above). All models: 1 unit = 1 m, forward = +Z.
  - Chassis empties: `Hub_FL/FR/RL/RR` (wheel sockets), `Mount_FrontWing`, `Mount_RearWing`, `JackPoint_Front`, `JackPoint_Rear`.
  - Wheels: `F1_Wheel_Front/Rear` (slick) and `_Grooved` (inter/wet); pivot = wheel centre. Compound = swap the
    `F1_TyreCompound` slot to `F1_Tyre_Soft/Medium/Hard/Inter/Wet` (in `Assets/Models/F1Car/Materials/`).
  - Front wings: `F1_FrontWing_High/Low/Damaged`, pivot = `Mount_FrontWing`.
  - `WheelGun`: origin = pistol grip; empties `Attach_FrontGrip`, `Nozzle_Tip`.
  - `FrontJack`/`RearJack`: origin = cradle contact (matches `JackPoint_*`); child `Arm` pivots at the axle,
    local X rotation ~+15 deg = lifted; empties `Arm/Handle_Grip`, `Arm/Cradle`.
  - `TireRack`: empties `Slot_Bottom_0..3`, `Slot_Top_0..3` (wheel centres).
  - `ReleaseLight`: lamps `Lamp_Red_L/R`, `Lamp_Green_L/R` use `F1_Lamp_Off`; swap to `F1_Lamp_Red/Green` to light them.
  - Tyre storage plan: `TireWall` (garage back wall, 5 compound bays, infinite supply: grabbing at an empty
    `Grab_<Soft|Medium|Hard|Inter|Wet>_<Front|Rear>` spawns a wheel) -> carry to `TireRack` (ready rack by the box,
    top shelf = car 1, bottom = car 2) -> fit to car -> removed wheels go in `UsedTireCart` (`UsedSlot_0..3`).
