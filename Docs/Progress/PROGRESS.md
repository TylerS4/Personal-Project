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
