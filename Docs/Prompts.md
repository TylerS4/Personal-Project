# Pit Stop VR – Claude Code prompts (not yet run)

Collected 2026-11-26 from the planning chat. Numbers match the checklist in Docs/Roadmap.md.
Paste each into a fresh Claude Code session (`/clear`) in the Unity project. Sonnet unless noted.
Prompts 8-10 already include the line telling Claude Code to use the existing Blender models.

---

## 1. Gun and wheel refit (Sonnet, small)

```text
New art landed for WheelGun.fbx and the four F1_Wheel_*.fbx (same origins, empties and child names; the gun has a
larger socket, r 0.083 from the tip back 8 cm, and a top carry handle 0.26 m above the grip; Attach_FrontGrip moved
to that handle). Read CLAUDE.md, then: refit the gun's colliders to the new mesh; check the hook socket
pose and the hip holster pose (both sides) so the handle and socket don't clip the rack, hook or the
player's body; use Attach_FrontGrip for a second-hand grab if the gun doesn't have one; check the nut ring
cue and NutPoint still sit on the new nut (tight and loose) on all four wheel models; check wheel convex
colliders still seat in the hub, rack and cart sockets (0 mm). Verify in Play mode via MCP, screenshots per the
CLAUDE.md rule into Docs/Progress/<today>_gun-wheel-art/ (feature_gun_holstered.png, feature_gun_on_nut.png,
feature_wheel_closeup.png), PROGRESS.md entry, update "Current status", git commit. Ask before guessing.
```

---

## 2. Place the scenery and check the refreshed props (Sonnet, large)

Split after step 4 if it runs long, and run steps 5-10 as a second session.

```text
Session goal (one session): import and place all the new scenery art, and check the refreshed props.
No gameplay changes.

New and changed art (docs in the headers of ArtSource/build_props.py and ArtSource/build_f1_car.py):
- Assets/Models/Environment/Props/ (32 FBX). Materials: ENV_Palette, ENV_Team, ENV_Glow, and new ENV_Lamp,
  ENV_HillFar, ENV_HillNear, ENV_Trees.
- Assets/Models/PitProps/: FrontJack, RearJack, TireRack, UsedTireCart, ReleaseLight, TireWall were re-modelled
  with the same origins, empties and outer sizes. New, import only (later sessions place them): PitConsole
  (Button_Car1, Button_Car2, Button_Ask), RearWingStand, FlapWrench, Debris_*, UsedTyreBay, SafetyCar,
  StrategyScreenStand, BriefingBoard, WristDisplay.
- Assets/Models/F1Car/: F1_Chassis and F1_Car_LOD updated; Driver_Helmet_Car1 / _Car2 are new.

Read CLAUDE.md, PitStopGreyboxBuilder.cs and F1CarSetup.cs. Use Unity MCP tools to inspect. Place everything
in the builder, then Rebuild + Bake.

1. Import: extend the import rules and material remap to the Props folder. New materials: ENV_Lamp_Off and
   ENV_Lamp_Red (emissive); ENV_HillFar / ENV_HillNear / ENV_Trees as unlit (or simple lit), no shadow
   casting or receiving, not lightmapped, affected by fog. Camera far clip at least 700 m.
2. Refreshed props check: jack grab volumes, lever, sockets and cradle gap; rack and cart slot sockets (0 mm);
   release light lamp swap and the RELEASE button position; TireWall grab targets and spawn height;
   chassis colliders, car numbers and T-cam on the updated chassis. Fix what drifted.
   Swap each car's Driver_Helmet child for Driver_Helmet_Car1 / _Car2.
3. Pit building: PitBuildingUpper_A/B alternating on every garage module (open and closed), at the same
   position as its Garage, ENV_Team slot = that garage's team colour. Remove anything the old roofs had.
4. Our garage (nothing may block the TireWall, rack, cabinets, screens, start panel, corner panel, teleport
   area or the walk to the box): AirBoom at (0, 0, -4); ToolChest and TyreBlanketCart on the -X side;
   TelemetryDesk with two Engineer_Seated, and HelmetShelf, on the +X wall behind the screens; NoseRack
   inside near the wing stand side. Box colliders where the player can reach.
   Neighbour garages: a ToolChest, a TyreBlanketCart and 2-3 crew figures each (mixed poses, team colour),
   standing back from their box so arriving AI cars can't touch them. Engineer_Seated on the timing stand
   stools (2), Engineer_Stand beside it. No colliders on any of these.
5. Lane and track: StartGantry at about x = +20 from the pit wall across the track; SpeedLimitSign and
   PitEntrySign near pit entry on the pit wall side facing arriving cars; TyreBarrier_4m runs at the pit
   exit end and at both far ends of the track wall; MarshalPost at x ~ -30 and +45 behind the track wall,
   Marshal_Stand at two more spots; CameraTower at x ~ +10 behind the track wall; SponsorBoard_6m along the
   track wall base between fence posts, each with a TMP label on its Label empty using the team names from
   RaceTuning (ENV_Team = that team's colour); FloodlightTower x4 behind the grandstand corners and x2 behind
   the pit building; CrowdFlag_A/B/C scattered in the near grandstand bays (about 12) with a tiny sway script.
6. Ends of the world: Bridge at x = +66 and x = -66 at (x, 0, -4), TMP circuit name on both Label empties.
   Extend CarPath Entry/Exit so cars appear and vanish beyond the bridges (about x = +-76) and check the
   race timing still matches. Backdrop_Hills at the origin. TreeCluster groups beyond each bridge, at the
   grandstand ends and behind the track wall gaps. Skyline about 260 m away behind the grandstand, and a
   second copy turned to sit beyond one lane end. From the player area no edge of the ground should be visible:
   add a large ground plane (grass colour) under everything.
7. Podium and Trophy: place the Podium on the lane side near the garage, out of the car path (for example
   past the neighbour box at x ~ -16, facing our box), with the Trophy on the top step, both hidden during
   the race and shown with the end panel. Label empty = TMP "HARROWGATE RING".
8. Hook-ups: GameFlow's lights-out sequence also lights StartLight_1..5 one by one and clears them at the
   start. Marshal Flag children stay still unless a safety-car system exists.
9. Verify: no console errors; car path in and out and the fast lane clear everything (log the minimum
   clearance to the boom, bridges, signs, barriers and figures); teleport area unchanged; perf numbers at
   player_start, garage and overview against Docs/PERFORMANCE.md.
10. Close-out: screenshots per the CLAUDE.md rule into Docs/Progress/<today>_scenery-art/ (after_<view>.png +
    feature_pit_building.png, feature_lane_end_bridge.png, feature_horizon.png, feature_garage_dressed.png,
    feature_neighbour_crew.png, feature_start_gantry.png, feature_podium.png), PROGRESS.md entry, update
    "Current status" (list the unplaced gameplay props and their empties), git commit.

If anything conflicts with the scene or is unclear, ask me before guessing.
```

---

## 3. PC VR switch (Sonnet)

Run after prompt 2, since it re-bakes the lighting.

```text
Session goal (one session): make PC VR (Windows, OpenXR, Quest 3 over Link, RTX 4070 Ti) the main target,
with a higher-quality graphics profile. Keep the Quest build path working as a fallback. No gameplay changes.

Read CLAUDE.md and Docs/PERFORMANCE.md first. Read QuestSettings.cs, BuildScript.cs, PitStopGreyboxBuilder.cs
(lighting parts), WeatherBuilder.cs and ArtSource/build_environment.py. Use Unity MCP tools to inspect.
Settings must survive a rebuild (editor scripts / builder), and scene changes need Rebuild + Bake.

1. Platform: Assets/Editor/PCSettings.cs (Tools > Pit Stop > Apply PC Settings) switches the active build
   target to Windows Standalone x64 and sets: OpenXR loader on for Standalone, interaction profiles Oculus
   Touch + Meta Quest Touch Plus (+ Valve Index and HP Reverb as spares), Single Pass Instanced, IL2CPP or Mono
   (your call, note why), DX11 or DX12 (pick the stable one for OpenXR), linear colour.
   Tools > Pit Stop > Build PC -> Builds/PC/PitStopVR.exe. Apply Quest Settings + Build Quest APK must still
   work afterwards (each "Apply" fully sets its own platform's values).
2. Graphics: Assets/Settings/URP_PC.asset + renderer on the Standalone quality level: MSAA 4x, HDR on,
   render scale 1.0 (leave supersampling to Link), main light soft shadows, 2 cascades, shadow distance
   ~40 m, 2048 shadow map, SSAO renderer feature (subtle), post-processing via a global Volume: ACES or
   neutral tonemapping, mild bloom (so lamps, screens, ENV_Glow strips and the gun status light glow), slight
   colour adjustments. No motion blur, no depth of field, no vignette, no chromatic aberration, no film grain (VR comfort).
   URP_Quest stays as it is. Things that were turned off only for Quest (shadow trims in TrimShadows,
   per-vertex lights etc.) get a platform switch: full quality on PC, old values on Android.
3. Frame rate / physics: don't force a refresh rate (Link decides, usually 72/80/90); set
   Time.fixedDeltaTime from the headset's refresh rate at start (fallback 1/90). Check nothing in the game
   assumes 72 Hz.
4. Art detail back (env-trim reversed, as a flag): build_environment.py gets QUALITY = "PC" / "QUEST" at the
   top. PC = bevelled wall modules, 9-cable fence, full seated spectators with legs, near-detail grandstand
   bays everywhere (no Far bays). Re-export with Blender the same way the env-trim session did, default
   PC. Update the builder for the bay types. Rain: PC streak count ~600 (Quest value kept for Android).
5. Lighting re-bake for PC: lightmap resolution 20 texels/m, max atlas 2048 (several atlases OK),
   directional lightmaps if the look gains from it, reflection probes 256. Keep the Quest values behind the same platform switch.
6. Input check: left-controller Menu button opens the Options menu over Link (OpenXR). If Link/Oculus
   reserves it, add a fallback (e.g. hold left Y 1 s) and say so in the menu hint.
7. Measure on PC in Play mode (PerfProbe / stats): batches, triangles, frame time at player_start,
   garage, overview, race + heavy rain. Target: 90 fps with big headroom on a 4070 Ti (GPU frame < 6 ms
   at Link default resolution). Update Docs/PERFORMANCE.md with a "PC VR" section (settings, numbers, how to run: Link +
   Play in the editor, or the built exe) and change the target line in CLAUDE.md to PC VR (Quest = fallback).
8. Close-out: build the exe, fix console errors, screenshots per the CLAUDE.md rule into
   Docs/Progress/<today>_pcvr-switch/ (after_<view>.png + feature_bloom_lamps.png, feature_grandstand_pc.png,
   feature_rain_pc.png, a before/after pair from the garage view), PROGRESS.md entry, update "Current status", git commit.

If anything conflicts with the project or is unclear, ask me before guessing.
```

---

## 4. Pit lane life: neighbours pitting and track traffic (Opus)

```text
Session goal (one session): the pit lane and main straight come alive from the race sim. Other teams'
cars pit into the neighbour boxes, and cars pass on the main straight when they cross the line.

Read CLAUDE.md (Game loop section). Read Race/RaceSim.cs, RaceDirector.cs, RaceTuning.cs, PitCarController.cs
(path code), PitBox.cs, PitAudio.cs and PitStopGreyboxBuilder.cs (neighbour boxes, CarPath). Unity MCP to
inspect. Wire into the builder (Rebuild + Bake). Pathway methods only. No new packages.

1. Track traffic: when a sim car crosses the start/finish line, an F1_Car_LOD in its team colour (ours =
   blue with the car number) runs down the main straight (z ~ 14-20, direction that matches the pit lane
   flow) at ~80 m/s real speed, wheels as-is, then is pooled. Cars close together in the sim arrive
   close together (use the sim gaps, clamped so they don't overlap). During the 0.2x pit slow-down the passes
   simply come less often (cars still pass at full speed). Engine pass-by audio per car (reuse the engine loop,
   higher pitch, Doppler, Car mixer group, max ~4 voices). In rain: slower (sim pace) and see prompt "effects" for spray if present.
   Standing start: the grid isn't visible from the box, just the first pass after lights out.
2. Neighbour pit stops: when an AI car pits in the sim, its LOD car comes down the fast lane, turns into
   its own team's box (x = +-12 / +-24, same S-curve shape as ours), stops for the sim's stationary time
   (in real seconds through the current sim speed), then leaves. The parked placeholder LOD cars in those boxes are
   removed (boxes are empty unless a car is stopping). No crew, but: that garage's ENV_Glow strips or
   a small box light bar flashes while the car is stopped, plus a short gun "brrap" x4 and jack clunks
   (3D, quiet) so it reads as a stop.
3. Pit lane rules (simple and safe): one lane line for everyone. A car entering the lane keeps >= 12 m
   behind the car ahead (slows, never stops in our box area unless queued). Cars leaving a box wait for a
   gap in the fast lane. Our real cars always have priority over AI cars; an AI car must never clip our car,
   the Queue point, the jacks parked on the lane or the release gantry. Log the minimum gap in tests.
4. Budget: pooled, max ~6 LOD cars alive, no realtime shadows for straight traffic on Android, shared
   materials (F1_Team_*), no per-frame allocations.
5. Verify via MCP with the scripted crew at 4x sim speed: a full Normal race; counts of passes and AI stops
   match the sim log; min gaps; no clipping through our box during a double-stack; perf probe numbers.
6. Close-out: fix console errors, screenshots per the CLAUDE.md rule into Docs/Progress/<today>_pit-lane-life/
   (after_<view>.png + feature_neighbour_stop.png, feature_straight_traffic.png, feature_lane_queue.png),
   PROGRESS.md entry, update "Current status" (+ tuning knobs in RaceTuning), git commit.

If anything conflicts with the project or is unclear, ask me before guessing.
```

Note: if the scenery prompt (2) placed crew figures in the neighbour garages, keep them clear of the arriving AI cars.

---

## 5. Effects (Sonnet)

```text
Session goal (one session): particle and small visual effects that make each action feel physical.
No gameplay changes.

Read CLAUDE.md. Read WheelGun.cs, WheelCorner.cs, PitCarController.cs, JackLever.cs, Race/WeatherVisuals.cs,
PitAudio.cs. Unity MCP to inspect. Wire into the builder. No new packages. Particle textures: generate
them in an editor script (soft dot, streak, smoke puff) or use CC0 ones logged in ASSETS.md.

1. Wheel gun: sparks from the nut while the gun runs (short streaks, additive, 10-20 alive), a small
   burst when the nut finishes; faint air puff at the gun exhaust.
2. Launch: tyre smoke from the rear wheels for ~1 s when a car leaves the box (thicker on slicks, almost none
   on a wet lane), plus two short dark rubber marks on the box floor that fade over ~30 s (decal quads, pooled).
3. Arrival: light brake smoke / dust puff at the front wheels as the car stops; hot-brake glow on the discs
   (emissive pulse on the brake drum material for ~5 s, per-car material instance or property block on a
   non-batched renderer).
4. Rain: spray plume behind any car moving on a damp/wet lane or track (scales with speed and wetness;
   includes straight traffic / AI lane cars if those exist), drips from the garage door edge when wet,
   small splashes on the lane near the player (few).
5. Wheels/wing: small dust puff + scuff when a wheel is dropped hard on the floor; a few carbon shards pop off
   when the damaged wing is pulled.
6. Feedback polish: screen-space-free "pop" (scale punch 1.0 -> 1.1 -> 1.0) on the pit board when a new call
   arrives and on the timer when a stop finishes.
7. Each effect has an intensity scale in one EffectsSettings asset, and Options > DISPLAY gets "Effects"
   Off / Low / High (GameSettings). Android uses Low counts by default.
8. Verify via MCP: trigger each effect, log particle counts, PerfProbe at a mid-stop moment in heavy rain
   (compare with Docs/PERFORMANCE.md). No effect leaves emitters running after a car is pooled/away.
9. Close-out: fix console errors, screenshots per the CLAUDE.md rule into Docs/Progress/<today>_effects/
   (after_<view>.png + feature_gun_sparks.png, feature_launch_smoke.png, feature_rain_spray.png,
   feature_brake_glow.png), PROGRESS.md entry, ASSETS.md, update "Current status", git commit.

If anything conflicts with the project or is unclear, ask me before guessing.
```

Note: the car now has real brake discs and red calipers (new chassis), so the brake glow can go on the disc.

---

## 6. Difficulty levels (Sonnet)

```text
Session goal (one session): Easy / Normal / Hard difficulty, chosen on the start panel.

Read CLAUDE.md (Game loop + Options menu). Read Race/RaceTuning.cs, Engineer.cs, RaceDirector.cs, GameFlow.cs,
Assets/Editor/FlowBuilder.cs, GameSettings.cs, PitStopTimer.cs, WheelGun.cs. Unity MCP to inspect. Wire into
the builder. uGUI/TMP like the existing panels.

1. Start panel: a difficulty stepper (EASY / NORMAL / HARD, saved in GameSettings) above START RACE, with a
   one-line description of the selected level. Normal = exactly today's behaviour.
2. A DifficultyProfile (3 entries in RaceTuning.asset) scales:
   - prep time: boxWarningLaps (Easy longer, Hard shorter);
   - AI stop speed: aiStationary (Easy slow AI, Hard quick AI) and AI strategy mistakes (Hard: fewer);
   - penalties: wrong/mixed compound, unsafe release, damaged wing (Easy halved, Hard x1.5);
   - gun assist default (Easy = Easy assist, Hard = Off) - applied only if the player hasn't changed the
     Options setting themselves;
   - Easy only: the pit board also shows the next step hint during a stop ("FRONT JACK", "LOOSEN FL"...),
     and the rack is pre-filled with the called compound;
   - Hard only: wing damage a bit more likely, fewer "your call" freebies, pit slow-down 0.3 instead of 0.2.
   Put the actual numbers in the asset and list them in Docs/GameLoopPlan.md.
3. Saved best result and best stop are kept per difficulty; the start panel shows the selected level's best.
   The end panel shows the difficulty played.
4. Verify via MCP with the scripted crews (Fast / Typical / Sloppy), a few seeds each per difficulty at 4x:
   add a balance table to Docs/GameLoopPlan.md. Typical crew should land about P3-P5 on Easy,
   mid-pack on Normal, lower on Hard; Fast crew can still win on Hard.
5. Close-out: fix console errors, screenshots per the CLAUDE.md rule into Docs/Progress/<today>_difficulty/
   (after_<view>.png + feature_start_panel_difficulty.png, feature_easy_hints.png), PROGRESS.md entry,
   update "Current status", git commit.

If anything conflicts with the project or is unclear, ask me before guessing.
```

---

## 7. Per-stop breakdown (Sonnet)

```text
Session goal (one session): show where the time went in each pit stop.

Read CLAUDE.md. Read PitStopTimer.cs, WheelCorner.cs, JackLever.cs, FrontWingMount.cs, ReleaseLight.cs,
PitBox.cs, Race/StandingsTower.cs (results line), GameFlow.cs + FlowBuilder.cs (end panel). Unity MCP to
inspect. Wire into the builder.

1. PitStopTimer records a timeline per stop from existing events (no gameplay change): car stopped;
   front jack lifted; rear jack lifted; per corner: nut loosened, old wheel off, new wheel on, nut tight;
   wing off / on (if changed); jacks lowered + removed; light green; release pressed.
   From it: segments "Jacks up", "FL", "FR", "RL", "RR" (first touch to tight), "Wing", "Jacks down",
   "Reaction" (green -> release press), and "Idle" (time when nothing was in progress).
2. Stop card: after each release, a card next to the standings (or on the TV for ~8 s, whichever reads
   better at 4 m): a horizontal bar split into the segments in order with seconds on each, slowest segment
   highlighted, penalties in red, total. Compare with your best clean stop: small +/- per segment.
3. End panel: a "Pit stops" page (button on the end panel) listing every stop of the race with its bar,
   plus averages per segment and one plain-language tip from the data ("Most time lost: rear-left wheel",
   "Reaction after green: 2.4 s average").
4. Practice mode shows the card too. Best clean stop + its segments saved (PlayerPrefs).
5. Verify via MCP with the scripted crew: segment sums equal the stop time (within 0.05 s) for a clean
   stop, a wing stop, a double-stack and a stop with an unsafe press. No allocations per frame.
6. Close-out: fix console errors, screenshots per the CLAUDE.md rule into Docs/Progress/<today>_stop-breakdown/
   (after_<view>.png + feature_stop_card.png, feature_end_pitstops_page.png), PROGRESS.md entry, update
   "Current status", git commit.

If anything conflicts with the project or is unclear, ask me before guessing.
```

---

## 8. Rear wing setup before the race (Sonnet)

```text
Use the existing models in Assets/Models/PitProps/ (RearWingStand with its Slot_High / Slot_Low / Label
empties) and Assets/Models/PitProps/BriefingBoard for the setup board, instead of building new ones.

Session goal (one session): a pre-race setup choice. Before the start, the player fits a high- or
low-downforce rear wing, and it changes how the race plays.

Read CLAUDE.md (front wing + Game loop). Read FrontWingMount.cs, WingStand.cs, WingInfo.cs, PitCarController.cs,
Race/RaceSim.cs, RaceTuning.cs, Weather.cs, Engineer.cs, GameFlow.cs + FlowBuilder.cs. Unity MCP to inspect.
Wire into the builder (Rebuild + Bake). Pathway methods only.

1. Prefabs RearWing_High / RearWing_Low from the FBX (same pattern as the front wings: grab, two-hand carry,
   WingInfo), socket + RearWingMount on Mount_RearWing (replaces the static rear wing on both cars).
   Rear wings are only changeable in the setup phase, never during a stop.
2. Setup phase: START RACE now goes to "SETUP": car 1 is parked in the box (ParkInBox) with no rear wing,
   a setup stand in the garage holds one High and one Low wing, and a setup board (world-space panel, garage)
   shows the weather forecast in plain words + what each wing does. Fitting a wing enables "GO TO GRID";
   the choice applies to both of our cars (team setup) and both show that wing all race. Skippable default =
   High. Practice mode: stand available, no effect.
3. Sim effect (numbers in RaceTuning): Low = faster lap in the dry, more tyre wear, clearly worse in
   damp/wet; High = slower in the dry, kinder on tyres, better in the wet. AI teams pick with a bias from
   the forecast. Tune so neither is always right: the forecast should make it a real guess.
4. Engineer: one radio line after the choice ("Low downforce, copy. Watch the rears.") and tyre-life
   expectations adjusted. Add lines to Docs/VoiceLines.md with TTS placeholders the same way as the others.
5. End panel shows the setup chosen.
6. Verify via MCP: headless Race Sim Report over the 4 weather scenarios x both wings (table in
   Docs/GameLoopPlan.md: each wing should win in some scenarios); setup flow start to grid; both cars show
   the wing; a race restart resets it.
7. Close-out: fix console errors, screenshots per the CLAUDE.md rule into Docs/Progress/<today>_rear-wing-setup/
   (after_<view>.png + feature_setup_board.png, feature_fitting_rear_wing.png), PROGRESS.md entry, ASSETS.md
   if anything new, update "Current status", git commit.

If anything conflicts with the project or is unclear, ask me before guessing.
```

---

## 9. Safety car (Opus)

If you build Pit Wall mode, run its stage 2 first: it wires the same pit console, and this session should
reuse it instead of building its own buttons.

```text
Use the existing models in Assets/Models/PitProps/ (PitConsole with Button_Car1 / Button_Car2 / Button_Ask and
its Label empties, SafetyCar with its LightBar child) instead of building new ones. If the pit console is
already wired by an earlier session, reuse it and only add the safety-car behaviour.

Session goal (one session): safety car periods in the race, with a player decision: box now for a cheap
stop, or stay out.

Read CLAUDE.md (Game loop). Read Race/RaceSim.cs, RaceTuning.cs, Engineer.cs, RaceDirector.cs, PitBoardCalls.cs,
RaceMapScreen / StandingsTower, RaceRadio.cs, ReleaseLight.cs, PitStrategy.cs. Unity MCP to inspect. Wire into
the builder. Pathway methods only.

1. Sim: a safety car can come out once per race (chance per race and lap window in RaceTuning, e.g. 40%,
   not in the first or last 2 laps), lasting 2-3 laps. Under it: everyone laps slowly at one pace, gaps
   shrink toward ~1 s (bunching), no overtakes, tyre wear very low, and a pit stop costs about half the
   usual race time (pit lane loss reduced). AI teams react: some pit (those with worn tyres), with a little
   randomness. Restart: one lap after "safety car in this lap".
2. Player decision: a small "pit wall console" by the rack/garage opening with two big buttons, BOX CAR 1 and
   BOX CAR 2 (XRSimpleInteractable, lit when available). When the safety car comes out the engineer
   offers: "Safety car. Box this lap? Your call." The buttons light for a limited window (until the cars
   reach pit entry); pressing one boxes that car this lap (both = double-stack). Compound is the player's
   choice (FreeChoice rules, no wrong-call penalty). If not pressed, the cars stay out. Outside safety-car
   offers the buttons are dark (the engineer still makes the normal calls).
3. Presentation: TV map gets a yellow border + "SAFETY CAR" + an SC marker leading the train; standings
   show SC; pit board shows the offer with a countdown bar; yellow flashing light on the release gantry
   housing or pit wall while it's out; radio lines for out / offer / "staying out" / "in this lap" / green.
   Add the lines to Docs/VoiceLines.md with TTS placeholders like the others. Crowd audio reacts a little.
   If the track traffic from "pit lane life" exists, the SafetyCar model leads the train down the straight.
   Marshal Flag children wave while it's out.
4. Balance: taking the cheap stop should usually pay off when tyres are past ~40% of their life and
   hurt when they're fresh. Headless report over many seeds: table in Docs/GameLoopPlan.md
   (stay out vs box, by tyre age).
5. Verify via MCP with the scripted crew (which presses the buttons by policy): SC race with box-both,
   box-one, stay-out; timing window edge cases (press too late = ignored with a radio line); interaction
   with rain "your call" stops and with wing damage; 0.2x pit slow-down still applies.
6. Close-out: fix console errors, screenshots per the CLAUDE.md rule into Docs/Progress/<today>_safety-car/
   (after_<view>.png + feature_sc_map.png, feature_box_buttons.png, feature_sc_offer_board.png),
   PROGRESS.md entry, update "Current status" (+ knobs), git commit.

If anything conflicts with the project or is unclear, ask me before guessing.
```

---

## 10. More crew tasks (Opus)

```text
Use the existing models in Assets/Models/PitProps/ (FlapWrench with its Tip empty, Debris_Paper / Debris_Rubber /
Debris_TearOff, UsedTyreBay with its ReturnZone and Label empties) instead of building new ones.

Session goal (one session): three new crew tasks so there's more to juggle during and between stops.

Read CLAUDE.md. Read PitCarController.cs (release rule, mistakes), PitStopTimer.cs, FrontWingMount.cs,
RaceDirector.cs (housekeeping after a stop), Race/Engineer.cs, RaceSim.cs, RaceTuning.cs, UsedTireCart setup,
PitBoardCalls.cs. Unity MCP to inspect. Wire into the builder (Rebuild + Bake). Pathway methods only.

1. Front wing flap adjust (during a stop, called): the engineer sometimes calls "plus two clicks front
   wing" / "minus one" (handling balance as tyres wear or weather changes). On each front wing endplate there's
   an adjuster; a small hand tool (T-handle wrench, holstered on the rack next to the gun hook) is put on
   the adjuster and twisted: each ~45 deg of wrist turn = one click (haptic tick + click sound), direction
   matters. A small indicator on the endplate shows the current setting (-3..+3). Either side adjusts the
   wing. Done right = pace bonus for that stint; skipped or wrong = small pace penalty (not a time
   penalty). Doesn't block the release. Shown on the pit board; new radio lines + TTS placeholders in
   Docs/VoiceLines.md.
2. Radiator debris (during a stop, random): cars sometimes arrive with debris in a sidepod inlet (paper /
   rubber chunks, 1-3 pieces, visible, announced: "Check the left sidepod"). Pull each piece out by hand and
   drop it (it despawns after a few seconds on the floor or in a small bin by the rack). Left in =
   overheating: growing pace loss that stint, and the engineer complains. Doesn't block the release.
   The chassis now has real recessed sidepod inlets at the front of each sidepod: place the debris in them.
3. Used-tyre clearing (between stops): remove the automatic clearing of the UsedTireCart. Old wheels left
   on the floor in the box area when the next car arrives = mistake "TYRE IN BOX" (+3 s each, max 2) and the
   cart only holds 4, so the player must clear it between stops: carry or roll used wheels to a
   "used tyres" return bay (the UsedTyreBay model at the back of the garage, -X side, away from
   the TireWall) where they despawn with a thud. The cart becomes pushable by its handle (same floor
   constraint as the jacks) so it can be wheeled to the bay with 4 wheels on board. Easy difficulty (if it
   exists) keeps auto-clearing.
4. Frequency knobs in RaceTuning (flap calls per race, debris chance, penalties, bonus). The Engineer's
   warning time (boxWarningLaps) may need a little more room: re-tune so a Typical crew can still prep.
5. Verify via MCP: scripted crew does/ignores each task; sim effects show in the Race Sim Report; balance
   table (Typical crew with vs without doing the tasks); double-stack with a full cart; practice mode
   buttons on the debug panel to trigger each task.
6. Close-out: fix console errors, screenshots per the CLAUDE.md rule into Docs/Progress/<today>_crew-tasks/
   (after_<view>.png + feature_wing_adjust.png, feature_debris.png, feature_tyre_return_bay.png),
   PROGRESS.md entry, ASSETS.md, update "Current status", git commit.

If anything conflicts with the project or is unclear, ask me before guessing.
```

---

## 11. Limited tyre sets (Sonnet)

Run after difficulty (6) and before Pit Wall stage 1.

```text
Session goal (one session): a limited tyre allocation per race, so compound choice is a real strategy.

Read CLAUDE.md. Read TyreStackSpawner.cs, WheelInfo.cs, TyreCompound.cs, PitStrategy.cs, Race/Engineer.cs,
RaceSim.cs, RaceTuning.cs, RaceDirector.cs (housekeeping), GameFlow.cs + FlowBuilder.cs. Unity MCP to inspect.
Wire into the builder. Pathway methods only.

1. Allocation for the team per race (RaceTuning, by race length; e.g. Normal: Soft 2 sets, Medium 2,
   Hard 2, Inter 2, Wet 2; a set = 2 front + 2 rear). The cars' starting tyres come out of it (start
   compound picked by the engineer, shown on the setup/start panel).
2. TireWall: each bay shows what's left as a big number on its sign ("x2" sets, counts fronts and rears
   separately underneath if uneven), sign dims and the grab targets stop spawning when a size is out
   (short "empty" buzz + haptic). A wheel taken and never fitted can be put back: dropping a NEW wheel on
   its own bay's stack returns it to the count. Practice mode = unlimited.
3. Used sets: wheels taken off the car keep their wear (WheelInfo.used + wear from the sim). They can be
   re-fitted later (from the cart / return area) and the sim uses their remaining life: a lightly used set
   is a real option when the fresh ones are gone. Show wear on a used wheel as a small coloured dot or
   bar on the sidewall (green/yellow/red).
4. Engineer: knows the remaining allocation; calls only compounds that are available, warns when a
   compound is on its last set, and may call "used softs" late in the race. If the player burns a set
   by fitting the wrong one, the plan adapts. New radio lines + TTS placeholders in Docs/VoiceLines.md.
   AI teams get the same allocation rule in the sim (simple).
5. Standings tower: our cars' tyre dot shows N (new) / U (used). End panel: sets used.
6. If difficulty levels exist: Easy = unlimited, Normal = as above, Hard = one set fewer of Soft and Medium.
7. Verify via MCP: counts through a full race incl. double-stack; run a compound dry on purpose; put-back;
   re-fit a used set and check the sim's wear; headless balance check that races still finish sensibly.
8. Close-out: fix console errors, screenshots per the CLAUDE.md rule into Docs/Progress/<today>_tyre-allocation/
   (after_<view>.png + feature_bay_counts.png, feature_used_wear_dot.png), PROGRESS.md entry, update
   "Current status", git commit.

If anything conflicts with the project or is unclear, ask me before guessing.
```

---

## Not written yet (ask in a planning chat)
- Playtest fix-and-tune prompt (needs your headset notes).
- Tutorial / first-stop guidance.
- Pit Wall mode stage prompts 1-6 (design in PitStopVR_PitWallPlan.md).
- Release cleanup (credits panel from ASSETS.md, hide dev tools, final build).
