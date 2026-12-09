# Pit Stop VR – performance (Quest 3 standalone)

_Baseline taken 2026-10-31, lighting baked 2026-11-01, before any headset test. Numbers are from the editor and the
build report; the headset numbers (OVR Metrics) are still to come from Tyler's playtest._

> **Measurement correction (2026-11-01):** every editor number before the "Baked lighting" section below was counted
> **twice**: the measuring camera was enabled *and* rendered manually, so Unity drew each frame two times and the
> counters added both (batches, SetPass, triangles and shadow casters all exactly 2x). The real values are half of
> what the older tables say; e.g. the "168 batches" baseline was really 84, and the scene was under the 150-batch
> target all along. The older tables are kept as they were (relative changes are still right); the fixed method
> (camera disabled, one `Render()` per frame) is used from "Baked lighting" on.

## How to build

- Menu **Tools > Pit Stop > Build Quest APK** (or batch mode:
  `Unity.exe -batchmode -quit -projectPath . -executeMethod BuildScript.BuildQuestApk`).
- It runs **Tools > Pit Stop > Apply Quest Settings** first (`Assets/Editor/QuestSettings.cs`), switches to Android if
  needed, and writes a development build to `Builds/PitStopVR.apk` plus `Builds/BuildReport.txt` (size + biggest assets).
  `Builds/` is git-ignored.
- Scene-side performance settings (shadows, merged meshes, lighting) live in the scene builder, so they survive a
  rebuild. **A rebuild wipes the lightmaps: always use Tools > Pit Stop > Rebuild + Bake** (or Bake Lighting after a
  hand edit). The APK build warns if the scene has no lighting data or was changed > 10 min after its bake.

## Settings (what was found -> what it is now)

| Setting | Found | Now |
|---|---|---|
| Active platform | Windows | Android (the build switches it) |
| App | `com.Unity.ModernRoom` "Modern Room" (template) | `com.TylerSeitz.PitStopVR` "Pit Stop VR", company Tyler Seitz (OK'd) |
| Scripting / CPU | IL2CPP, ARM64 | same |
| Min API level | 32 | same (Quest minimum) |
| Graphics API | OpenGLES3, Vulkan | **Vulkan only** |
| Texture compression | Generic | **ASTC** |
| XR | OpenXR loader only, Meta Quest feature + Oculus Touch profile on, targets incl. Quest 3 (`eureka`), Single Pass Instanced | same (the old Oculus loader is not active) |
| Enabled scenes | `Create-with-VR-Starter-Scene` (first!) + `PitStop_Greybox` | **`PitStop_Greybox` only** |
| Static batching | on | on |
| Quality level for Android | Medium, no URP asset of its own (shared project asset) | Medium -> **`Assets/Settings/URP_Quest.asset`** |
| MSAA | off | **4x** |
| HDR / render scale | off / 1.0 | same |
| Depth / opaque texture | off / off | same (nothing uses them) |
| Main light shadows | on, 50 m, 1 cascade, 2048, light set to soft | **on, 15 m, 1 cascade, 1024, hard** (20 m until 2026-11-01) |
| Mixed lighting | off | **on** (needed for the Mixed sun, 2026-11-01) |
| Additional lights | per pixel (none in the scene) | **off** |
| Soft shadows | off | off |
| Renderer intermediate texture | **Always** (extra full-screen copy every frame) | **Auto** |
| Post-processing | none (no volumes, camera post off) | none |
| SRP Batcher | on | on |
| Target frame rate | runtime default | 72 Hz is what the Quest runtime gives an app that doesn't ask for more; nothing to set |

Lights: one directional light (the sun), **Mixed, Subtractive** since 2026-11-01 (see "Lighting setup"). The
release-light lamps and the gun status ring are emissive materials, no lights.

GPU instancing: off on all materials, and it would not help: with the SRP Batcher on, URP Lit materials go through the
SRP Batcher, which ignores instancing.

Audio: all 15 clips use the PitAudioSetup import settings (Vorbis q0.6; SFX decompress on load, loops compressed in
memory, ambience streamed; 3D clips forced to mono) - checked again this session.

## Scene changes (builder)

- **Shadows trimmed** (`TrimShadows`): neighbour garages/boxes, closed buildings, back wall, grandstand, track and pit
  wall (incl. the 41 fence posts) neither cast nor receive; floors, lane markings, fascia, the debug panel, teleport
  anchors, every flat quad (lines, screens) and every TextMeshPro label don't cast. Casting renderers 207 -> 57.
- **Environment boxes merged** (`CombineStaticGeometry`): in URP, static batching still issues one draw per renderer, so
  the greybox boxes of Garages, PitLane, NeighbourBoxes, PitWall, Track and Grandstand are merged into one mesh per
  material (13 meshes). The originals keep their colliders. Enabled mesh renderers 220 -> 109. _Replaced 2026-10-31 /
  2026-11-01 by `StaticMeshCombiner` (merges at load, lightmap-aware), see "Baked lighting"._
- `ResultsPanel` is static now (it was created after the environment static pass).

## Lighting setup (2026-11-01)

All of it is set by the scene builder / editor scripts, so a Rebuild + Bake reproduces it.

- **Sun:** Mixed, scene Lighting Mode **Subtractive** (cheapest on Quest). Static scenery gets baked direct light,
  bounce and shadows; moving things (car, wheels, jacks, gun, wing) get realtime light from the sun plus light probes
  and cast realtime shadows onto the baked ground, darkened to `RenderSettings.subtractiveShadowColor`
  (0.45, 0.49, 0.58), picked to match the baked shadows. URP: mixed lighting on, shadows 15 m / 1 cascade / 1024 / hard.
- **Lighting settings** (`Assets/Settings/PitStop_Lighting.lighting`): baked GI only, Progressive **GPU**, 10 texels/m,
  one **1024** atlas (max set to 1024 and "repack underutilized" off: Unity's default split the same texels into three
  512 maps, which made the merged meshes split three ways), compressed (ASTC 6x6 on Quest), direct 32 / indirect 128 /
  environment 128 samples, 2 bounces, AO on (0.6 m, indirect 0.6, direct 0), **non-directional**. Bake ~1 min on the
  RTX 4070 Ti.
- **Ambient:** the Trilight gradient (sky 0.62/0.68/0.78, equator 0.5, ground 0.36/0.35/0.33) is baked into the
  lightmaps and the ambient probe.
- **Lightmap UVs:** generated on import (F1CarImportRules) for everything in `Assets/Models/Environment/`, `F1_Car_LOD`
  and the static props TireRack, TireWall, UsedTireCart, ReleaseLight; the wing stand and gun hook are builder
  primitives (they come with lightmap UVs). Car, wheels, wings, jacks, gun: no lightmap UVs, light probes.
- **Lightmap scale** (x 10 texels/m): our garage 1.5, our box floor slab (x -12..12) 1.5, neighbour garages 0.5,
  neighbour boxes 0.4, pit wall near the box / timing stand 0.6, pit wall beyond x +-30 0.25, closed garages 0.25,
  rest of the lane 0.3, track + track wall + grandstands 0.2. The lane floor is three slabs now so the box gets the
  texels.
- **ENV_Glow** light strips: baked emissive (x3), they light the garage interior.
- **Light probes** (252): 1.5 m grid over our garage (from in front of the tyre wall) + box + fast-lane edge at 0.4 and
  1.6 m, kept out of the walls/cabinets/tyre wall; 3 m grid over the car's S-curves; a line every 6 m along the fast
  lane for the drive in/out.
- **Reflection probes:** baked, box projection, 128 px: one in our garage, one over the box.
- **Static flags:** everything under `--- ENVIRONMENT ---` (incl. the static pit props) is fully static (Contribute GI).
- **Shadow casting:** static scenery casts into the lightmaps (On at bake time) and stops casting realtime shadows once
  merged at load; release light (kept separate) the same. Off: wheel nuts, release button, holster clip/strap, gun
  status ring, debug panel, anchors, flat quads, text. Casting renderers at runtime: 18 (car, wheels, jacks, gun, wing).

## Baked lighting (2026-11-01, fixed measuring method)

Play mode, one camera at 1832 x 1920 / 90 deg, **disabled** and rendered once per frame (idle frame = 1 batch). "Before"
= the scene at the start of this session (the old method's numbers halved, which is exact: both renders were the same).
mid_stop here = the same camera with the car parked (no stop running).

| View | Batches before -> after | SetPass | Triangles | Shadow casters |
|---|---|---|---|---|
| player_start | 95 -> **80** | 8 -> 14 | 72k -> 72k | 54 -> 26 |
| overview | 134 -> **143** | 14 -> 12 | 100k -> 96k | 1 -> 0 |
| mid_stop | 117 -> **94** | 9 -> 13 | 91k -> 76k | 66 -> 26 |
| garage | 115 -> **93** | 10 -> 13 | 70k -> 50k | 49 -> 20 |

All views are under the targets (< 150 batches, < 100 SetPass, < 150k triangles). SetPass went up a little: lightmapped
and realtime-lit objects use different shader variants. Overview went up by 9 batches: the greybox lane/track pieces are
now merged per 24 m chunk too (so they can be culled at the box), which is more pieces from far above.

What changed, step by step (batches player_start / overview, shadow casters at player_start; old-method numbers halved):
1. Bake (Subtractive) with the scenery merged lightmap-aware and its realtime shadows off: 95 / 134 -> 92 / 156,
   casters 54 -> 38. Overview got worse: the bake had made three 512 lightmaps and merged meshes split by lightmap.
2. One 1024 lightmap, static pit props merged (except the release light, whose lamps are swapped at runtime) with their
   realtime shadows off, wheel nuts not casting: 85 / 144, casters 31.
3. Rack, cart and tyre wall made Read/Write so they actually merge; release button, holster clip/strap and gun ring not
   casting: **80 / 143, casters 26**.
4. Garage lightmap scale 1.2 -> 1.5 (fewer blotches; no draw-count effect).
5. Not done: **occlusion culling** (everything is under target, the merged chunks are big so little would be culled,
   and it costs CPU on Quest); smaller merge chunks.
6. Checked: neighbour garages and LOD cars use per-colour materials (ENV_Team_*, F1_Team_*), no property blocks, so they
   merge/batch normally. Unity's static batching isn't what merges the scenery: `StaticMeshCombiner` does (the pieces
   are excluded from static batching), the frame shows one draw per merged mesh.

**Bug found and fixed:** the merge at load also merged the pit board's TextMeshPro text (the timing stand is under the
merged PitWall group), so "BOX: ..." / "FRONT WING" / "LAST" froze at their first text since the environment-art
commit. Text is never merged now (checked: CycleCall changes the board).

## Numbers (editor, one eye) - old method, counted twice

Measured in Play mode with a camera at 1832 x 1920 (one Quest 3 eye at render scale 1.0) and 90 deg FOV, reading
Unity's render counters (idle frame = 0, so nothing else is counted). The headset renders both eyes in one pass
(Single Pass Instanced): batches and SetPass stay about the same, the GPU draws the triangles twice.

| View | Batches before -> after | SetPass | Triangles | Shadow casters |
|---|---|---|---|---|
| player_start | 192 -> **168** | 20 -> 18 | 77k -> 75k | 256 -> 98 |
| overview (high, whole pit) | 350 -> **204** | 20 -> 16 | 131k -> 68k | 288 -> 2 |
| mid_stop (car lifted, gun on FR nut, wheels, jacks) | 258 -> **198** | 28 -> 26 | 104k -> 103k | 366 -> 120 |
| garage (box looking into the garage) | 248 -> **200** | 22 -> 20 | 110k -> 110k | 158 -> 84 |

Targets for Quest 3: < 150k triangles in view (OK everywhere), < 100 SetPass calls (OK, 16-26), **< 150 batches: over
by 20-55 in every view.**

What the batches are (player_start): main pass ~90 batches / 38k triangles, the sun's shadow pass the other ~80 batches
and doubles the triangles. Everything that still casts (car, wheels, jacks, gun, rack, cart, tyre wall, garage walls) is
within 12 m of the box, so a shorter shadow distance changes nothing (tested 12 m). With the SRP Batcher the draws are
cheap (SetPass is tiny), so this may well hold 72 Hz - the headset numbers will tell.

If the headset is short on CPU/GPU, in this order:
1. Bake the static lighting/shadows (garage, walls, floors) and keep realtime shadows only for the car and the props
   (Mixed lights, Shadowmask or Subtractive). This removes most of the shadow pass.
2. Wheels in the rack/cart and on the tyre wall, the debug panel and small props: shadows off (they're close to the floor).
3. Dynamic resolution / foveated rendering (OpenXR `FoveatedRenderingFeature`) if the GPU is the limit.

### After the environment art (2026-10-31) - old method, counted twice

Same method, after swapping the greybox garages, pit wall, timing stand, grandstand and neighbour cars for the
Blender-script art. The art pieces are merged at load by `StaticMeshCombiner` (one mesh per material per 24 m of X;
merged in Play mode only, so these are Play-mode numbers). Open garages cast shadows now (their roofs shade the
interiors).

| View | Batches (baseline -> now) | SetPass | Triangles | Shadow casters |
|---|---|---|---|---|
| player_start | 168 -> **190** | 18 -> 16 | 75k -> **204k** | 98 -> 108 |
| overview | 204 -> **268** | 16 -> 28 | 68k -> **299k** | 2 -> 2 |
| garage (box looking in) | 200 -> **238** | 20 -> 20 | 110k -> **145k** | 84 -> 102 |
| box -> grandstand (new) | – | 4 | 107k | 0 |

Where the extra triangles come from, by switching each group off (player_start / overview, counter units):
grandstands -68k / -75k, track wall -25k / -44k, pit wall -18k / -44k, garages (incl. their shadows) -19k / -51k,
neighbour LOD cars 0 / -18k. Raw piece counts: grandstand bay ~3.4k triangles x 12, pit/track wall module 630-690 x 40
each, garage ~2k x 13, LOD car 2.3k x 4.

**Trimmed 2026-11-01** (`ArtSource/build_environment.py`): wall modules not bevelled + 5 fence cables instead of 9
(pit wall 628 -> 132, track wall 692 -> 160 triangles per module), spectators without legs (bay 3.4k -> 2.4k), and a
`Grandstand_10m_Far` bay with one block per two seats (1.4k) for the six bays at |x| >= 35.

| View | Triangles before trim -> after | Batches |
|---|---|---|
| player_start | 204k -> **144k** | 190 |
| overview | 299k -> **200k** | 268 |
| garage | 145k -> **141k** | 230 |
| box -> grandstand | 107k -> **54k** | 30 |

Triangles are now under the 150k budget where the player stands (overview is a high camera nobody sees in VR).
Batches are still over 150, mostly the shadow pass. Next options:
1. Bake lighting, then turn shadow casting off on the garages (the roof shade would come from the lightmap).
2. Smaller merge chunks (10-12 m) so more of the walls/stands get culled when looking along the lane.

## Build report

Development build, IL2CPP ARM64, Vulkan, ASTC. First build (incl. the platform switch) 4 min, incremental ~15 s.

- **APK: 77.7 MB** after the bake (2026-11-01, was 68.1 MB): the lightmapped/mixed Lit shader variants (Lit.shader
  562 KB -> 2.1 MB), Read/Write copies of the merged meshes, the 1024 lightmap (683 KB) and the reflection probes.
  0 errors; the 6 warnings were the MCP plugin's own connection messages logged during the build.
- APK before: 68.1 MB (53.5 MB before switching the entry point to Game Activity, which adds the AndroidX/GameActivity
  libraries; Meta's OpenXR validation requires it for Unity 6).
- **Errors / warnings: 0 / 0** on the final build. Fixed on the way: a NullReferenceException in OpenXR's Meta Quest
  build validation (it reads the build target group *selected* in Build Settings, which was still Standalone; the build
  script now selects Android), the Game Activity requirement, and the "Prioritize Input Polling" latency recommendation.

Largest assets in the build:

| Size | Asset | Note |
|---|---|---|
| 2775 KB | URP `PostProcessing/UberPost.shader` | pulled in by the renderer's post-processing data; we use no post-processing |
| 2731 KB | Splash Screen Unity Logo | Unity splash (Personal licence) |
| 2731 KB | XRI Starter Assets `Textures/DefaultMaterial_AO.png` | controller model texture |
| 1998 KB | XRI Starter Assets `Sprites/LegibilityMask.png` | rig UI sprite |
| 1053 KB | TextMesh Pro `LiberationSans SDF.asset` | font atlas for all labels |
| 562 KB | URP `Lit.shader` | |
| 559 KB | `Resources/unity_builtin_extra` | |
| 345 KB | TextMesh Pro `LiberationSans.ttf` | |
| 342 KB | ProBuilder `GridBox_Collider.png` | from a ProBuilder material somewhere in the starter content |
| 342 KB | ProBuilder `GridBox_Trigger.png` | same |

Size isn't a problem for a class project. Easy trims later: remove the post-processing data from `URP_Quest_Renderer`
(drops UberPost), shrink/compress the two starter-asset textures, find what references the ProBuilder grid materials.

## How to test on the headset (Tyler)

1. Turn on developer mode for the Quest 3 (Meta Horizon phone app > Devices > Developer mode), plug it in with USB-C and
   allow USB debugging in the headset.
2. Install the APK, either:
   - **Meta Quest Developer Hub**: drag `Builds/PitStopVR.apk` onto the device page, or
   - **adb** (comes with Unity's Android module, `...\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools`):
     `adb install -r Builds/PitStopVR.apk`
3. In the headset: Library > Unknown Sources (or "Apps" filter) > **Pit Stop VR**.
4. **OVR Metrics Tool** (from the Meta Horizon store / MQDH): turn on the overlay, enable at least FPS, CPU level, GPU
   level, GPU utilisation, app frame time (CPU and GPU).
5. Look for:
   - **FPS steady at 72** (no dips when the car drives in/out or while you work on the car).
   - **Frame time < 13.9 ms** (1000 / 72). If GPU time is the bigger one, it's rendering (shadows, overdraw); if CPU is,
     it's draw calls / scripts / physics.
   - **CPU/GPU level**: the runtime raises them when the app needs it; staying at the top levels all the time means
     there's no headroom.
   - Check: player start, standing at the box during a full stop (gun, jacks, wheels in hand), the car arriving and
     leaving, and looking at the grandstand.
6. Note the numbers in this file (a "Headset" table under Numbers).

## Risks for the upcoming art (keep it cheap)

- **Draw calls**: every separate mesh/material costs a draw (and another in the shadow pass if it casts). Keep props as
  few meshes as possible, share materials (the palette texture approach is good), and let the builder merge static
  environment pieces.
- **Shadows**: only things that move or are close and important should cast realtime shadows; plan to bake the rest.
- **Triangles**: ~75-110k per eye now. Budget ~150k: the car can take more detail, background (grandstand, neighbour
  garages, track) should stay low-poly.
- **Textures**: ASTC; keep 1024 or less for props, 2048 at most for the car; mipmaps on; one atlas/palette where possible.
- **Transparency / overdraw**: avoid big transparent surfaces (glass, smoke, foliage cards); Quest is fill-rate bound.
- **Shaders**: URP Lit/Simple Lit only; no post-processing (if anything, only tonemapping), no depth/opaque texture.
- **Lights**: no realtime point/spot lights; fake glow with emissive materials.
- **Text**: TextMeshPro labels are cheap but each is a draw; don't add dozens.
- **Physics**: wheels/jacks/wing use few simple colliders; keep mesh colliders convex and low-poly.

## Game loop (2026-11-15)

Same method as "Baked lighting" (Play mode, one disabled camera at 1832 x 1920 / 90 deg rendered once per frame, XR
camera off; now a tool: `Assets/Scripts/Dev/PerfProbe.cs`).

| View | State | Batches | SetPass | Triangles | Shadow casters |
|---|---|---|---|---|---|
| player_start | menu (no car, start panel) | 46 | 15 | 49k | 6 |
| overview | menu | 97 | 15 | 83k | 0 |
| player_start | race, heavy rain, car 1 in the box, car 2 queued | **87** | 17 | 72k | 26 |
| screens (garage -> TV + tower) | same | 58 | 17 | 40k | 1 |
| overview | same | 166 | 19 | 108k | 0 |

- Where the player stands everything is under the targets (150 batches, 100 SetPass, 150k triangles). The worst
  player view went from 94 (mid-stop, before) to 87 here; the screens add 2 meshes + a few TextMeshPro draws, the
  rain 1 draw (<= 195 particles), the second car about 20 draws only while it is on the lane.
- The overview camera (24 m up, nobody sees it in VR) is over 150 batches with both cars out and the race screens on.
- No realtime lights were added. Fog is always on (Linear, far away when dry) so its shader variants are in the APK.
- Sim and screens reuse their buffers (no per-frame allocations by design: StringBuilder texts at 4-10 Hz, list-based
  meshes); not yet checked with the profiler on the device.
- APK: 77.8 MB (was 77.7), 0 errors.
- Still to do on the headset: FPS in heavy rain with both cars on the lane, and whether the fog shows as in the Editor.

## Scenery (2026-11-26)

Same method (PerfProbe, one 1832 x 1920 eye, 90 deg; far clip now 1000 m for the horizon). Scenery = pit building upper
floors, garage dressing, crews, track dressing, bridges, horizon, flags (`Assets/Editor/SceneryBuilder.cs`).

| View | State | Batches | SetPass | Triangles | Shadow casters |
|---|---|---|---|---|---|
| player_start | menu | 95 (was 46) | 31 | 98k (49k) | 6 |
| overview | menu | 201 (97) | 25 | 172k (83k) | 0 |
| garage | menu | 64 | 21 | 77k | 8 |
| screens | menu | 86 | 27 | 88k | 3 |
| player_start | practice, car parked | 135 (~80) | 29 | 140k (72k) | 26 |
| garage | practice, car parked | 137 | 22 | 127k | 28 |

- Main target is now PC VR (design doc: 500-1000 batches, 1-2M triangles on a 4070 Ti): lots of headroom.
- On the Quest fallback the player views are just under its limits (150 batches, 150k triangles) with one car in the box;
  a race with both cars on the lane would go over. If the APK matters, the first things to cut on Android are the far
  dressing (floodlights, sponsor boards, flags) and the neighbour crews.
- Lightmap: still one 1024 atlas (the new static pieces use low scales; people, signs and the horizon are probe-lit or
  unlit and not in the lightmap).

## PC VR (2026-11-26)

Main target: Windows, OpenXR, Quest 3 over Link, RTX 4070 Ti (settings in CLAUDE.md "PC VR"). Same PerfProbe method
(one 1832 x 1920 eye, 90 deg), Editor on the PC quality level (URP_PC: HDR, MSAA 4x, soft shadows, 2 cascades 40 m,
2048 map, SSAO, post-processing), scene built and baked for PC (20 texels/m, 2048 atlas: still one lightmap).

| View | State | Batches | SetPass | Triangles | Shadow casters |
|---|---|---|---|---|---|
| player_start | menu | 182 | 47 | 199k | 12 |
| overview | menu | 387 | 38 | 351k | 0 |
| garage | menu | 119 | 33 | 142k | 9 |
| screens | menu | 167 | 40 | 172k | 3 |
| player_start | practice, car parked | 261 | 46 | 286k | 52 |
| garage | practice, car parked | 236 | 34 | 226k | 30 |

- Batches roughly double against the Quest look: 2 shadow cascades, everything receiving realtime shadows, more
  shadow casters (40 m), SSAO and post-processing passes. All far under the PC targets in the design doc (500-1000
  batches, 1-2M triangles); the 90 fps target (< 11.1 ms, GPU < 6 ms at Link resolution) has to be measured on the
  4070 Ti PC with the headset (the laptop has neither).
- How to run: (1) Quest Link / Air Link on, Link set as the OpenXR runtime (Meta Quest Link app > Settings > General >
  OpenXR Runtime). (2) Either press Play in the Editor (Standalone target, Apply PC Settings once) or run
  `Builds/PC/PitStopVR.exe` (Tools > Pit Stop > Build PC). Check FPS with the Link performance HUD / OVR Metrics.
- Refresh rate: not forced; Link picks it (72/80/90/120 in the Link app). Physics follows it (XRRefreshRate).

## Headset numbers (PC VR, 2026-12-08)

How they are captured (RTX 4070 Ti, i7-13700K, 32 GB, Quest 3 over Link):

1. **Tools > Pit Stop > Build PC (Development, perf log)** → `Builds/PC_Dev/PitStopVR.exe`. `PerfLogger`
   (`Assets/Scripts/Dev/PerfLogger.cs`) starts logging by itself in a development build: one CSV row per second in
   `Builds/PC_Dev/PerfLogs/perf_<date>.csv` (game mode, fps, frame time avg / worst, % of frames over the headset's
   budget = 1000 / refresh rate, CPU and GPU frame time, batches, SetPass, draw calls, triangles, memory) and a
   `_summary.txt` (average fps, 1% / 0.1% lows, worst frame, % over budget, peak memory) when the game quits.
   F10 shows a small fps readout in the desktop mirror window only; F9 starts / stops a log in any build.
2. **Oculus Debug Tool** (`C:\Program Files\Meta Horizon\Support\oculus-diagnostics\OculusDebugTool.exe`) > Performance
   HUD: Performance Summary (app fps, dropped frames, performance headroom) and App Render Timing (app GPU time):
   screenshot both during a stop in the rain.
3. Task Manager > Performance (GPU / CPU / memory) screenshot during the race.
4. Play one full Normal race (start panel → setup → race → end panel), with at least one stop in the rain if the
   weather allows. Quit from the end panel so the summary is written.

Captured 2026-12-09: one full Normal race, development build, Quest 3 over Link at 90 Hz. Files in
[`Performance/2026-12-09_headset-race/`](Performance/2026-12-09_headset-race/) (CSV, summary, chart, Task Manager).

| Measure | Target | Race (374 s) | Whole session (532 s, incl. loading) |
|---|---|---|---|
| Average fps | ≥ 90 (72 on Quest) | 90.0 | 89.6 |
| 1% low fps | ≥ 80 | not split out by the log (slowest second 89.9) | 86.7 |
| Worst frame | — | 13.4 ms | 351 ms (startup) |
| Frames over budget (> 5% over 11.1 ms) | < 1% | 0.17% | 0.53% |
| GPU frame time (avg) | < 11.1 ms | 1.4 ms | 1.4 ms |
| Batches (avg / highest second) | 500-1,000 | 347 / 570 | 312 / 570 |
| Triangles (avg / highest second) | 1-2M | 528k / 832k | 484k / 832k |
| Peak memory (used / graphics) | — | 1,037 / 822 MB | 1,041 / 822 MB |

![Frame rate and GPU time through the session](Performance/2026-12-09_headset-race/fps_gpu_chart.png)

- Slow frames: the first 4 s after launch (25-56 fps), one 37 ms hitch when race setup opened, and quitting.
- The log's `cpu_ms` (11.1 ms) tracks the whole frame including the wait for the headset, so it says nothing about CPU headroom.
- Task Manager around the end of the session: 3D engine about 13%, video encode (Link) about 17%.
- The Oculus Debug Tool HUD could not be captured, so there are no compositor dropped-frame numbers.
