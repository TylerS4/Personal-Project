# Pit Stop VR – performance (Quest 3 standalone)

_Baseline taken 2026-10-31, before any headset test. Numbers are from the editor and the build report; the headset
numbers (OVR Metrics) are still to come from Tyler's playtest._

## How to build

- Menu **Tools > Pit Stop > Build Quest APK** (or batch mode:
  `Unity.exe -batchmode -quit -projectPath . -executeMethod BuildScript.BuildQuestApk`).
- It runs **Tools > Pit Stop > Apply Quest Settings** first (`Assets/Editor/QuestSettings.cs`), switches to Android if
  needed, and writes a development build to `Builds/PitStopVR.apk` plus `Builds/BuildReport.txt` (size + biggest assets).
  `Builds/` is git-ignored.
- Scene-side performance settings (shadows, merged meshes) live in the scene builder, so they survive a rebuild.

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
| Main light shadows | on, 50 m, 1 cascade, 2048, light set to soft | **on, 20 m, 1 cascade, 1024, hard** |
| Additional lights | per pixel (none in the scene) | **off** |
| Soft shadows | off | off |
| Renderer intermediate texture | **Always** (extra full-screen copy every frame) | **Auto** |
| Post-processing | none (no volumes, camera post off) | none |
| SRP Batcher | on | on |
| Target frame rate | runtime default | 72 Hz is what the Quest runtime gives an app that doesn't ask for more; nothing to set |

Lights: one realtime directional light (the sun), hard shadows. The release-light lamps and the gun status ring are
emissive materials, no lights. Ambient = skybox, no baked lighting yet.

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
  material (13 meshes). The originals keep their colliders. Enabled mesh renderers 220 -> 109.
- `ResultsPanel` is static now (it was created after the environment static pass).

## Numbers (editor, one eye)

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

### After the environment art (2026-10-31)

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

- **APK: 68.1 MB** (53.5 MB before switching the entry point to Game Activity, which adds the AndroidX/GameActivity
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
