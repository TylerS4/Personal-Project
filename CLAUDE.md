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
_Last updated 2026-10-29 (F1 car in the scene)_
- Scene `Assets/Scenes/PitStop_Greybox.unity` (in Build Settings) is built by `Assets/Editor/PitStopGreyboxBuilder.cs` (menu **Tools > Pit Stop > Build Greybox Scene**). Re-running the builder overwrites the scene, so do hand edits in the scene *or* the builder, not both.
- Layout: lane runs along X, car faces +X (its left is +Z), garage at -Z, pit wall at +Z. Car is at the origin.
- Hierarchy: empty organizers at the origin, `--- SYSTEMS ---`, `--- LIGHTING ---`, `--- PLAYER ---`, `--- ENVIRONMENT ---` (all static), `--- CARS ---`, `--- INTERACTABLES ---`. Keep new objects under the matching organizer and keep organizers at identity transforms.
- Car: `--- CARS ---/F1Car` = `F1Car.prefab` instance at the origin, rotation (0, 90, 0). `Wheel_FL` is removed (other 3 wheels stay).
  4 BoxColliders on `F1_Chassis` (tub, both sidepods, nose), no Rigidbody (will be moved by script).
- Socket: `F1Car/F1_Chassis/Hub_FL` has the XRSocketInteractor (layer Wheel only) + trigger sphere (r 0.35);
  attach = child `WheelAttach` at the hub, identity rotation.
- `NewWheel` = `F1_Wheel_Front.fbx` instance (XRGrabInteractable, dynamic attach, layers Default + Wheel, Rigidbody 10 kg,
  convex MeshCollider) upright in `TireRack/Slot_Top_0`. `TireRack` = `TireRack.fbx` at (5, 0, 2.5) under
  `--- ENVIRONMENT ---/PitEquipment`, static, BoxColliders for both shelves + cradle rails.
- Verified in Play mode via MCP (2026-10-29): wheel rests stably in the rack slot; dropped near the hub, the socket
  selects it and it sits exactly on `Hub_FL` (0 mm / 0 deg error). Not yet tested by hand with the XR Device Simulator or headset.
- Interaction layer 1 = "Wheel". The starter rig's hands use Default and teleport uses Teleport (31).
- Rig: starter-assets `XR Origin (XR Rig)`. Left stick = continuous move, right stick = teleport / snap turn. The whole floor (lane + garage) is one TeleportationArea. Checked in Play mode: raycasts across the lane and garage all land on it. Continuous move stays on for the left controller (not yet tested in a headset).
- Known: `com.unity.xr.oculus` logs a NullReferenceException in `OculusLoader.EditorLoadOVRPlugin` on domain reload. It's a package-side issue and harmless (the OpenXR loader is the active one).
- Build Settings still lists missing template scenes (disabled). Harmless.
- Next: car drives in/out along a path, with a debug "send car" button (later triggered by the socket's selectEntered).
- Final art (Blender-script generated, see ASSETS.md) is in `Assets/Models/F1Car/` and `Assets/Models/PitProps/`;
  `Assets/Editor/F1CarSetup.cs` (Tools > Pit Stop > Set Up F1 Car) makes materials + `Assets/Prefabs/F1Car.prefab`.
  Car, front wheel and tyre rack are placed by the builder; the other props are not in the scene yet. All models: 1 unit = 1 m, forward = +Z.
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
