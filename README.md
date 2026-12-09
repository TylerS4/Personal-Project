# Pit Stop VR

**Be the whole pit crew of a Formula 1-style team.** A real-size car rolls into your pit box: jack it up, gun
the wheel nuts off, swap all four tyres for the compound your engineer called, change a damaged front wing, drop the
jacks and send the car back out, all inside a short 5–8 minute race against nine other cars.

CSCI 379 – Design and Development for XR, Fall 2026 (Bucknell University) · Tyler Seitz (solo project)

- **Demo video:** _link added after recording (due Dec 11)_
- **Design document:** [`Docs/DesignDoc/`](Docs/DesignDoc/)
- **Platform:** PC VR (Windows, OpenXR) on a Meta Quest 3 over Quest Link / Air Link; a standalone Quest 3 build is
  kept working as a fallback.

![Our garage and pit box](Docs/Progress/2026-12-08_final-deliverables/after_garage.png)

## Features

**The pit stop** (everything is physical: no buttons for the crew work)
- **Jacks:** roll the front and rear jack to the car, they seat on the jack points; pull each lever down to lift the
  car (it really tilts and rises by each jack's arm).
- **Wheel gun:** line the socket up on the nut and hold the trigger. The nut spins and backs out 30 mm when loose and
  sits flush when tight; a ring light on the gun shows amber / green / orange, with sound, sparks and haptics.
- **Wheels:** one- or two-handed carry (one hand = heavy, it sags and trails), sockets on all four hubs that only
  accept the right size, five compounds (soft / medium / hard / intermediate / wet, colour-striped, grooved rain tyres).
- **Front wing change** when the car comes in damaged, **rear wing setup** before the race, **flap adjustment** with a
  T-handle wrench, **sidepod debris** to pull out, **used tyres** to clear from the box with a pushable cart.
- **Release:** the release light turns green only when every nut is tight, a wing is on and both jacks are out; an
  unsafe release, a wrong compound or a mixed set costs time penalties.

**The race around it**
- A simulated 10-car race (8 or 12 laps, about 5 or 8 minutes) with tyre wear, four weather scenarios with rain,
  an AI strategy for every other team, a safety car, limited tyre sets and two team cars that can **double-stack** in
  the same box.
- A race engineer on the radio and on the pit board calls when to box and which tyres to fit; the TV shows a live
  circuit map, a standings tower and a per-stop time breakdown (where each second went).
- Neighbour teams pit in their own boxes, cars pass on the main straight, crowd and track sound, effects (sparks,
  launch smoke, rain spray, brake glow), start lights and a podium at the end.
- Easy / Normal / Hard difficulty, saved best results, a practice mode with endless stops.

**Comfort, accessibility and settings** (in-headset Options menu, left controller Menu button; the game pauses)
- Teleport + continuous move, snap or smooth turn (30 / 45 / 90°, speed), move speed, comfort vignette Off / Low / High.
- Seated mode (camera lift), height calibration, holster side and height, dominant hand (swaps which stick moves).
- Separate volumes (master, effects, car, ambience, radio voice), haptics on/off + strength, wheel gun assist,
  garage light level, brightness, effects level. All settings are saved.

| | |
|---|---|
| ![Wheel gun on a nut](Docs/Progress/2026-11-26_gun-wheel-art/feature_gun_on_nut.png) Wheel gun on a nut | ![Options menu](Docs/Progress/2026-12-08_final-deliverables/feature_options_comfort.png) Options menu (comfort tab) |
| ![Double-stack](Docs/Progress/2026-11-15_game-loop-3/feature_double_stack.png) Both cars in the pit lane (double-stack) | ![Rain](Docs/Progress/2026-11-15_game-loop-4/feature_rain.png) Rain race |
| ![Stop breakdown](Docs/Progress/2026-11-26_stop-breakdown/feature_stop_card.png) Per-stop time breakdown | ![Safety car offer](Docs/Progress/2026-11-26_safety-car/feature_box_buttons.png) Pit console (safety car "box now" offer) |
| ![Start panel](Docs/Progress/2026-11-26_difficulty/feature_start_panel_difficulty.png) Start panel with difficulty | ![Pit lane](Docs/Progress/2026-12-08_final-deliverables/after_overview.png) The pit lane from above |

More screenshots from every development session: [`Docs/Progress/PROGRESS.md`](Docs/Progress/PROGRESS.md).

## Controls (Quest 3 Touch / Touch Plus controllers)

| Input | Action |
|---|---|
| Grip (near an object) | Grab: wheels, jacks, wheel gun, wings, wrench, debris, cart |
| Trigger while holding the gun | Run the wheel gun (hold 0.4 s on a nut) |
| Trigger with the ray on a panel or button | Press UI buttons (start/options panels, RELEASE, pit console); you can also poke them |
| Right stick forward | Teleport (anchors at each corner of the car) |
| Right stick left/right | Snap turn (or smooth turn, in Options) |
| Left stick | Continuous move (swap hands in Options > BODY > Dominant hand) |
| Left Menu button | Options menu (pauses the game) |

Editor-only keys (practice / debugging): N send car, R release, F fill rack, C cycle call, D damage next car,
T race sim x4, Esc options, F9 perf log, F10 fps readout in the mirror window.

## Requirements

**To play**
- Windows 10/11 PC with a VR-capable GPU (developed and measured on an NVIDIA RTX 4070 Ti, Intel i7-13700K, 32 GB RAM).
- Meta Quest 3 with **Quest Link** (cable) or **Air Link**, and the Meta Quest Link app set as the active OpenXR
  runtime (Link app > Settings > General > OpenXR Runtime). Other OpenXR PC headsets with Touch, Index or Reverb G2
  controller profiles are enabled but untested.
- Room-scale or seated play; about 2 x 2 m is enough (teleport covers the rest).

**To build**
- Unity **6000.3.23f1** (Unity 6.3) with Windows Build Support (and Android Build Support for the Quest fallback).
- Packages (resolved from `Packages/manifest.json`): XR Interaction Toolkit 3.3.2 (+ Starter Assets sample), OpenXR
  1.16.1, XR Plugin Management 4.6.1, Universal Render Pipeline 17.3.0, uGUI/TextMeshPro 2.0.0. Editor tools only:
  Unity-MCP (`com.ivanmurzak.unity.mcp`) and Unity Pipeline (`com.unity.pipeline`) for the AI workflow.
- [Git LFS](https://git-lfs.com/) (textures, models, audio and lightmaps are stored in LFS).

## Build instructions

1. `git lfs install`, then clone this repository (LFS files download with it).
2. Open the folder in Unity Hub with Unity 6000.3.23f1. The scene is `Assets/Scenes/PitStop_Greybox.unity`.
3. PC VR: **Tools > Pit Stop > Build PC** → `Builds/PC/PitStopVR.exe`.
   - **Tools > Pit Stop > Build PC (Development, perf log)** → `Builds/PC_Dev/` writes frame-rate logs to `PerfLogs/`.
   - Quest 3 standalone fallback: **Tools > Pit Stop > Build Quest APK** → `Builds/PitStopVR.apk`.
4. The scene is generated by an editor script. After changing the builder, always run **Tools > Pit Stop >
   Rebuild + Bake** (rebuilding wipes the lightmaps; the bake takes about a minute on the GPU).

To play in the Editor: connect the headset with Link, press Play.

## Installation

- **PC VR:** connect the Quest 3 with Quest Link or Air Link, then run `PitStopVR.exe` from the build folder (keep
  the `_Data` folder next to it). The game starts in the garage facing the start panel; the desktop window is a
  1920 x 1080 mirror.
- **Quest 3 standalone:** enable developer mode, then `adb install -r Builds/PitStopVR.apk` (or drag the APK onto
  Meta Quest Developer Hub) and start **Pit Stop VR** from Library > Unknown Sources.

## Performance

Measured in the headset (Quest 3 over Link at 90 Hz, RTX 4070 Ti, one full Normal race): **90.0 fps during the race**, 0.2% of
frames over budget, 1.4 ms average GPU time of the 11.1 ms available, 347 batches and 528k triangles per frame on average.

![Frame rate and GPU time through the session](Docs/Performance/2026-12-09_headset-race/fps_gpu_chart.png)

Lighting is baked (one lightmap, Subtractive mixed sun): only the car, wheels, jacks, gun and wing cast realtime
shadows. Static scenery is merged into a few large meshes at load; low-poly stand-ins are used for distant cars and
grandstand bays. Details, settings and numbers: [`Docs/PERFORMANCE.md`](Docs/PERFORMANCE.md).

## Testing

- Every feature was verified with scripted Play-mode tests: a scripted pit crew that runs whole races through the real
  sockets, levers and buttons (13+ races at three skill levels), plus measurements for clearances and timing.
- Headset playtests: my own sessions (Oct 31, Dec 2) and two outside testers. Their findings (tyres only grabbable in
  the middle, the holster not following a crouch, a wheel taken off by mistake couldn't go back on) were all fixed.
  See the design document, Section 10.

## Known issues and limitations

- The race engineer's radio lines are **placeholder text-to-speech** recordings (Windows TTS), to be re-recorded.
- No hand tracking (the wheel gun needs a trigger and haptics); controllers only.
- There is no tutorial yet: players who don't know pit stops tend to forget the jacks.
- The PC-detail version of the environment art (bevelled walls, fuller crowd) needs one more Blender export; the
  PC build currently uses the Quest-trimmed walls.
- A soft blotch from the lightmap denoiser on one garage wall behind the results screen.
- Pit Wall strategy mode (planned in `Docs/PitWallPlan.md`) was not built.

## Future development

- A guided first pit stop (tutorial) that walks through jacks, gun, wheels and release.
- Recorded voice lines for the race engineer.
- Pit Wall mode: call the strategy for both cars from the pit wall.
- Hand-tracking support for the non-gun tasks, and multiplayer crew (two players in the same box).

## Credits

All the game's 3D models and most of its sounds were made for this project. Every asset downloaded for the game is CC0
and listed with its source in [`ASSETS.md`](ASSETS.md). Unity's own samples and the course template the project started
from have their own licenses, listed below.

| Asset | Author | License |
|---|---|---|
| Impact Sounds (jack clunks, wheel thuds and bumps) | [Kenney](https://kenney.nl/assets/impact-sounds) | CC0 |
| Interface Sounds (clicks, buzzer, beep, chime) | [Kenney](https://kenney.nl/assets/interface-sounds) | CC0 |
| Crowd shouting/speaking ambience | [starninjas on OpenGameArt](https://opengameart.org/content/crowd-shoutingspeaking-ambience) | CC0 |
| F1 car, wheels, wings, pit props, garages, pit wall, grandstands, scenery | Tyler Seitz (Blender Python scripts in `ArtSource/`) | original |
| Wheel gun / engine / jack rattle / track / rain loops, radio beep | Tyler Seitz (Python generators in `ArtSource/Audio/`, `ArtSource/Voice/`) | original |
| Radio voice placeholders | Windows text-to-speech (Microsoft David) | placeholder |
| XR Origin rig, teleport anchors, tunneling vignette | Unity XR Interaction Toolkit Starter Assets | Unity Companion License |
| LiberationSans font (TextMeshPro default) | Liberation Fonts project | SIL Open Font License |
| `Assets/_Course Library` (only the tunneling vignette files are kept from the course template) | Unity Learn, VR Development pathway | Asset Store EULA, see its [`Licenses.txt`](Assets/_Course%20Library/Licenses.txt) |

## AI usage

Built with AI as a pair programmer, the way the course taught: plan first, build one piece at a time, test, decide.

- **Claude Code (Anthropic: Claude Opus / Sonnet)** worked in this repository under the rules in [`CLAUDE.md`](CLAUDE.md):
  one feature per session from a written prompt ([`Docs/Prompts.md`](Docs/Prompts.md)), commit after each working
  step, screenshots in `Docs/Progress/`, every web asset logged in `ASSETS.md` (CC0 only).
  - Wrote and edited the C# scripts and the editor builder that generates the scene, tuning data and documentation.
  - Drove the Unity Editor through the **Unity-MCP bridge** and later the **Unity CLI** (`unity command`): rebuilt and
    baked the scene, read the console, ran scripted Play-mode tests (scripted controllers and a scripted pit crew),
    measured performance and made builds.
  - Wrote the **Blender Python scripts** that generate every 3D model, and the Python/PowerShell generators for the
    original sounds and placeholder voice lines.
- **Claude (chat)** for brainstorming, the game-loop and roadmap planning documents (`Docs/GameLoopPlan.md`,
  `Docs/Roadmap.md`, `Docs/PitWallPlan.md`) and drafting the session prompts.
- **My part:** the idea and design decisions, every gameplay and UX call, all headset playtesting and the outside
  tests, reviewing the AI's changes and its questions (it asked before guessing on anything unclear), and the final
  tuning. The AI never decided what made the game comfortable or fun; the headset sessions did.

## Repository layout

| Path | Contents |
|---|---|
| `Assets/Scripts/` | Runtime C# (`Race/` race sim, engineer, flow; `Effects/`; `Dev/` test and perf tools) |
| `Assets/Editor/` | Scene builder and setup / build / capture tools (menu **Tools > Pit Stop**) |
| `Assets/Models/`, `Assets/Prefabs/`, `Assets/Audio/` | Generated art, prefabs, sounds |
| `ArtSource/` | Blender and audio generator scripts (sources of all original art) |
| `Docs/` | Design document, performance notes, plans, progress log with screenshots |
