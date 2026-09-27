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

## Rules
- Unity + XR Interaction Toolkit, Meta Quest 3 (Android/OpenXR).
- Follow Unity Learn VR Development pathway methods: XR Origin, XRGrabInteractable, XRSocketInteractor, teleport + continuous move. No other frameworks or packages without asking.
- Greybox with primitives and simple grey materials. Real-world scale (1 unit = 1 m).
- Scripts in `Assets/Scripts/`, editor scripts in `Assets/Editor/`. Small, commented scripts.
- Check the Unity console after every change and fix errors.
- Commit to git after each working step.

## Current status
_Last updated 2026-09-27 (Lab 1 greybox)_
- Scene `Assets/Scenes/PitStop_Greybox.unity` (in Build Settings) is built by `Assets/Editor/PitStopGreyboxBuilder.cs` (menu **Tools > Pit Stop > Build Greybox Scene**). Re-running the builder overwrites the scene, so do hand edits in the scene *or* the builder, not both.
- Layout: lane runs along X, car faces +X (its left is +Z), garage at -Z, pit wall at +Z. Car is at the origin.
- Hierarchy: empty organizers at the origin, `--- SYSTEMS ---`, `--- LIGHTING ---`, `--- PLAYER ---`, `--- ENVIRONMENT ---` (all static), `--- CARS ---`, `--- INTERACTABLES ---`. Keep new objects under the matching organizer and keep organizers at identity transforms.
- `NewWheel` (XRGrabInteractable, dynamic attach, layers Default + Wheel) sits flat on `TireRack`. `RaceCar/Wheels/FrontLeftHub` has an XRSocketInteractor (layer Wheel only) with `WheelAttach` at the wheel centre. The socket was tested in Play mode and snaps with the correct position and rotation.
- Interaction layer 1 = "Wheel". The starter rig's hands use Default and teleport uses Teleport (31).
- Rig: starter-assets `XR Origin (XR Rig)`. Left stick = continuous move, right stick = teleport / snap turn. The whole floor (lane + garage) is one TeleportationArea. Checked in Play mode: raycasts across the lane and garage all land on it. Continuous move stays on for the left controller (not yet tested in a headset).
- Known: `com.unity.xr.oculus` logs a NullReferenceException in `OculusLoader.EditorLoadOVRPlugin` on domain reload. It's a package-side issue and harmless (the OpenXR loader is the active one).
- Build Settings still lists missing template scenes (disabled). Harmless.
- Next: car drive in/out triggered by the socket's selectEntered.
