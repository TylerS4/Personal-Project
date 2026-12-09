# Pit Stop VR – progress log

Screenshots are rendered by `Assets/Editor/ProgressCapture.cs` (**Tools > Pit Stop > Capture Progress Shots**) from the
same named viewpoints every session (1920x1080), so before/after shots line up:
`overview`, `topdown`, `player_start`, `car_closeup`, `garage`, `jacks`, `wheel_gun`, `pit_wall`.

---

## 2026-10-31 – Baseline (built before screenshots started)

Everything below was built before this log existed. Edit-mode shots show the scene as the builder makes it (the car's
wheels and the rack wheels are spawned at runtime, so they only show in the Play-mode feature shots).

- **F1 car + props art:** Blender-script F1 car (chassis, front/rear wheels, slick and grooved, three front wings) and
  pit props (tyre rack, tyre wall, used-tyre cart, wheel gun, front/rear jacks, release light), all made for the project, logged
  in `ASSETS.md`. The car replaced the greybox car.
- **Full pit area layout:** garages (ours + team-coloured neighbours), working lane, fast lane, pit wall with the
  timing stand, track, grass and grandstand; teleport area, anchors and invisible boundary walls around our box.
- **Car drive in/out + debug panel:** the car drives along the CarPath (straights + S-curves into and out of the box),
  brakes to a stop exactly on the marker, wheels roll; a garage debug panel with SEND CAR / RELEASE buttons and status.
- **Jacks:** front and rear jacks you push across the floor into sockets under the car, then pull the lever down to
  lift the car; pull a lowered jack back out by its handle.
- **4-corner wheel change with the wheel gun:** all four hubs have wheel sockets; the gun loosens/tightens the nut
  (ring cue on the nut, trigger held 0.4 s); wheels only come off when the car is lifted and the nut is loose.
- **Tyre compounds + wall/rack/cart + two-hand carry:** Soft/Medium/Hard/Inter/Wet with the call on the pit board;
  infinite supply from the tyre wall, ready rack, used-tyre cart; one hand = heavy (drops, trails), two hands = exact;
  wrong / mixed compounds are flagged on the panel.

Edit mode (scene as built):

| | |
|---|---|
| ![overview](2026-10-31_baseline/baseline_overview.png) overview | ![topdown](2026-10-31_baseline/baseline_topdown.png) topdown |
| ![player_start](2026-10-31_baseline/baseline_player_start.png) player_start | ![car_closeup](2026-10-31_baseline/baseline_car_closeup.png) car_closeup |
| ![garage](2026-10-31_baseline/baseline_garage.png) garage | ![jacks](2026-10-31_baseline/baseline_jacks.png) jacks |
| ![wheel_gun](2026-10-31_baseline/baseline_wheel_gun.png) wheel_gun | ![pit_wall](2026-10-31_baseline/baseline_pit_wall.png) pit_wall |

Play mode (features in action, driven by script):

| | |
|---|---|
| ![car arriving](2026-10-31_baseline/feature_car_arriving.png) car on the S-curve into the box | ![jacks lifted](2026-10-31_baseline/feature_jacks_lifted.png) both jacks socketed and lifted |
| ![gun on nut](2026-10-31_baseline/feature_gun_on_nut.png) gun engaged on the FR nut (ring cue) | ![wheel change](2026-10-31_baseline/feature_wheel_change.png) FL off, Soft wheel carried in two hands |
| ![compounds](2026-10-31_baseline/feature_compounds.png) tyre wall bays + rack with the called compound | ![wrong compound](2026-10-31_baseline/feature_wrong_compound.png) panel showing a red compound mistake |

---

## 2026-10-31 – release-light-timer

- **Release light:** off while the car is away/leaving, red while arriving or not safe, green once all four corners are
  tight and both jacks are lowered and out of their sockets (`ReleaseLight.cs`, swaps the lamp materials).
- **RELEASE button:** green mushroom button on the light post, facing the box. Green = car leaves; red = UNSAFE
  penalty ("UNSAFE: FR LOOSE", once per stop) and the car stays. Auto-release is off by default now; the debug panel's
  RELEASE stays as a dev override.
- **Stop timer + scoring:** timer from "car stopped" to release; +5 s per wrong-compound corner, +10 s mixed, +5 s
  unsafe release. At release every corner is judged, touched or not (an instant release on the arrival tyres = 4 x WRONG).
  Last 5 results + best clean total.
- **Screens:** the TV over the garage shows the running timer, then the result and BEST; a results panel next to it
  lists the last 5 stops with mistakes in red; the pit board shows "LAST 20.3 s" under "BOX: MEDIUM".

After (Edit mode, same views as the baseline):

| | |
|---|---|
| ![overview](2026-10-31_release-light-timer/after_overview.png) overview | ![topdown](2026-10-31_release-light-timer/after_topdown.png) topdown |
| ![player_start](2026-10-31_release-light-timer/after_player_start.png) player_start | ![car_closeup](2026-10-31_release-light-timer/after_car_closeup.png) car_closeup |
| ![garage](2026-10-31_release-light-timer/after_garage.png) garage | ![jacks](2026-10-31_release-light-timer/after_jacks.png) jacks |
| ![wheel_gun](2026-10-31_release-light-timer/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-10-31_release-light-timer/after_pit_wall.png) pit_wall |

Play mode:

| | |
|---|---|
| ![light red](2026-10-31_release-light-timer/feature_light_red.png) light red (FR loose), RELEASE button on the post | ![light green](2026-10-31_release-light-timer/feature_light_green.png) light green: all tight, jacks out |
| ![unsafe release](2026-10-31_release-light-timer/feature_unsafe_release.png) RELEASE pressed on red: UNSAFE penalty, car stays | ![results board](2026-10-31_release-light-timer/feature_results_board.png) TV result + BEST, last-stops panel |

---

## 2026-10-31 – sound

- Every pit-stop action has a sound: wheel gun whine + "brrap" (higher when tightening), jack lift/drop clunks + seat
  tick + rolling rattle by speed, wheel thud on hub/rack/cart and rubber bump on hard hits, release light beep, button
  click + UNSAFE buzzer, pit-limiter engine with launch pitch-up and a little Doppler, stop chime, crowd + track ambience.
- `PitAudio.cs` (scene events) + `WheelAudio.cs` (on the wheel prefab) only listen to existing events; no gameplay changes.
- Mixer `Assets/Audio/PitStop.mixer`: Master > SFX, Car, Ambience; every source routed. Quest import settings (Vorbis;
  short SFX decompress on load, loops compressed in memory, ambience streamed; 3D sounds forced to mono).

| Sound | File | Source |
|---|---|---|
| Jack lifted / lowered / seats in socket | impactMetal_heavy_000, impactMetal_medium_001, impactMetal_light_002 | Kenney Impact Sounds (CC0) |
| Wheel snaps onto hub/slot, rubber bump | impactSoft_heavy_001, impactSoft_medium_000 | Kenney Impact Sounds (CC0) |
| Release button click, UNSAFE buzzer, green beep, stop chime | click_002, error_006, confirmation_001, bong_001 | Kenney Interface Sounds (CC0) |
| Grandstand crowd | crowd_shouting_0 | OpenGameArt, starninjas (CC0) |
| Wheel gun loop + brrap, limiter engine, jack rattle, distant track | gun_whine_loop, gun_brrap, engine_limiter_loop, jack_rattle_loop, track_distant_loop | generated: `ArtSource/Audio/generate_sfx.py` |

After (Edit mode; sound doesn't change the views):

| | |
|---|---|
| ![overview](2026-10-31_sound/after_overview.png) overview | ![topdown](2026-10-31_sound/after_topdown.png) topdown |
| ![player_start](2026-10-31_sound/after_player_start.png) player_start | ![car_closeup](2026-10-31_sound/after_car_closeup.png) car_closeup |
| ![garage](2026-10-31_sound/after_garage.png) garage | ![jacks](2026-10-31_sound/after_jacks.png) jacks |
| ![wheel_gun](2026-10-31_sound/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-10-31_sound/after_pit_wall.png) pit_wall |

![mixer](2026-10-31_sound/feature_mixer.png) Audio Mixer: Master > SFX, Car, Ambience

---

## 2026-10-31 – playtest-fixes-1

- **Nut you can see + gun status light:** each wheel's nut sits flush when tight and 30 mm out when loose; while the gun
  works it spins (5 turns in 0.4 s) and travels, ending exactly in place. The gun's ring light is dim amber when lined
  up, amber while running, then flashes green x3 (tightened) or orange x3 (loosened). Green lamp glow toned down
  (it washed out to cyan, also on the release light).
- **Screens on the garage +X wall:** TV (live timer) near the opening and the results panel further back, both 2.5 m
  up and angled 35 deg toward the box.
- **Jacks easier to grab:** a big grab volume around the T-bar and upper shaft (physics-free "GrabZone" layer that the
  hands can see); grabbing it picks up a free jack or works the lever on a socketed one, never both. Hover = brighter
  handle.
- **Hip holster for the wheel gun:** follows the body (head dropped to 0.95 m, 0.22 m to the right, yaw only,
  smoothed, snaps after teleport); the holstered gun can't push the player or the car.

After (Edit mode):

| | |
|---|---|
| ![overview](2026-10-31_playtest-fixes-1/after_overview.png) overview | ![topdown](2026-10-31_playtest-fixes-1/after_topdown.png) topdown |
| ![player_start](2026-10-31_playtest-fixes-1/after_player_start.png) player_start | ![car_closeup](2026-10-31_playtest-fixes-1/after_car_closeup.png) car_closeup |
| ![garage](2026-10-31_playtest-fixes-1/after_garage.png) garage | ![jacks](2026-10-31_playtest-fixes-1/after_jacks.png) jacks |
| ![wheel_gun](2026-10-31_playtest-fixes-1/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-10-31_playtest-fixes-1/after_pit_wall.png) pit_wall |

Play mode:

| | |
|---|---|
| ![nut tight](2026-10-31_playtest-fixes-1/feature_nut_tight.png) nut flush (tight) | ![nut loose](2026-10-31_playtest-fixes-1/feature_nut_loose.png) nut backed out 30 mm (loose) |
| ![gun light](2026-10-31_playtest-fixes-1/feature_gun_light.png) gun light flashing green after tightening | ![screens](2026-10-31_playtest-fixes-1/feature_screens_wall.png) screens on the +X wall, from the FR anchor |
| ![holster](2026-10-31_playtest-fixes-1/feature_holster.png) gun in the hip holster | |

---

## 2026-10-31 – front-wing

- **Front wing change:** the car can arrive with a damaged front wing (pit board shows "FRONT WING" in orange). Lift
  the nose with the front jack, pull the damaged wing off with two hands, put it in the bottom slot of the new
  two-level wing stand, and fit the spare High wing from the top slot.
- **Rules:** the wing only comes off with the car stopped and the front jack lifted; an empty mount turns the release
  light red ("WING"); leaving with the damaged wing on is "DAMAGED WING", +8 s.
- **Debug panel:** DAMAGE NEXT button (ON/OFF, key D) damages the next car; FILL RACK also refills the spare wing.
- Wings carry like the wheels (one hand sags and trails, two hands steady), thud into the mount/stand, and light up
  when hovered.

After (Edit mode):

| | |
|---|---|
| ![overview](2026-10-31_front-wing/after_overview.png) overview | ![topdown](2026-10-31_front-wing/after_topdown.png) topdown |
| ![player_start](2026-10-31_front-wing/after_player_start.png) player_start | ![car_closeup](2026-10-31_front-wing/after_car_closeup.png) car_closeup |
| ![garage](2026-10-31_front-wing/after_garage.png) garage | ![jacks](2026-10-31_front-wing/after_jacks.png) jacks |
| ![wheel_gun](2026-10-31_front-wing/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-10-31_front-wing/after_pit_wall.png) pit_wall |

Play mode:

| | |
|---|---|
| ![damaged wing](2026-10-31_front-wing/feature_damaged_wing.png) car arrived with a damaged wing (board: FRONT WING) | ![wing swap](2026-10-31_front-wing/feature_wing_swap.png) damaged wing carried off in two hands, nose up on the front jack |
| ![wing stand](2026-10-31_front-wing/feature_wing_stand.png) wing stand: spare on top, damaged wing below | |

---

## 2026-10-31 – quest-build

- **First Quest 3 standalone build:** `Tools > Pit Stop > Build Quest APK` builds a development APK to
  `Builds/PitStopVR.apk` (68.1 MB, 0 errors / 0 warnings). Settings live in `Assets/Editor/QuestSettings.cs`
  (Android, IL2CPP ARM64, Vulkan, ASTC, Game Activity, only the pit stop scene, app "Pit Stop VR").
- **Quest URP asset:** MSAA 4x, HDR off, shadows 20 m / 1 cascade / hard, no additional lights, no intermediate
  texture copy, no post-processing.
- **Cheap scene wins:** shadows trimmed on background and flat things (casters 207 -> 57), environment boxes merged
  into one mesh per material (renderers 220 -> 109). Batches 192-350 -> 168-204 per eye, SetPass 16-26, triangles
  68-110k; the shadow pass is what's left over the 150-batch target.
- Numbers, headset test steps and art risks: [Docs/PERFORMANCE.md](../PERFORMANCE.md).

After (Edit mode; looks the same as before, on purpose):

| | |
|---|---|
| ![overview](2026-10-31_quest-build/after_overview.png) overview | ![topdown](2026-10-31_quest-build/after_topdown.png) topdown |
| ![player_start](2026-10-31_quest-build/after_player_start.png) player_start | ![car_closeup](2026-10-31_quest-build/after_car_closeup.png) car_closeup |
| ![garage](2026-10-31_quest-build/after_garage.png) garage | ![jacks](2026-10-31_quest-build/after_jacks.png) jacks |
| ![wheel_gun](2026-10-31_quest-build/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-10-31_quest-build/after_pit_wall.png) pit_wall |

![stats](2026-10-31_quest-build/feature_stats_player_start.png) Player-start view with the measured rendering stats
(the numbers come from the Play-mode measurement; the panel is drawn into the screenshot, it isn't in the game).

---

## 2026-10-31 – environment-art

- **Greybox environment replaced with the Blender-script art** (`Assets/Models/Environment/`): garage modules (ours in
  blue, the four open neighbours in green/red/orange/yellow via a material override on the team slot, closed-door modules
  out to x +-78), PitWall_4m and TrackWall_4m modules every 4 m, the new timing stand (pit board text now on its
  lane-facing screen), and 12 grandstand bays with a seated crowd. Lane, track, grass and white lines are still greybox.
- **Neighbour cars** are now `F1_Car_LOD` in their team colour, parked in their boxes facing +X.
- **Same layout and gameplay:** colliders rebuilt as simple boxes (garage floor/walls/back wall/cabinets, one long pit
  wall and track wall collider, stand desk, neighbour cars). The TV moved 6 cm further into the garage so it clears the
  new pilaster; the teleport area stops at the cabinets (x -5.25). Car path: closest new piece 1.95 m (pit wall).
- **Lighting:** gradient ambient (no baking yet), so the garages under their new roofs aren't black. Merged at load by
  `StaticMeshCombiner` (one mesh per material per 24 m). Triangles went up a lot (player_start 75k -> 204k), see
  [Docs/PERFORMANCE.md](../PERFORMANCE.md).

After (Edit mode):

| | |
|---|---|
| ![overview](2026-10-31_environment-art/after_overview.png) overview | ![topdown](2026-10-31_environment-art/after_topdown.png) topdown (garage roofs now cover the garage) |
| ![player_start](2026-10-31_environment-art/after_player_start.png) player_start | ![car_closeup](2026-10-31_environment-art/after_car_closeup.png) car_closeup |
| ![garage](2026-10-31_environment-art/after_garage.png) garage | ![jacks](2026-10-31_environment-art/after_jacks.png) jacks |
| ![wheel_gun](2026-10-31_environment-art/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-10-31_environment-art/after_pit_wall.png) pit_wall |

Feature shots (Play mode):

| | |
|---|---|
| ![garage interior](2026-10-31_environment-art/feature_garage_interior.png) Garage interior: light strips, tyre wall, cabinets, results screen | ![neighbour boxes](2026-10-31_environment-art/feature_neighbour_boxes.png) Neighbour boxes: LOD cars and garages in team colours, closed modules beyond |
| ![grandstand](2026-10-31_environment-art/feature_grandstand.png) Grandstand bays behind the track wall, seen past the timing stand | |

---

## 2026-11-01 – env-trim

- **Environment art trimmed for Quest** (`ArtSource/build_environment.py`, FBX re-exported): pit/track wall modules
  unbevelled with a 5-cable fence (628/692 -> 132/160 triangles each), spectators are torso + head (bay 3.4k -> 2.4k),
  new `Grandstand_10m_Far` (block crowd, 1.4k) for the six outer bays (|x| >= 35).
- **Triangles per eye:** player_start 204k -> **144k** (under the 150k budget), overview 299k -> 200k, garage 145k ->
  141k, box -> grandstand 107k -> 54k. Batches unchanged (190 at player_start). Colliders/layout unchanged.

After (Edit mode):

| | |
|---|---|
| ![overview](2026-11-01_env-trim/after_overview.png) overview | ![topdown](2026-11-01_env-trim/after_topdown.png) topdown |
| ![player_start](2026-11-01_env-trim/after_player_start.png) player_start | ![car_closeup](2026-11-01_env-trim/after_car_closeup.png) car_closeup |
| ![garage](2026-11-01_env-trim/after_garage.png) garage | ![jacks](2026-11-01_env-trim/after_jacks.png) jacks |
| ![wheel_gun](2026-11-01_env-trim/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-11-01_env-trim/after_pit_wall.png) pit_wall |

Feature shots (Play mode):

| | |
|---|---|
| ![grandstand](2026-11-01_env-trim/feature_grandstand.png) Near bays (people, no legs) behind the 5-cable fence | ![far bays](2026-11-01_env-trim/feature_far_bays.png) Looking along the track: block-crowd far bays from x 35 on |

---

## 2026-11-01 – lighting-bake

- **Baked lighting for Quest:** sun Mixed / Subtractive; one 1024 lightmap (GPU lightmapper, ~1 min), baked gradient
  ambient, glowing ceiling strips, 252 light probes over the garage/box/car path, baked reflection probes in the garage
  and over the box. Only the car, wheels, jacks, gun and wing get realtime light and shadows.
- **Tools > Pit Stop > Rebuild + Bake** (a rebuild wipes the lightmaps); the APK build warns if the bake is missing/stale.
- **Fewer draws:** scenery and static props merged at load with their lightmaps, no realtime shadows from baked things.
  Batches per eye: player_start 95 -> 80, mid-stop 117 -> 94, garage 115 -> 93, overview 134 -> 143 (all < 150).
  Earlier sessions' numbers were counted twice (measuring bug, fixed); details in [PERFORMANCE.md](../PERFORMANCE.md).
- **Fixed:** the pit board text had been frozen by the merge since the environment-art session. APK 68.1 -> 77.7 MB.

After (Edit mode, baked):

| | |
|---|---|
| ![overview](2026-11-01_lighting-bake/after_overview.png) overview | ![topdown](2026-11-01_lighting-bake/after_topdown.png) topdown |
| ![player_start](2026-11-01_lighting-bake/after_player_start.png) player_start | ![car_closeup](2026-11-01_lighting-bake/after_car_closeup.png) car_closeup |
| ![garage](2026-11-01_lighting-bake/after_garage.png) garage | ![jacks](2026-11-01_lighting-bake/after_jacks.png) jacks |
| ![wheel_gun](2026-11-01_lighting-bake/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-11-01_lighting-bake/after_pit_wall.png) pit_wall |

Feature shots (Play mode):

| | |
|---|---|
| ![garage baked](2026-11-01_lighting-bake/feature_garage_baked.png) Garage interior lit by the baked strips and bounce | ![car shadow](2026-11-01_lighting-bake/feature_car_shadow_on_baked_floor.png) Car + jacks casting realtime shadows on the baked box floor |

---

## 2026-11-01 – options-menu

- **In-headset Options menu:** left controller Menu button (Esc in the editor) opens a 0.9 x 0.6 m panel in front of
  you that stays put; the game pauses (car, timer, physics, sound), sticks stop moving you, a dim backdrop goes up.
  Ray and poke both work, also while paused.
- **Tabs:** AUDIO (Master / SFX / Car / Ambience, test click), COMFORT (snap/smooth turn, snap angle, turn speed, move
  on/off + speed, comfort vignette), BODY (holster side + height, calibrate height, seated mode + lift, dominant hand),
  GAMEPLAY (haptics + strength, wheel gun assist, debug panel, reset with a second-press confirm), DISPLAY (garage
  lights 50-150% without realtime lights, brightness for the car/props).
- **Saved between sessions** (`GameSettings`, PlayerPrefs); defaults = how the game played before.
- Verified in Play mode via MCP: pause/resume, every setting reaching its system, persistence, reset, ray + poke.

After (Edit mode; the menu is closed in these):

| | |
|---|---|
| ![overview](2026-11-01_options-menu/after_overview.png) overview | ![topdown](2026-11-01_options-menu/after_topdown.png) topdown |
| ![player_start](2026-11-01_options-menu/after_player_start.png) player_start | ![car_closeup](2026-11-01_options-menu/after_car_closeup.png) car_closeup |
| ![garage](2026-11-01_options-menu/after_garage.png) garage | ![jacks](2026-11-01_options-menu/after_jacks.png) jacks |
| ![wheel_gun](2026-11-01_options-menu/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-11-01_options-menu/after_pit_wall.png) pit_wall |

Feature shots (Play mode, player eye, menu open):

| | |
|---|---|
| ![audio](2026-11-01_options-menu/feature_menu_audio.png) AUDIO | ![comfort](2026-11-01_options-menu/feature_menu_comfort.png) COMFORT |
| ![body](2026-11-01_options-menu/feature_menu_body.png) BODY | ![gameplay](2026-11-01_options-menu/feature_menu_gameplay.png) GAMEPLAY |
| ![display](2026-11-01_options-menu/feature_menu_display.png) DISPLAY | |
| ![garage 50](2026-11-01_options-menu/feature_garage_lights_50.png) Garage lights 50% | ![garage 150](2026-11-01_options-menu/feature_garage_lights_150.png) Garage lights 150% |

## 2026-11-14 – Game loop 1: race sim, TV map, standings tower

- **Race sim** (`Assets/Scripts/Race/`): 10 cars (our #1 and #2 + 8 AI in the four neighbour colours) lap the fictional
  Harrowgate Ring; lap time = base + pace + compound + wear + wet-track mismatch + noise; AI pit on wear and weather
  with imperfect judgement. All numbers in `RaceTuning` (`Assets/Settings/RaceTuning.asset`). Plan: `Docs/GameLoopPlan.md`.
- **TV circuit map** (line mesh, team dots, ours ringed + numbered, pit lane, lap counter, weather icon + forecast) and
  **standings tower** (P1-P10, team bar, number, gap, compound dot + age, PIT tag, our rows highlighted, last stop line).
  One vertex-colour mesh + TextMeshPro each, no render texture. Practice still shows the old timer / LAST STOPS.
- Headless test (20 seeds each): every race finishes; 12 laps = 2.1 stops per AI car (1-4), 8 laps = 1.5; 6-8
  different winners. A full race also ran in Play mode (dev speed 4x). No pit integration yet (automatic crew).
- New capture view `screens`.

After (Edit mode):

| | |
|---|---|
| ![overview](2026-11-14_game-loop-1/after_overview.png) overview | ![topdown](2026-11-14_game-loop-1/after_topdown.png) topdown |
| ![player_start](2026-11-14_game-loop-1/after_player_start.png) player_start | ![car_closeup](2026-11-14_game-loop-1/after_car_closeup.png) car_closeup |
| ![garage](2026-11-14_game-loop-1/after_garage.png) garage | ![jacks](2026-11-14_game-loop-1/after_jacks.png) jacks |
| ![wheel_gun](2026-11-14_game-loop-1/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-11-14_game-loop-1/after_pit_wall.png) pit_wall |
| ![screens](2026-11-14_game-loop-1/after_screens.png) screens | |

Feature shots (Play mode, race running):

| | |
|---|---|
| ![map](2026-11-14_game-loop-1/feature_race_map.png) TV circuit map | ![tower](2026-11-14_game-loop-1/feature_standings.png) standings tower |
| ![finish](2026-11-14_game-loop-1/feature_standings_finish.png) tower at the finish | ![garage](2026-11-14_game-loop-1/feature_screens_from_garage.png) both from the garage |

## 2026-11-15 – Game loop 2: engineer calls, pit board, our cars boxing into the real mechanics

- **Engineer** (`Race/Engineer.cs`): once a lap, 1.3 laps before a pit entry, decides from wear, forecast and wing damage
  whether a car boxes; picks the compound from the laps left. **Pit board** shows each car's call (compound in its
  colour, laps until box, FRONT WING) or its position.
- **Real stop inside the race** (`RaceDirector` + new `PitBox`): the sim car turns into the pit lane -> the real F1Car
  comes in on the sim car's tyres and wing -> existing mechanics -> at the release the fitted compounds, wing and
  `PitStopTimer` penalties go back to the sim. While a car is stopped the race runs at 0.2x (26 s stop = 22 race-s).
  Housekeeping after each stop: cart emptied, used loose wheels and the damaged wing removed, spare wing refilled.
- **Two F1Car instances** share the box (`PitBox.Active`); light, button, gun, timer, sounds and debug panel follow
  the active car. Practice (car 1 parked, debug panel) is unchanged.
- Test tool `Assets/Scripts/Dev/ScriptedPitCrew.cs` (Editor only): does whole stops through the real sockets, jack
  levers, corners and release button. Short race, dry: Typical crew 3 stops of 38-41 s, session 294 s; Fast crew
  3 stops of 26.4 s, session 258 s, no mistakes, no console errors.

After (Edit mode):

| | |
|---|---|
| ![overview](2026-11-15_game-loop-2/after_overview.png) overview | ![topdown](2026-11-15_game-loop-2/after_topdown.png) topdown |
| ![player_start](2026-11-15_game-loop-2/after_player_start.png) player_start | ![car_closeup](2026-11-15_game-loop-2/after_car_closeup.png) car_closeup |
| ![garage](2026-11-15_game-loop-2/after_garage.png) garage | ![jacks](2026-11-15_game-loop-2/after_jacks.png) jacks |
| ![wheel_gun](2026-11-15_game-loop-2/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-11-15_game-loop-2/after_pit_wall.png) pit_wall |
| ![screens](2026-11-15_game-loop-2/after_screens.png) screens | |

Feature shots (Play mode, scripted crew):

| | |
|---|---|
| ![call](2026-11-15_game-loop-2/feature_box_call.png) pit board: both cars called | ![stop](2026-11-15_game-loop-2/feature_stop_in_race.png) car 2 mid-stop, car 1's Hards ready on the rack |
| ![screens](2026-11-15_game-loop-2/feature_screens_during_stop.png) screens during the stop | |

## 2026-11-15 – Game loop 3: second car + double-stack queue

- **Car 2** is a second F1Car instance: yellow T-cam (car 1 black) and the number on the nose and both sides of the
  engine cover fin. It shares the box, jacks, light, button and timer through `PitBox`.
- **Double-stack**: when both cars box together, the second one stops at `CarPath/Queue` (x -22 on the fast lane),
  the race stays slowed, and it drives in as soon as the first is 9 m past the Stop point. The engineer splits two
  wear stops by a lap; rain and wing damage stack. Pit board shows both calls (+ WING, STACK).
- Verified in Play mode (scripted crew, Normal race, late rain): both cars called for Inters on the same lap, car 2
  queued, entered after car 1 left, closest the two cars came was 9.3 m; four clean stops, session 470 s, no errors.

After (Edit mode):

| | |
|---|---|
| ![overview](2026-11-15_game-loop-3/after_overview.png) overview | ![topdown](2026-11-15_game-loop-3/after_topdown.png) topdown |
| ![player_start](2026-11-15_game-loop-3/after_player_start.png) player_start | ![car_closeup](2026-11-15_game-loop-3/after_car_closeup.png) car_closeup |
| ![garage](2026-11-15_game-loop-3/after_garage.png) garage | ![jacks](2026-11-15_game-loop-3/after_jacks.png) jacks |
| ![wheel_gun](2026-11-15_game-loop-3/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-11-15_game-loop-3/after_pit_wall.png) pit_wall |
| ![screens](2026-11-15_game-loop-3/after_screens.png) screens | |

Feature shots (Play mode, scripted crew):

| | |
|---|---|
| ![stack](2026-11-15_game-loop-3/feature_double_stack.png) car 2 queued on the fast lane | ![wide](2026-11-15_game-loop-3/feature_double_stack_wide.png) from above the garage |
| ![board](2026-11-15_game-loop-3/feature_double_stack_board.png) pit board, both cars | ![id](2026-11-15_game-loop-3/feature_car1_id.png) car 1: black T-cam, number, Inters going on |

## 2026-11-15 – Game loop 4: weather, rain visuals, "your call" stops

- **Weather in the race**: four seeded scenarios (dry, late rain, passing shower, wet start drying); the track gets wet
  and dries gradually; the TV shows the track state and the forecast in laps. Slicks on a wet track are very slow,
  rain tyres on a dry one are slow and wear fast. The engineer boxes for the forecast; later rain stops can be
  **YOUR CALL** (any compound, no wrong-compound penalty, the sim decides if it was smart).
- **Visuals** (`WeatherVisuals`, written by a subagent, integrated here): up to 195 rain streaks around the player
  (none under the garage roof), darker sky, fog, dimmed sun and outdoor probes, darker + shinier lane and track
  (runtime material copies), rain loop that is muffled inside the garage. Back to exactly the dry look afterwards.
- Headless, 12 races each: late rain with the right tyres = average position 4.0, with slicks kept on = 9.5.
  Play mode: scripted crew fitting Mediums instead of Wets finished P9 / P10 with 8 mistakes; visuals followed the
  sim (rain 0.94, wetness 0.61 on lap 6). No console errors.

After (Edit mode):

| | |
|---|---|
| ![overview](2026-11-15_game-loop-4/after_overview.png) overview | ![topdown](2026-11-15_game-loop-4/after_topdown.png) topdown |
| ![player_start](2026-11-15_game-loop-4/after_player_start.png) player_start | ![car_closeup](2026-11-15_game-loop-4/after_car_closeup.png) car_closeup |
| ![garage](2026-11-15_game-loop-4/after_garage.png) garage | ![jacks](2026-11-15_game-loop-4/after_jacks.png) jacks |
| ![wheel_gun](2026-11-15_game-loop-4/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-11-15_game-loop-4/after_pit_wall.png) pit_wall |
| ![screens](2026-11-15_game-loop-4/after_screens.png) screens | |

Feature shots (Play mode):

| | |
|---|---|
| ![rain](2026-11-15_game-loop-4/feature_rain.png) heavy rain from the player start | ![dry](2026-11-15_game-loop-4/feature_dry_player_start.png) the same view dry |
| ![garage](2026-11-15_game-loop-4/feature_rain_from_garage.png) from inside the garage (dry) | ![overview](2026-11-15_game-loop-4/feature_rain_overview.png) overview in the rain |
| ![board](2026-11-15_game-loop-4/feature_your_call_board.png) YOUR CALL on the pit board | ![map](2026-11-15_game-loop-4/feature_map_rain_forecast.png) TV: weather icon and forecast |

## 2026-11-15 – Game loop 5: radio voice, placeholder clips, recording import, Voice mixer group

- **Radio** (`RadioVoice` + `RaceRadio`): the engineer speaks his calls as chained fragments with a beep
  ("Car two. Box next lap. Mediums."), reminders, wing damage, rain forecasts, a word after each stop, last lap and
  the result. All 42 lines are listed in `Docs/VoiceLines.md` with their file names.
- **Placeholders**: generated on this machine with Windows TTS (`ArtSource/Voice/generate_placeholder_voice.ps1`),
  logged in ASSETS.md as placeholders. **Import your own**: put `vo_<id>.wav/.ogg/.mp3` in `ArtSource/Voice/` and run
  Tools > Pit Stop > Voice > Import Recordings (no scene rebuild needed; the scene only references `VoiceBank.asset`).
- **Mixer**: new Voice group with a radio band-pass (high-pass 500 Hz, low-pass 3 kHz, light distortion) and a
  "Radio voice" slider in Options > AUDIO. (Voice system written by a subagent, integrated and tested here.)
- Verified in Play mode: a rain race logged every message in order (calls, reminders, rain in two laps / next lap /
  raining, double stack, good / best stop, last lap, flag, positions); slider 50% = -6.02 dB; importing a stand-in
  recording replaced the clip in the bank (0.53 s -> 2.30 s) and was reverted. Not heard by ear yet.

After (Edit mode):

| | |
|---|---|
| ![overview](2026-11-15_game-loop-5/after_overview.png) overview | ![topdown](2026-11-15_game-loop-5/after_topdown.png) topdown |
| ![player_start](2026-11-15_game-loop-5/after_player_start.png) player_start | ![car_closeup](2026-11-15_game-loop-5/after_car_closeup.png) car_closeup |
| ![garage](2026-11-15_game-loop-5/after_garage.png) garage | ![jacks](2026-11-15_game-loop-5/after_jacks.png) jacks |
| ![wheel_gun](2026-11-15_game-loop-5/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-11-15_game-loop-5/after_pit_wall.png) pit_wall |
| ![screens](2026-11-15_game-loop-5/after_screens.png) screens | |

Feature shot (Play mode): ![options](2026-11-15_game-loop-5/feature_options_radio_voice.png) Options > AUDIO with the Radio voice slider

## 2026-11-15 – Game loop 6: start panel, lights out, end screen, scoring, race vs practice

- **Start panel** (world-space uGUI in front of the player start, same look as the Options menu): START RACE Short
  (8 laps, ~5 min) / Normal (12 laps, ~8 min), PRACTICE, OPTIONS, and the saved best result.
- **Start**: GET READY, five red lights on the TV, lights out, crowd swell, "Lights out!" on the radio.
- **End screen**: chequered flag, final classification with points (25-18-15-12-10-8-6-4-2-1), team result, pit stops,
  time in the box, best stop, mistakes, NEW BEST; best result saved in PlayerPrefs. PLAY AGAIN / MENU.
- **Race vs Practice** (`GameFlow`): the game starts at the menu with both cars away. Race: rack empty, debug panel
  hidden. Practice: car 1 parked, rack filled, debug panel (Options toggle still works). A corner panel above the
  cabinets goes BACK TO MENU / ABANDON RACE (second press to confirm).
- Verified in Play mode: menu -> practice (instant release = 4 x WRONG +20 s, scripted stop 26.4 s clean, exactly as
  before) -> menu -> short race from the panel with a scripted crew -> end screen (P7 + P10, 7 points, new best) ->
  play again -> abandon (two presses) -> menu; the best result was still there after restarting Play mode.

After (Edit mode):

| | |
|---|---|
| ![overview](2026-11-15_game-loop-6/after_overview.png) overview | ![topdown](2026-11-15_game-loop-6/after_topdown.png) topdown |
| ![player_start](2026-11-15_game-loop-6/after_player_start.png) player_start | ![car_closeup](2026-11-15_game-loop-6/after_car_closeup.png) car_closeup |
| ![garage](2026-11-15_game-loop-6/after_garage.png) garage | ![jacks](2026-11-15_game-loop-6/after_jacks.png) jacks |
| ![wheel_gun](2026-11-15_game-loop-6/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-11-15_game-loop-6/after_pit_wall.png) pit_wall |
| ![screens](2026-11-15_game-loop-6/after_screens.png) screens | |

Feature shots (Play mode):

| | |
|---|---|
| ![start](2026-11-15_game-loop-6/feature_start_panel.png) start panel with the saved best | ![lights](2026-11-15_game-loop-6/feature_start_lights.png) start lights on the TV |
| ![end](2026-11-15_game-loop-6/feature_end_screen.png) end screen | ![practice](2026-11-15_game-loop-6/feature_practice_mode.png) practice mode |

## 2026-11-15 – Game loop 7: tuning and balance

- **Strategy that weighs the cost**: AI teams and our engineer only stop when the stop saves more than it costs over
  the laps left, and pick the cheapest compound for those laps. Shorter tyre lives and a harder wear cliff give about
  2.2 stops per car in a Normal race and 1.3 in a Short one.
- **AI stops matched to a typical player**: 28 race-s pit lane + 27-37 race-s stationary (about a 38-45 s real stop),
  so a typical crew holds its place, a fast one gains about 10 race-s per stop and a slow one loses 20 or more.
- **13 scripted-crew races through the real mechanics** (table in `Docs/GameLoopPlan.md` "Balance"): Fast 29-43
  points, Typical 11-35, Sloppy 3; wrong tyres in the rain 3-13 points against 28-31; Short races 4-5 min, Normal 7-8.
- Perf check (`Docs/PERFORMANCE.md` "Game loop"): 87 batches / 72k triangles at the player start in the worst case
  (race, heavy rain, both cars on the lane). APK builds (77.8 MB, 0 errors).

After (Edit mode):

| | |
|---|---|
| ![overview](2026-11-15_game-loop-7/after_overview.png) overview | ![topdown](2026-11-15_game-loop-7/after_topdown.png) topdown |
| ![player_start](2026-11-15_game-loop-7/after_player_start.png) player_start | ![car_closeup](2026-11-15_game-loop-7/after_car_closeup.png) car_closeup |
| ![garage](2026-11-15_game-loop-7/after_garage.png) garage | ![jacks](2026-11-15_game-loop-7/after_jacks.png) jacks |
| ![wheel_gun](2026-11-15_game-loop-7/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-11-15_game-loop-7/after_pit_wall.png) pit_wall |
| ![screens](2026-11-15_game-loop-7/after_screens.png) screens | |

Final feature shots (Play mode):

| | |
|---|---|
| ![start](2026-11-15_game-loop-7/feature_start_panel.png) feature_start_panel | ![map](2026-11-15_game-loop-7/feature_race_map.png) feature_race_map |
| ![tower](2026-11-15_game-loop-7/feature_standings.png) feature_standings | ![call](2026-11-15_game-loop-7/feature_box_call.png) feature_box_call |
| ![stack](2026-11-15_game-loop-7/feature_double_stack.png) feature_double_stack | ![rain](2026-11-15_game-loop-7/feature_rain.png) feature_rain |
| ![end](2026-11-15_game-loop-7/feature_end_screen.png) feature_end_screen | |

## 2026-11-26 - Gun and wheel refit (roadmap prompt 1)

- **New wheel gun model wired up**: four box colliders fitted to the mesh (motor housing, nut socket, pistol grip, top
  handle bar), hung on its hook by the top handle loop (turned 90, barrel +X; 0.0 mm overlap with the hook, 57 mm clear
  of the taller refreshed rack). A second hand can hold the top handle (`Attach_FrontGrip`): it steadies the gun but
  doesn't steer it, and takes over the haptics if the first hand lets go.
- **Hip holster pose for the bigger gun**: upright like on the hook, barrel tipped 20 deg down, side offset 0.22 -> 0.25 m.
  Both sides measured: gun 0.17-0.33 m off the head axis, handle at ~1.19 m, nothing in the world inside it.
- **New wheels**: the remodelled meshes have > 255 faces, so the convex collider is now a 24-sided cylinder of the same
  size. Hubs and rack slots seat at 0.00 mm / 0.00 deg; NutPoint sits on the nut tip (0.00 mm) tight, loose and on the
  grooved meshes, all four corners.
- Scripted hand in Play mode: gun lined up on FL and RR -> dim amber + ring cue on the nut (0.0 mm), loosen (nut 0 ->
  30 mm) and tighten (back to 0) with the car on the jacks. No headset test (skipped this round).

After (Edit mode):

| | |
|---|---|
| ![overview](2026-11-26_gun-wheel-art/after_overview.png) overview | ![topdown](2026-11-26_gun-wheel-art/after_topdown.png) topdown |
| ![player_start](2026-11-26_gun-wheel-art/after_player_start.png) player_start | ![car_closeup](2026-11-26_gun-wheel-art/after_car_closeup.png) car_closeup |
| ![garage](2026-11-26_gun-wheel-art/after_garage.png) garage | ![jacks](2026-11-26_gun-wheel-art/after_jacks.png) jacks |
| ![wheel_gun](2026-11-26_gun-wheel-art/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-11-26_gun-wheel-art/after_pit_wall.png) pit_wall |
| ![screens](2026-11-26_gun-wheel-art/after_screens.png) screens | |

Feature shots (Play mode):

| | |
|---|---|
| ![on nut](2026-11-26_gun-wheel-art/feature_gun_on_nut.png) feature_gun_on_nut | ![holstered](2026-11-26_gun-wheel-art/feature_gun_holstered.png) feature_gun_holstered |
| ![hook](2026-11-26_gun-wheel-art/feature_gun_on_hook.png) feature_gun_on_hook | ![wheel](2026-11-26_gun-wheel-art/feature_wheel_closeup.png) feature_wheel_closeup |

## 2026-11-26 - Scenery art placed (roadmap prompt 2)

- **New `Assets/Editor/SceneryBuilder.cs`** (called by the scene builder) places all 32 scenery models: pit building
  upper floors on every garage module, our garage dressed (air boom, telemetry desk with two engineers, helmet shelf,
  nose rack, tool chest, tyre blanket cart), crews in the neighbour garages and on the timing stand, start gantry, pit
  signs, tyre barriers, marshals, TV tower, sponsor boards with the team names, floodlights, swaying grandstand flags,
  footbridges at x +-66, hills / trees / skyline horizon over a matte ground plane, and a podium with the trophy.
- **Hook-ups**: the gantry's five lamps follow the lights-out sequence; the podium appears with the end panel. Each car
  wears its own helmet. Car path ends moved to x +-76 (beyond the bridges), with the AI pit lane time and stop cost
  raised by the same 5.5 race-s so real and AI stops stay matched.
- Checks (scripted, Play mode): car in/out clearances (closest: air boom 1.35 m, pit entry sign 0.99 m), bridge deck
  5.65 m over the lane, jacks / release button / helmets on the refreshed models, no console errors. Perf: player start
  95 batches / 98k tris in the menu (PC VR is the main target now; Quest fallback near its limits, see PERFORMANCE.md).
- Laptop: the Unity-MCP plugin's auto-connect hung a domain reload, so it is switched off locally; the Editor is driven
  with the Unity CLI instead.

After (Edit mode):

| | |
|---|---|
| ![overview](2026-11-26_scenery-art/after_overview.png) overview | ![topdown](2026-11-26_scenery-art/after_topdown.png) topdown |
| ![player_start](2026-11-26_scenery-art/after_player_start.png) player_start | ![car_closeup](2026-11-26_scenery-art/after_car_closeup.png) car_closeup |
| ![garage](2026-11-26_scenery-art/after_garage.png) garage | ![jacks](2026-11-26_scenery-art/after_jacks.png) jacks |
| ![wheel_gun](2026-11-26_scenery-art/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-11-26_scenery-art/after_pit_wall.png) pit_wall |
| ![screens](2026-11-26_scenery-art/after_screens.png) screens | |

Feature shots (Play mode):

| | |
|---|---|
| ![building](2026-11-26_scenery-art/feature_pit_building.png) feature_pit_building | ![bridge](2026-11-26_scenery-art/feature_lane_end_bridge.png) feature_lane_end_bridge |
| ![horizon](2026-11-26_scenery-art/feature_horizon.png) feature_horizon | ![garage](2026-11-26_scenery-art/feature_garage_dressed.png) feature_garage_dressed |
| ![crew](2026-11-26_scenery-art/feature_neighbour_crew.png) feature_neighbour_crew | ![gantry](2026-11-26_scenery-art/feature_start_gantry.png) feature_start_gantry |
| ![podium](2026-11-26_scenery-art/feature_podium.png) feature_podium | |

## 2026-11-26 - PC VR switch + pit lane life (roadmap prompts 3 and 4)

- **PC VR is the main target**: Tools > Pit Stop > Apply PC Settings / Build PC (Windows x64, Mono, D3D11, OpenXR with
  Touch / Touch Plus / Index / Reverb profiles), `URP_PC` (HDR, MSAA 4x, soft shadows, 2 cascades 40 m, SSAO) and a
  post-processing Volume (neutral tonemapping, mild bloom). The scene builder switches per platform (lightmaps 20
  texels/m in 2048 atlases, all-near grandstand, denser rain, no Quest shadow trims); builds rebuild + bake for their
  platform first. Physics follows the headset refresh rate. First PC build: 137 MB, 0 errors (13 min on the laptop).
- **Pit lane life**: other teams' cars come down the fast lane, stop in their boxes (gun brraps, jack clunks, blinking
  box light) and leave; cars pass on the main straight every time they cross the line. Visual only; AI lane cars stay
  out of the way while our cars pit. Neighbour boxes are empty otherwise (parked placeholder cars removed).
- Scripted Normal race at 4x: 100 passes for 100 laps on track, 10 of 16 AI stops shown (6 fell while our cars pitted),
  no overlaps (closest 0.8 m), every lane car drained at the end. PC perf in PERFORMANCE.md "PC VR".

After (Edit mode, PC look):

| | |
|---|---|
| ![overview](2026-11-26_pcvr-traffic/after_overview.png) overview | ![topdown](2026-11-26_pcvr-traffic/after_topdown.png) topdown |
| ![player_start](2026-11-26_pcvr-traffic/after_player_start.png) player_start | ![car_closeup](2026-11-26_pcvr-traffic/after_car_closeup.png) car_closeup |
| ![garage](2026-11-26_pcvr-traffic/after_garage.png) garage | ![jacks](2026-11-26_pcvr-traffic/after_jacks.png) jacks |
| ![wheel_gun](2026-11-26_pcvr-traffic/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-11-26_pcvr-traffic/after_pit_wall.png) pit_wall |
| ![screens](2026-11-26_pcvr-traffic/after_screens.png) screens | |

Feature shots (Play mode, race):

| | |
|---|---|
| ![stop](2026-11-26_pcvr-traffic/feature_neighbour_stop.png) feature_neighbour_stop | ![queue](2026-11-26_pcvr-traffic/feature_lane_queue.png) feature_lane_queue |
| ![straight](2026-11-26_pcvr-traffic/feature_straight_traffic.png) feature_straight_traffic | |

## 2026-11-26 - Effects (roadmap prompt 5)

- Particle effects fed from game events: wheel gun sparks on the nut (burst when it finishes) and an air puff, tyre
  smoke and two rubber marks when a car is released (almost none on rain tyres / a wet lane), brake dust on arrival and
  glowing brake discs for 5 s, rain spray behind every moving car, drips from the garage door, splashes around the
  player, dust when a loose wheel hits the floor hard, carbon shards when a damaged wing is pulled off.
- The race pit board pops when a call arrives, the TV timer when a stop finishes.
- Options > DISPLAY > Effects OFF / LOW / HIGH (Quest defaults to LOW). All amounts in `EffectsSettings.asset`.
- Every effect triggered and counted in Play mode; OFF shows nothing; heavy rain + effects 287 batches at the player start.

After (Edit mode):

| | |
|---|---|
| ![overview](2026-11-26_effects/after_overview.png) overview | ![topdown](2026-11-26_effects/after_topdown.png) topdown |
| ![player_start](2026-11-26_effects/after_player_start.png) player_start | ![car_closeup](2026-11-26_effects/after_car_closeup.png) car_closeup |
| ![garage](2026-11-26_effects/after_garage.png) garage | ![jacks](2026-11-26_effects/after_jacks.png) jacks |
| ![wheel_gun](2026-11-26_effects/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-11-26_effects/after_pit_wall.png) pit_wall |
| ![screens](2026-11-26_effects/after_screens.png) screens | |

Feature shots (Play mode):

| | |
|---|---|
| ![sparks](2026-11-26_effects/feature_gun_sparks.png) feature_gun_sparks | ![smoke](2026-11-26_effects/feature_launch_smoke.png) feature_launch_smoke |
| ![spray](2026-11-26_effects/feature_rain_spray.png) feature_rain_spray | ![glow](2026-11-26_effects/feature_brake_glow.png) feature_brake_glow |

## 2026-11-26 - Difficulty levels (roadmap prompt 6)

- Start panel: `< EASY / NORMAL / HARD >` stepper with a one-line description; the saved best is kept per level and the
  end panel names the level. Normal plays exactly as before.
- Easy: 1.8-lap warning, slower rivals, half penalties, EASY gun assist, the called tyres put on the rack, and the next
  step of the stop on the pit board ("NEXT: LOOSEN FL"). Hard: 0.9-lap warning, quicker and sharper rivals, 1.5x
  penalties, no gun assist, more wing damage, fewer "your call" stops.
- Balance table in `Docs/GameLoopPlan.md` "Difficulty" (9 scripted Short races at 4x). The scripted crew now also
  services a car that pulled in while it was still putting the jacks away (double-stack race condition in the test tool).

After (Edit mode):

| | |
|---|---|
| ![overview](2026-11-26_difficulty/after_overview.png) overview | ![topdown](2026-11-26_difficulty/after_topdown.png) topdown |
| ![player_start](2026-11-26_difficulty/after_player_start.png) player_start | ![car_closeup](2026-11-26_difficulty/after_car_closeup.png) car_closeup |
| ![garage](2026-11-26_difficulty/after_garage.png) garage | ![jacks](2026-11-26_difficulty/after_jacks.png) jacks |
| ![wheel_gun](2026-11-26_difficulty/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-11-26_difficulty/after_pit_wall.png) pit_wall |
| ![screens](2026-11-26_difficulty/after_screens.png) screens | |

Feature shots (Play mode):

| | |
|---|---|
| ![panel](2026-11-26_difficulty/feature_start_panel_difficulty.png) feature_start_panel_difficulty | ![hints](2026-11-26_difficulty/feature_easy_hints.png) feature_easy_hints |

## 2026-11-26 - Per-stop breakdown (roadmap prompt 7)

- The stop timer splits every stop into JACKS UP, FL, FR, RL, RR, WING, JACKS DOWN, REACTION (green light until
  release) and IDLE. Each moment counts once, so the segments always add up to the stop time (0.0000 s error over 7
  scripted stops: clean, wing change, double-stack, unsafe press, wrong tyres, practice).
- Stop card under the TV for 8 s after each release (race and practice): a colour bar per segment, the slowest one
  outlined, penalties in red, and +/- per segment against the best clean stop. That stop is saved in PlayerPrefs.
- End panel: a PIT STOPS button opens a table of every stop with its segments, the averages and one plain tip.

After (Edit mode):

| | |
|---|---|
| ![overview](2026-11-26_stop-breakdown/after_overview.png) overview | ![topdown](2026-11-26_stop-breakdown/after_topdown.png) topdown |
| ![player_start](2026-11-26_stop-breakdown/after_player_start.png) player_start | ![car_closeup](2026-11-26_stop-breakdown/after_car_closeup.png) car_closeup |
| ![garage](2026-11-26_stop-breakdown/after_garage.png) garage | ![jacks](2026-11-26_stop-breakdown/after_jacks.png) jacks |
| ![wheel_gun](2026-11-26_stop-breakdown/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-11-26_stop-breakdown/after_pit_wall.png) pit_wall |
| ![screens](2026-11-26_stop-breakdown/after_screens.png) screens | |

Feature shots (Play mode):

| | |
|---|---|
| ![card](2026-11-26_stop-breakdown/feature_stop_card.png) feature_stop_card | ![page](2026-11-26_stop-breakdown/feature_end_pitstops_page.png) feature_end_pitstops_page |


## 2026-11-26 - Rear wing setup (roadmap prompt 8)

- START RACE now opens a SETUP phase: car 1 waits in the box without a rear wing, the setup stand in the garage holds a
  High and a Low wing (RearWingStand model), and the briefing board shows the forecast and what each wing does. Fitting
  a wing enables GO TO GRID; USE HIGH + GO skips. Both of our cars race with the chosen wing; the engineer copies it
  on the radio (2 new placeholder lines), and the end panel shows the setup.
- Rear wings are grabbable (two hands, RearWing interaction layer) and only come off in the setup phase or in Practice.
- Sim: Low = 1 s a lap faster in the dry, slower as the track gets wet, a little more tyre wear; AI teams pick from the
  forecast. Headless table over 4 weather scenarios x both wings in `Docs/GameLoopPlan.md`: each wing wins somewhere.
- Verified in Play mode with a scripted hand: Low wing carried from the stand onto car 1 (0.0 mm, 0.00 deg), GO TO GRID ->
  both cars and the sim on Low; restart -> setup again, USE HIGH -> High; car 2 shows its wing in the box; the hand is
  refused outside the setup / Practice.

After (Edit mode):

| | |
|---|---|
| ![overview](2026-11-26_rear-wing-setup/after_overview.png) overview | ![topdown](2026-11-26_rear-wing-setup/after_topdown.png) topdown |
| ![player_start](2026-11-26_rear-wing-setup/after_player_start.png) player_start | ![car_closeup](2026-11-26_rear-wing-setup/after_car_closeup.png) car_closeup |
| ![garage](2026-11-26_rear-wing-setup/after_garage.png) garage | ![jacks](2026-11-26_rear-wing-setup/after_jacks.png) jacks |
| ![wheel_gun](2026-11-26_rear-wing-setup/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-11-26_rear-wing-setup/after_pit_wall.png) pit_wall |
| ![screens](2026-11-26_rear-wing-setup/after_screens.png) screens | |

Feature shots (Play mode):

| | |
|---|---|
| ![board](2026-11-26_rear-wing-setup/feature_setup_board.png) feature_setup_board | ![fitting](2026-11-26_rear-wing-setup/feature_fitting_rear_wing.png) feature_fitting_rear_wing |


## 2026-11-26 - Safety car (roadmap prompt 9)

- Race sim: a safety car in 40 % of races (laps 3..laps-2, 2-3 laps): the field slows, bunches to ~1 s, no overtaking,
  tyre wear x0.3, a stop costs about half (~30 race-s); AI cars on used tyres take the cheap stop; "SC in this lap", green.
- Player decision on the new pit console in the garage door (PitConsole model): BOX CAR 1 / BOX CAR 2 blink amber while
  the engineer offers "box this lap? your call" (until the car reaches pit entry), green once boxed; late presses are
  ignored ("too late"). Boxed = a your-call stop (no wrong-tyre penalty), both = double-stack.
- Presentation: TV map yellow frame + SC marker, tower and pit board (offer + countdown bar), beacons on the release
  light and pit wall, waving marshal flags, crowd reaction, the safety car leading the train down the straight, 7 radio
  lines (TTS placeholders). Balance table in `Docs/GameLoopPlan.md` (boxing pays from ~30 % tyre wear in dry Normal races).
- Verified in Play mode with the scripted crew: box both / box one / stay out / late press, rain + damaged wing +
  double-stack, 0.2x pit slow-down during safety car stops, no console errors.

After (Edit mode):

| | |
|---|---|
| ![overview](2026-11-26_safety-car/after_overview.png) overview | ![topdown](2026-11-26_safety-car/after_topdown.png) topdown |
| ![player_start](2026-11-26_safety-car/after_player_start.png) player_start | ![car_closeup](2026-11-26_safety-car/after_car_closeup.png) car_closeup |
| ![garage](2026-11-26_safety-car/after_garage.png) garage | ![jacks](2026-11-26_safety-car/after_jacks.png) jacks |
| ![wheel_gun](2026-11-26_safety-car/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-11-26_safety-car/after_pit_wall.png) pit_wall |
| ![screens](2026-11-26_safety-car/after_screens.png) screens | ![pit_console](2026-11-26_safety-car/after_pit_console.png) pit_console (new view) |

Feature shots (Play mode):

| | |
|---|---|
| ![map](2026-11-26_safety-car/feature_sc_map.png) feature_sc_map | ![board](2026-11-26_safety-car/feature_sc_offer_board.png) feature_sc_offer_board |
| ![buttons](2026-11-26_safety-car/feature_box_buttons.png) feature_box_buttons (both boxed) | ![sc](2026-11-26_safety-car/feature_safety_car_model.png) feature_safety_car_model |


## 2026-11-26 - More crew tasks (roadmap prompt 10)

- Front wing flap adjust: the engineer sometimes adds "front wing, plus two clicks" to a call. A T-handle wrench hangs
  behind the gun hook; each wing endplate has an adjuster knob with a -3..+3 indicator; 45 deg of twist = one click
  (clockwise = plus, haptic tick + click). Done = faster stint, skipped = slower stint (no time penalty).
- Sidepod debris: cars sometimes arrive with 1-3 bits of paper / rubber / tear-off in a radiator inlet ("debris in the left
  sidepod"); pull them out and drop them in the new bin by the rack (or on the floor). Left in = growing pace loss and an
  overheating call.
- Used tyres: the box isn't cleared for you any more (except Easy). Old wheels on the floor when a car parks = TYRE IN BOX
  (+3 s each, max 2). The used-tyre cart is now pushable by its handle to the new USED TYRES return bay on the garage's -X
  wall, which unloads it with thuds (the tyre-blanket cart moved to the back corner).
- Debug panel FLAP CALL / DEBRIS buttons; 8 radio lines (TTS placeholders); balance table in `Docs/GameLoopPlan.md`
  (doing the tasks: +2.5 points short, +6.6 normal). Fixed: two cars entering the pit lane on the same tick both drove
  into the box (and the jacks then stopped working); the second one now waits 10 m behind.

After (Edit mode):

| | |
|---|---|
| ![overview](2026-11-26_crew-tasks/after_overview.png) overview | ![topdown](2026-11-26_crew-tasks/after_topdown.png) topdown |
| ![player_start](2026-11-26_crew-tasks/after_player_start.png) player_start | ![car_closeup](2026-11-26_crew-tasks/after_car_closeup.png) car_closeup |
| ![garage](2026-11-26_crew-tasks/after_garage.png) garage | ![jacks](2026-11-26_crew-tasks/after_jacks.png) jacks |
| ![wheel_gun](2026-11-26_crew-tasks/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-11-26_crew-tasks/after_pit_wall.png) pit_wall |
| ![screens](2026-11-26_crew-tasks/after_screens.png) screens | ![pit_console](2026-11-26_crew-tasks/after_pit_console.png) pit_console |

Feature shots (Play mode):

| | |
|---|---|
| ![wing](2026-11-26_crew-tasks/feature_wing_adjust.png) feature_wing_adjust | ![debris](2026-11-26_crew-tasks/feature_debris.png) feature_debris |
| ![bay](2026-11-26_crew-tasks/feature_tyre_return_bay.png) feature_tyre_return_bay | |


## 2026-11-27 - Limited tyre sets (roadmap prompt 11)

- Each race now has a tyre allocation per team (Short S2 M2 H1 I2 W1 sets, Normal 2 each; Easy unlimited, Hard one fewer
  Soft and Medium). The starting tyres come out of it (picked by the engineer, shown on the setup board), and the tyre
  wall counts down: a big "x2" on each bay's sign, front / rear counts when uneven, a buzz when a stack is empty. An
  unused wheel can be put back on its stack.
- Used wheels keep their wear (a green / amber / red dot on the sidewall) and can be refitted: the sim uses their wear.
  The engineer plans with what's left, warns on the last new set and calls "used set" when that's the best option; the
  tower shows N / U for our cars and the end panel the sets used.
- AI teams get the same allocation (simple fallback). Balance table in `Docs/GameLoopPlan.md`.
- Verified in Play mode with the scripted crew: counts through a race with a double-stack, a stack run dry, put-back,
  a used set refitted from the cart (sim wear 0.25 carried on), no double-booking of the last set or a used set.

After (Edit mode):

| | |
|---|---|
| ![overview](2026-11-27_tyre-allocation/after_overview.png) overview | ![topdown](2026-11-27_tyre-allocation/after_topdown.png) topdown |
| ![player_start](2026-11-27_tyre-allocation/after_player_start.png) player_start | ![car_closeup](2026-11-27_tyre-allocation/after_car_closeup.png) car_closeup |
| ![garage](2026-11-27_tyre-allocation/after_garage.png) garage | ![jacks](2026-11-27_tyre-allocation/after_jacks.png) jacks |
| ![wheel_gun](2026-11-27_tyre-allocation/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-11-27_tyre-allocation/after_pit_wall.png) pit_wall |
| ![screens](2026-11-27_tyre-allocation/after_screens.png) screens | ![pit_console](2026-11-27_tyre-allocation/after_pit_console.png) pit_console |

Feature shots (Play mode):

| | |
|---|---|
| ![counts](2026-11-27_tyre-allocation/feature_bay_counts.png) feature_bay_counts | ![dot](2026-11-27_tyre-allocation/feature_used_wear_dot.png) feature_used_wear_dot |
| ![setup](2026-11-27_tyre-allocation/feature_setup_tyres.png) feature_setup_tyres | |


## 2026-12-02 - Playtest fixes 2 (first headset session)

- Hands in the headset: removed the unused Oculus XR package (it made Unity treat the Quest 3 controllers as a headset device).
- No grabbing from afar (`NearOnlyGrabFilter`: hand within 0.25 m; the ray still presses RELEASE / BOX CAR / debug buttons and the panels); the body ignores props (`PlayerPropCollision`: no stepping up onto a jack, no standing on a held gun).
- Holster 10 cm lower (0.85 m) and follows a crouch (head 1.62 -> 1.02 m: holster 0.85 -> 0.44 m); a wheel taken off can't go back on that car in the same stop (later used-set refits still work).
- Fewer, quieter pass-bys (one at a time, >= 8 s apart, x0.7: 3 of 26 audible in 85 s); PC bake 64/1024/512 samples + OIDN + HQ compression for the blotchy garage walls/floor.

| | |
|---|---|
| ![overview](2026-12-02_playtest-fixes-2/after_overview.png) overview | ![topdown](2026-12-02_playtest-fixes-2/after_topdown.png) topdown |
| ![player_start](2026-12-02_playtest-fixes-2/after_player_start.png) player_start | ![car_closeup](2026-12-02_playtest-fixes-2/after_car_closeup.png) car_closeup |
| ![garage](2026-12-02_playtest-fixes-2/after_garage.png) garage | ![jacks](2026-12-02_playtest-fixes-2/after_jacks.png) jacks |
| ![wheel_gun](2026-12-02_playtest-fixes-2/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-12-02_playtest-fixes-2/after_pit_wall.png) pit_wall |
| ![screens](2026-12-02_playtest-fixes-2/after_screens.png) screens | ![pit_console](2026-12-02_playtest-fixes-2/after_pit_console.png) pit_console |


## 2026-12-04 - Grab anywhere + tyre rule fix

- Wheels and jacks can be grabbed anywhere: the near-grab check measures to the nearest collider surface, not the object's centre (a tyre's tread 5 cm from the hand used to read 0.41 m away). A jack grabbed by its frame, shaft or handle keeps that spot under the hand while it's moved.
- Same-stop rule narrowed: only the set the car came in on can't go back on during that stop; a wheel you fitted and took off by accident goes straight back on.
- Verified in Play mode (scripted hands): tread, jack frame / wheels / shaft (0.15-0.77 m high) / handle all grabbable from 5-8 cm, 40 cm still refused; arrival wheel refused, a fitted-then-removed wheel re-seats by itself, the other arrival wheels stay on. No new console errors.

| | |
|---|---|
| ![overview](2026-12-04_grab-anywhere/after_overview.png) overview | ![topdown](2026-12-04_grab-anywhere/after_topdown.png) topdown |
| ![player_start](2026-12-04_grab-anywhere/after_player_start.png) player_start | ![car_closeup](2026-12-04_grab-anywhere/after_car_closeup.png) car_closeup |
| ![garage](2026-12-04_grab-anywhere/after_garage.png) garage | ![jacks](2026-12-04_grab-anywhere/after_jacks.png) jacks |
| ![wheel_gun](2026-12-04_grab-anywhere/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-12-04_grab-anywhere/after_pit_wall.png) pit_wall |
| ![screens](2026-12-04_grab-anywhere/after_screens.png) screens | ![pit_console](2026-12-04_grab-anywhere/after_pit_console.png) pit_console |

---

## 2026-12-08 – final-deliverables

- **Haptics on every canvas panel** (`UIHaptics` on the XR Origin): a light tick when a ray or poke reaches a button,
  slider or toggle, a firmer pulse on press, also while the game is paused. Closes the "audio + haptic feedback for UI"
  requirement (the panels only clicked before).
- **Frame-rate and resource logging** for the headset: `PerfLogger` (CSV per second + summary with 1% lows) and
  Tools > Pit Stop > Build PC (Development, perf log); PC mirror window now 1920 x 1080 for recording the video.
- **Options menu no longer opens through props**: it comes closer (down to 0.45 m) when something solid is in the way
  (it cut through the wheel gun on its hook at low head heights).
- **Repo and docs**: Git LFS for all binary assets, README, final design document (`Docs/DesignDoc/`, testers in
  Section 10), roadmap ticks.

After (Edit mode):

| | |
|---|---|
| ![overview](2026-12-08_final-deliverables/after_overview.png) overview | ![topdown](2026-12-08_final-deliverables/after_topdown.png) topdown |
| ![player_start](2026-12-08_final-deliverables/after_player_start.png) player_start | ![car_closeup](2026-12-08_final-deliverables/after_car_closeup.png) car_closeup |
| ![garage](2026-12-08_final-deliverables/after_garage.png) garage | ![jacks](2026-12-08_final-deliverables/after_jacks.png) jacks |
| ![wheel_gun](2026-12-08_final-deliverables/after_wheel_gun.png) wheel_gun | ![pit_wall](2026-12-08_final-deliverables/after_pit_wall.png) pit_wall |
| ![screens](2026-12-08_final-deliverables/after_screens.png) screens | ![pit_console](2026-12-08_final-deliverables/after_pit_console.png) pit_console |

Feature shots (Play mode):

| | |
|---|---|
| ![options comfort](2026-12-08_final-deliverables/feature_options_comfort.png) Options menu from the player start, clear of the gun on its hook | ![options gameplay](2026-12-08_final-deliverables/feature_options_gameplay.png) GAMEPLAY tab (haptics, gun assist) |

---

## 2026-12-09 – Headset performance run, no more double-stacks

- **Our two cars never pit together any more**: the engineer keeps their stops apart, a car stays out another lap while the
  box is busy, and under the safety car the second BOX press means the next lap. Queueing behind the other car took too long.
- **Headset performance**: a full Normal race at 90.0 fps (90 Hz), 1.4 ms GPU per frame; see `Docs/PERFORMANCE.md`.
- Unused Unity course assets removed. The scene looks the same as on 12-08, so there are no new viewpoint shots.

![Frame rate and GPU time](../Performance/2026-12-09_headset-race/fps_gpu_chart.png)
