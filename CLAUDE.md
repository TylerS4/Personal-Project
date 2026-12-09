# Pit Stop VR – CSCI 379 Final Project

## Concept
You're on a race team's pit crew. A car pulls into the pit box, you grab a new wheel from the tire rack, put it on the car's empty hub, and the car drives away.

## Current scope
A complete 5-8 minute race around the pit-stop mechanics (see Current status, "Game loop"). Lab 1 was the greybox
pit lane with one grabbable wheel and one hub socket.

## Planned later (roadmap)
- **`Docs/Roadmap.md`** = the ordered to-do checklist (art hookup, PC VR switch, playtest, additions, Pit Wall
  mode, tutorial, voice recordings, release cleanup). **`Docs/Prompts.md`** = the full session prompt for each
  numbered item. **`Docs/PitWallPlan.md`** = Pit Wall mode design.
- When a session finishes a roadmap item, tick its box in `Docs/Roadmap.md` (same commit).

## Outside assets (IMPORTANT)
- Online assets (models, textures, HDRIs, sounds, fonts) are allowed **only if the license is CC0**
  (public domain). Good sources: Poly Haven, ambientCG, Kenney, Quaternius, Freesound (CC0 filter).
- If the license is anything else (CC-BY, "free for personal use", unclear, no license shown), do NOT use it.
  Tell me instead and suggest a CC0 alternative or a Blender-script model.
- Every asset that comes from the web gets a row in `ASSETS.md` **in the same step it is added**:
  file path in the project, asset name, author, source page URL, license, date added.
- Never buy anything or add paid/Asset Store items. Unity packages still need my OK first (see Rules).
- Before ending a session, check that every new file under `Assets/` that came from the web is logged.

## Progress screenshots (every session)
- Every session documents its progress with screenshots in `Docs/Progress/` (project root, NOT under Assets).
- Use `Assets/Editor/ProgressCapture.cs` (menu **Tools > Pit Stop > Capture Progress Shots**): it renders the
  fixed, named viewpoints in `ProgressCapture.Views` to PNG at 1920x1080 so before/after shots line up.
  Add a new named view when a session adds something that isn't visible in the existing ones (keep old views unchanged).
- Each session: one folder `Docs/Progress/YYYY-MM-DD_<short-session-name>/` with
  - `after_<view>.png` for every view at the end of the session (after verification passes);
  - extra close-ups of the new feature in action, captured in Play mode (e.g. `feature_jack_lifted.png`), named for what they show.
- Append an entry to `Docs/Progress/PROGRESS.md`: date, session name, 2-4 bullets of what changed, and links to the images.
- Commit the screenshots with the session's git commit. Keep PNGs under ~1 MB each.

## Rules
- Unity + XR Interaction Toolkit. Main target: PC VR (Windows, OpenXR, Quest 3 over Link, RTX 4070 Ti); fallback:
  Quest 3 standalone (Android/OpenXR). See "PC VR" under Current status.
- Follow Unity Learn VR Development pathway methods: XR Origin, XRGrabInteractable, XRSocketInteractor, teleport + continuous move. No other frameworks or packages without asking.
- Real-world scale (1 unit = 1 m). Primitives are fine for blockouts; final art comes from the
  Blender-script models in `Assets/Models/` (source in `ArtSource/`) or CC0 online assets (below).
- Scripts in `Assets/Scripts/`, editor scripts in `Assets/Editor/`. Small, commented scripts.
- Check the Unity console after every change and fix errors.
- Commit to git after each working step.

## Current status
_Last updated 2026-12-08 (final deliverables; playtest fixes 2 2026-12-02; game loop 2026-11-15)_
- **Final deliverables (2026-12-08)**: `README.md` (rubric items, screenshots, credits, AI usage); final design doc
  `Docs/DesignDoc/PitStopVR_DesignDoc.docx` (+ PDF for Moodle; testers in Section 10); **Git LFS** via
  `.gitattributes` (textures, models, audio, video, .blend, fonts, DLLs, docx/pdf, LightingData.asset; converted in
  one commit, older commits keep plain blobs). `Assets/Scripts/UIHaptics.cs` on the XR Origin (builder): tick on
  hovering a uGUI Selectable with a ray or poke, pulse on press (via each controller's HapticImpulsePlayer, so the
  Haptics setting applies; works paused). `Assets/Scripts/Dev/PerfLogger.cs` (self-installing; auto in development
  builds, F9 elsewhere, F10 mirror readout) -> `PerfLogs/` CSV + summary; **Tools > Pit Stop > Build PC (Development,
  perf log)** -> `Builds/PC_Dev/`; `enableFrameTimingStats` on. `MirrorWindow.cs`: PC mirror 1920x1080 windowed.
  `OptionsMenu.ClearDistance`: the panel comes closer (0.8 -> min 0.45 m) if a non-rig collider overlaps it.
  This desktop (RTX 4070 Ti) drives the Editor with the Unity CLI (`unity command ...`, `script eval_file`).
  Headset numbers (2026-12-09, full Normal race at 90 Hz): 90.0 fps, GPU 1.4 ms (Docs/PERFORMANCE.md "Headset numbers").
- **No double-stacks (2026-12-09, Tyler: they took too long)**: our two cars never stop together.
  `EngineerBrain.Clashes(i, entry)`: a stop within `stackWindow` (55 race-s) of the other car's called stop waits a lap, whatever the
  reason. `RaceSim.BoxBusy` / `PostponePit` (event `PitPostponed`): a car reaching pit entry while the other is still in the
  box stays out another lap (radio "Stay out", call moved; dropped with no laps left). Safety car: after one BOX press the
  other car's offer moves to the next lap (`SafetyCarOffer.nextLap`, board "BOX NEXT LAP?") or closes if the SC will be gone
  (`SafetyCarOutAt`). `EngineerCall.doubleStack`, the STACK tag and the `double_stack` voice line are gone (60 lines). The
  `PitBox` queue stays as a safety net only. Notes below about double-stacks are history. Verified: 1,200 headless races
  0 overlaps, points about as before; 6 scripted Play-mode races (rain, dry, safety car, 160 s stops), no queueing,
  14-27 s between one car's release and the next one turning in. Not tried in a headset.
- **Laptop setup (2026-11-26)**: Unity 6000.3.23f1 + Android modules. The Unity-MCP plugin can't reach its server here, so
  sessions drive the open Editor with the Unity CLI (`unity command ...`, `script eval_file`, `editor invoke_menu`);
  the plugin's auto-connect is switched off in this machine's `UserSettings/AI-Game-Developer-Config.json` (it hung
  domain reloads). No headset on the laptop: verification is scripted Play-mode tests only.
- **Game loop (2026-11-14/15, plan + decisions + balance table in `Docs/GameLoopPlan.md`)**: the game is now a 5-8 min race.
  - Flow (`Assets/Scripts/Race/GameFlow.cs`, panels built by `Assets/Editor/FlowBuilder.cs`): the game starts at the
    **start panel** (2.2, 1.5, -2.5) with both cars away: START RACE Short (8 laps) / Normal (12 laps), PRACTICE (the old
    sandbox: car 1 parked via `ParkInBox()`, rack filled, debug panel), OPTIONS, saved best (PlayerPrefs
    "PitStop.Best.*"). Lights on the TV -> race -> **end panel** (classification, points 25..1, pit time, best stop,
    mistakes, NEW BEST). Corner panel above the cabinets (-5.2, 1.55, -6.1): BACK TO MENU / ABANDON RACE (two presses).
    In a race the rack starts empty and the debug panel is hidden (`WorldSettings.DebugPanelAllowed`).
  - Race sim (`Race/RaceSim.cs`, `Circuit.cs`, `Weather.cs`, plain C#): 10 cars (ours = entries 0 and 1), fictional
    Harrowgate Ring, tyres per corner with wear, 4 weather scenarios, AI strategy. `Race/RaceDirector.cs` ticks it:
    3.6 / 4.1 race-s per second, **x0.2 while one of our cars is stopped or queued**. Editor key T = sim speed 4x.
    Headless runs: Tools > Pit Stop > Race Sim Report (`Assets/Editor/RaceSimReport.cs`).
  - **Tuning knobs: all in `Race/RaceTuning.cs` (code defaults) + `Assets/Settings/RaceTuning.asset`** (the builder
    keeps the asset; Tools > Pit Stop > Reset Race Tuning copies the code defaults in). Main ones: `lapsShort/Normal`,
    `compressionShort/Normal`, `pitSlowFactor`, `compoundPace/Life`, `wearPenalty/Cliff`, wet-track tables,
    `aiPitLane`, `aiStationary` (how long the AI stands still = what a typical player stop should be),
    `pitCostEstimate`, `boxWarningLaps` (1.5 since the crew tasks), `wingDamageChance`, `yourCallChance`, `stackWindow`,
    crew tasks (`flapCallChance`, `flapBonus/Penalty`, `debrisChance`, `debrisLossPerLap`, `autoCrewTasks`), scenario weights,
    teams/drivers/names, safety car `sc*` (`scChance`, `forceSafetyCar`, `scLaps`, `scLapFactor`, `scPitCost`,
    `scAiPitWear`, `scTimeBoost`, `scOfferMinLaps`, ...), tyre allocation (`allocationShort/Normal`, `aiUsedSetWear`). Others: `RaceRadio` (good/slow stop seconds), `WeatherVisuals` (rain, fog, sheen, audio),
    `GameFlow` (light timing, crowd swell), `PitBox.clearDistance`.
  - Two cars: `--- CARS ---/F1Car` (1, black T-cam) and `F1Car_2` (yellow T-cam; numbers on nose + fin), both start
    Away. `Assets/Scripts/PitBox.cs` (`--- SYSTEMS ---/PitBox`): `Active` car; release light, button, gun, timer,
    PitAudio (an engine source per car), PitStrategy and the debug panel follow it. Double-stack: an arriving car
    holds at `CarPath/Queue` (-22, 0, 6) until the other is 9 m past Stop. `PitCarController`: `SendCarIn(tyres, wing)`,
    `ParkInBox()`, `SendAway()`, `GetFitted()`, `PathU`, `IsQueued`; car 1 owns the jack sockets' start state.
  - Engineer (`Race/Engineer.cs`): calls about 1.3 laps before pit entry from wear / forecast / wing damage, only when
    the stop pays; rain stops can be YOUR CALL (`PitStrategy.FreeChoice`: no wrong-compound mistakes). Race pit board
    = `PitBoardRace` TMP (`Race/PitBoardCalls.cs`); the practice "BOX: ..." board is hidden during a race.
  - Pit link (`RaceDirector`): sim pit entry -> real car in on the sim tyres/wing; at release fitted compounds +
    changed-or-not per corner + wing + `PitStopTimer` penalty go back; then housekeeping (cart, used loose wheels
    (`WheelInfo.used`), damaged wing, spare wing).
  - Screens (`--- SYSTEMS ---/RaceScreens`): `RaceMapScreen` on the TV, `StandingsTower` on the results panel
    (vertex-colour `ScreenMesh` + TMP, material `M_ScreenVertexColour`); with no race the old practice texts show.
  - Weather visuals (`Race/WeatherVisuals.cs`, `Assets/Editor/WeatherBuilder.cs`): <= 195 rain streaks around the
    player (none at z < -3.8), fog (always on, Linear, far away when dry), runtime skybox copy, sun + outdoor probes
    dimmed through `WorldSettings.SetWeatherLight`, runtime copies of M_Asphalt / M_TrackAsphalt, `rain_loop.wav`.
  - Voice (`Race/RadioVoice.cs`, `VoiceBank.cs`, `RaceRadio.cs`, `Assets/Editor/VoiceLineTools.cs`): 61 lines in
    `Docs/VoiceLines.md`, clips `Assets/Audio/Voice/vo_<id>.wav` = **placeholders (Windows TTS), to be re-recorded**:
    put recordings in `ArtSource/Voice/` and run Tools > Pit Stop > Voice > Import Recordings. Mixer group Voice
    (high-pass 500 Hz, low-pass 3 kHz, distortion) + Options > AUDIO "Radio voice" (`GameSettings.VoiceVolume`).
  - Dev tools (Editor only, `Assets/Scripts/Dev/`): `ScriptedPitCrew` (`Run`, `RunBatch`, `Attach`: whole stops through
    the real sockets / levers / corners / button) and `PerfProbe` (one-eye measuring camera).
  - Verified in Play mode via MCP (details per stage in `Docs/Progress/PROGRESS.md`): 13 scripted-crew races (table in
    the plan): Fast 29-43 points, Typical 11-35, Sloppy 3; wrong tyres in rain 3-13 vs 28-31; Short 4-5 min, Normal
    7-8 min; double-stack min gap 9.3 m; menu/practice/race/end/abandon flow; saved best after a restart; radio lines
    in order; recording import. Perf (one eye, PerfProbe): menu player_start 46 batches / 49k tris; race + heavy rain
    + both cars on the lane: player_start 87 / 72k, screens view 58, overview 166 (high camera only). APK 77.8 MB.
  - **Untested by hand**: everything in the headset: start/end/corner panels (distance, ray + poke), reading the map /
    tower / pit board at 4 m, whether 1.3 laps is enough time to carry four tyres, real stop times vs the AI's
    27-37 race-s (`aiStationary`), the double-stack with real hands, rain look + fog + wet sheen + FPS in the rain,
    all audio by ear (TTS lines, radio filter, rain loop, crowd swell), abandon button, GC allocations on device.
- **Scenery (2026-11-26, roadmap prompt 2)**: `Assets/Editor/SceneryBuilder.cs` (called by the builder; art from
  `ArtSource/build_props.py`, models in `Assets/Models/Environment/Props/`, materials remapped by F1CarSetup incl. new
  `ENV_Lamp_Off/Red` and unlit `ENV_HillFar/HillNear/Trees`). Groups under `--- ENVIRONMENT ---`:
  - `PitBuilding`: `PitBuildingUpper_A/B` on all 13 garage modules (x -72..72, origin (x,0,-4)), banner = garage team colour.
  - `GarageDressing` (ours): AirBoom (0,0,-4); NoseRack (5.35,0,-5.25), TelemetryDesk (5.4,0,-7.0) + 2 Engineer_Seated,
    HelmetShelf (5.88,0,-9.3) on the +X wall (all yaw -90); ToolChest (-5.3,0,-7.6) yaw 90, TyreBlanketCart (-4.75,0,-9.3)
    (moved from (-4.9,0,-5.0) in prompt 10 for the used-tyre bay).
    Box colliders on nose rack, desk, chest, cart. Clear of the tyre wall, rack, cabinets, screens, panels, extinguisher.
  - `NeighbourDressing`: per open neighbour a ToolChest + TyreBlanketCart and 3 crew (team colour) at z <= -4.8.
  - `PitWallCrew`: 2 Engineer_Seated on the timing stand stools (x -1.3 / 0.42, z 8.6), Engineer_Stand at (2.65, 0, 8.55).
  - `StartGantry` (20, 0, 9.9): `StartLight_1..5` = `GameFlow.gantryLights` (ENV_Lamp_Off / ENV_Lamp_Red), lit with the TV's
    lights-out sequence (`GameFlow.SetStartLights`, `GantryLightsOn` for tests).
  - `TrackDressing`: PitEntrySign (-58, 0, 8.55), SpeedLimitSign (-46, 0, 8.75), TyreBarrier_4m at the pit exit (x 80/84,
    z 9.5) and both track wall ends (x +-80/84, z 24.3), MarshalPost x -30/45, 2 Marshal_Stand, CameraTower (10,0,25.7),
    10 SponsorBoard_6m along the track wall base (z 23.1, team names + colours from RaceTuning, TMP on the Label empty),
    6 FloodlightTower (4 behind the grandstand, 2 behind the pit building).
  - `GrandstandFlags`: 12 CrowdFlag_A/B/C in the near bays with `Assets/Scripts/FlagSway.cs` (not static).
  - `Bridges`: footbridges at x +-66 from the building face (deck 5.65 m over the lane, 4.15 m over the track), circuit
    name on both banners.
  - `Horizon` (unlit, no GI / shadows): Backdrop_Hills at the origin, 22 TreeCluster (past the bridges, grandstand ends,
    behind the stands), Skyline at (0,0,260) and (270,0,10) yaw 90, a 1200 m `GroundPlane` (matte `M_GroundGrass`,
    y -0.03). Rig camera far clip 1000 m (ProgressCapture and PerfProbe too).
  - `Podium` (-17.5, 0, -1.2) yaw 180 (numbers face our box) + Trophy on Stand_P1 + circuit name; inactive, shown by
    `GameFlow.podium` only in the Finished mode.
  - Lighting: pit building 0.12 lightmap scale (ours 0.3), our garage props 0.5, neighbour props 0.25, gantry/bridges
    0.12-0.15; people, signs, barriers, boards, floodlights, flags, podium and ground = light probes, no shadows (garage
    engineers cast); horizon unlit. Still one 1024 lightmap, 260 probes (fast-lane line now to x +-72).
  - Cars: per-driver helmets `Driver_Helmet_Car1/_Car2` replace the chassis' `Driver_Helmet` (kept, inactive).
  - Verified (Play mode via Unity CLI): car drive out + in min gaps (AABB, conservative) AirBoom 1.35 m, PitEntrySign 0.99,
    SpeedLimitSign 1.59, gantry / pit-exit barrier 2.84, everything else > 4 m; jacks seat 0.0 mm and lift 94.9 / 108.6 mm
    with 0.0 mm cradle gap; RELEASE button flush on the refreshed post; gantry 0 -> 3 -> 5 -> 0 lamps through the
    countdown; podium only when Finished. No console errors. Perf in `Docs/PERFORMANCE.md` "Scenery".
  - **Imported but not placed yet** (later prompts; `Assets/Models/PitProps/`): StrategyScreenStand (Screen), WristDisplay
    (Screen).
- **Pit lane life (2026-11-26, roadmap prompt 4)**: `Assets/Scripts/Race/PitLaneTraffic.cs` on
  `--- SYSTEMS ---/PitLaneTraffic`, built by `Assets/Editor/TrafficBuilder.cs`. Visual only (never feeds the sim).
  - Pools under `--- CARS ---/Traffic`: 6 `Straight_*` + 6 `Lane_*` F1_Car_LOD instances (team colour via shared
    per-team material arrays; nose number TMP shown for our cars). Straight cars cast shadows on PC only.
  - Main straight: every sim lap completion (not in the pit lane) sends a car along z ~17 from x -84 to +84 at 80 m/s x
    the sim pace (wet = slower), >= 9 m apart at the spawn; engine loop (Car group, pitch 1.35, Doppler 1) on <= 4 cars.
  - Neighbour stops: an AI car entering the sim's pit lane queues a lane car (one at a time, entry clear) that drives
    Entry -> its team's box (teams 1..4 = x -24, -12, 12, 24) with our car's path shapes (12 m S-curves), stops until
    the sim stop is over (>= 3.2 s: clunk, 4 gun brraps, clunk from `BoxSound_*`; `BoxLight_*` bar under the fascia blinks
    F1_Lamp_Amber), then leaves. Rules: no AI lane cars while either of our cars is pitting or due within 20 real s
    (those stops are skipped, `SkippedStops`); fast lane keeps 12 m; an S-curve only when no other car is in an
    overlapping S-curve and our cars aren't in that stretch; leaving waits for the fast lane (x merge-30..merge+14, cars
    standing behind the merge ignored: deadlock fix); team double-stack waits at its turn-in. Stats `Passes`,
    `ShownStops`, `SkippedStops`, `MinLaneGap` / `MinLaneGapAt` (body clearance).
  - Verified (Normal race, scripted Typical crew, 4x): 100 passes = 120 sim laps minus 20 laps run in the pit lane;
    16 AI stops: 10 shown, 6 skipped; all lane cars drained at the end; closest body clearance 0.8 m (car leaving box 12
    past the car stopped in box 24, mid S-curve, no overlap). Untested by ear: pass-by and box sound levels.
- **Effects (2026-11-26, roadmap prompt 5)**: `Assets/Scripts/Effects/PitEffects.cs` on `--- SYSTEMS ---/PitEffects`,
  built by `Assets/Editor/EffectsBuilder.cs`; amounts in `Assets/Settings/EffectsSettings.asset` (`EffectsSettings.cs`),
  scaled by Options > DISPLAY > **Effects** OFF / LOW / HIGH (`GameSettings.Effects`; Quest defaults to LOW = x0.35).
  - One world-space particle system per kind fed by `Emit()` (nothing emits on its own, so pooled / hidden cars leave
    nothing running): `Sparks` (gun on a nut, `WheelGun.Engaged`; burst on OnNutDone), `GunExhaust` (trigger held),
    `TyreSmoke` (rear wheels 1 s after OnDeparted; x0.12 on rain tyres or a wet lane), `Dust` (front wheels on
    OnArrived; `WheelAudio.HardHit`), `Spray` (behind every moving car incl. traffic, by distance x `WetLevel`), `Drips`
    (our garage door edge), `Splashes` (lane within 6 m of the player, z > -3.6), `Shards`
    (`FrontWingMount.DamagedWingPulled`). Generated textures `Assets/Textures/Effects/FX_SoftDot|FX_Puff.png`, materials
    in `Assets/Materials/Effects/`.
  - `BrakeGlow` disc (URP Unlit, HDR orange via property block) 0.12 m inboard in every hub of both cars, fading over 5 s
    after arrival; 8 pooled `RubberMarks` quads (two per release, fade over 30 s).
  - `ScalePunch` (1 -> 1.1 -> 1 over 0.3 s) on `PitBoardRace` (Engineer.Called) and `TV_Text` (OnStopFinished).
  - Verified (Play mode via Unity CLI): each effect emits where expected (sparks 22-39, exhaust, launch smoke 28 + 2 marks,
    4 discs glowing after arrival, spray 17-25 behind the leaving car in rain, drips ~25, splashes, dust 10, shards 10);
    OFF = nothing. Perf heavy rain + effects at player_start 287 batches / 356k tris (PC). Not seen in a headset.
- **Difficulty (2026-11-26, roadmap prompt 6)**: `GameSettings.Difficulty` (0 Easy, 1 Normal, 2 Hard; start panel stepper
  `DifficultyDown/Up` + `Difficulty` / `DifficultyInfo` texts; the start panel is now 1.0 x 0.76 m). `RaceTuning.difficulties`
  (stored in `RaceTuning.asset`; values + balance table in `Docs/GameLoopPlan.md` "Difficulty") and
  `RaceTuning.ForDifficulty(level)` = runtime copy for Easy / Hard (Normal = the asset). `RaceDirector.Difficulty` set in
  PrepareRace; `PitStopTimer.PenaltyScale` (1 outside a race); Easy: `RaceDirector` fills the rack with the called compound
  on each Engineer call (`TireRackFiller.FillRack(compound)`), `Assets/Scripts/Race/StopHints.cs` writes "NEXT: ..." on the
  `PitBoardHint` TMP (pit board, y -0.40) from `PitCarController.CornerChanged(i)`, jacks and wing state. Gun assist:
  `GameSettings.GunAssist` follows the level (EASY / NORMAL / OFF) until the player sets it in Options (PlayerPrefs key
  present). Saved best per level (`PitStop.Best.*` = Normal, `PitStop.Best.Easy.*`, `PitStop.Best.Hard.*`); the end
  panel title names the level.
- **Per-stop breakdown (2026-11-26, roadmap prompt 7)**: `PitStopTimer` ticks every frame of a stop into one of 9
  segments (`PitStopTimer.Segment`: JacksUp, FL, FR, RL, RR, Wing, JacksDown, Reaction, Idle; `StopResult.segments`, sum
  = `time`). Order of checks: not yet lifted -> JacksUp; light Green -> Reaction; a touched corner (gun on it via
  `WheelGun.RunningOn`, or not Tight) until `CornerChanged && Tight` -> that corner (the latest one first); mount Empty ->
  Wing; jacks lifted / socketed after the work -> JacksDown; else Idle. Refs `releaseLight`, `frontJack`, `rearJack`,
  `gun` wired by the builder. `AllResults` (race, oldest first), best clean stop saved in PlayerPrefs
  `PitStop.BestStop.Total` / `.0..8` (`SavedBestSegments`, `ClearSavedBestStop()`), `StopResult.bestBefore`.
  `Assets/Scripts/StopCard.cs` on `--- SYSTEMS ---/RaceScreens/StopCard` (1.4 x 0.5 under the TV, y 1.51..2.01, above the
  nose rack; built in `RaceBuilder.BuildScreens`): 8 s after each release, bar per segment (slowest outlined), penalties
  red, +/- vs the best. `Assets/Scripts/StopReport.cs`: colours, short names, averages, the end-panel tip. End panel:
  `PitStopsButton` (title bar) toggles `PitStopsPage` (`GameFlow.ShowPitStops`, `PitStopsText`). Verified: 7 stops,
  segment sums exact.
- **Rear wing setup (2026-11-26, roadmap prompt 8)**: START RACE -> `GameFlow.Mode.Setup` (tests that call the director
  directly skip it: High). Car 1 `ParkInBox()` with its rear mount emptied; `--- INTERACTABLES ---/RaceSetup/RearWingStand`
  (-2.6, 0, -6.6) (`RearWingStand.cs`, sockets on Slot_High / Slot_Low + `WingSlotFilter`, labels above, `Fill()`) and
  `BriefingBoard` (0.7, 0, -7.3), screen facing +Z with the `SetupPanel` canvas (FlowBuilder: forecast, both wings
  explained, status, USE HIGH + GO / GO TO GRID). `GameFlow.ChooseSetup(low)`: both cars `RearWing.FitWing(low)`,
  `RaceSim.SetOurWing`, car 1 away, lights; `GameFlow.SetupChosen` -> RaceRadio `wing_low` / `wing_high`; end summary
  "SETUP HIGH/LOW DF"; `LastSetupLow`. `RearWingMount.cs` on both cars' `Mount_RearWing` (interaction layer 5
  "RearWing", prefabs `Assets/Prefabs/RearWing_High/Low.prefab`, 5 kg, two-hand carry): hands only while
  `RearWingMount.SetupOpen` (Setup + Practice) and the car is Stopped; follows the car's visibility; release rule
  "REAR WING". Sim: `RaceCar.lowWing`, `RaceTuning.WingPace/WingWear` (Low -1.0 s/lap dry, +3.2 x wetness, wear x1.02),
  AI teams pick from `RaceSim.ForecastRainChance` / `ForecastText` (own random stream), Engineer + StopSaves use the wing
  wear. Balance table in `Docs/GameLoopPlan.md` "Rear wing setup" (Tools > Pit Stop > Race Sim Wing Table).
- **Safety car (2026-11-26, roadmap prompt 9)**: sim in `RaceSim` (`SafetyCar` None / Out / InThisLap, events
  `SafetyCarDeployed / InThisLap / Ended`, `PitCost`, `AiScStops`, `DeploySafetyCarNow(n)` for tests). Planned at the start
  from its own random stream (`scChance` 0.4, `forceSafetyCar`): out on lap 3..laps-2 for 2-3 leader laps, green with >= 2
  laps to race ("SC in this lap" one lap before). Under it the cars move leader first: the leader at baseLap x
  `scLapFactor` 1.6, the others close up to `scGap` 1 s (at most baseLap x 1.25), no overtaking, wear x0.3, strategy stop
  cost x0.5 (measured: ~30 race-s vs 64); AI cars on tyres past 30-60 % may take the cheap stop. `RaceDirector.ScBoost`:
  the sim runs x1.5 while no car of ours is in the pit lane (the 0.2x pit slow-down is unchanged).
  - Player decision: `EngineerBrain.offers` (`SafetyCarOffer`: Open / Accepted / Declined) for each car without a call,
    for its pit entry >= `scOfferMinLaps` 0.5 away (~12-30 s real). `Engineer.PressBox(i)` = a "your call" stop
    (`EngineerCall.safetyCar`, FreeChoice, double-stack when both); a press after the window = `OfferRefused`.
    `Recommend(i)` (headless default, scripted crew `ScPolicy.Recommend`).
  - Pit console: `--- INTERACTABLES ---/PitConsole` (PitProps model) at (2.6, 0, -4.45) yaw 180 (just inside the garage
    door, buttons face the player in the garage looking out), `Assets/Scripts/Race/PitConsole.cs`: BOX CAR 1 (left) /
    BOX CAR 2 (the model's Car1 / Car2 caps are swapped so car 1 is on the left), hit volumes `Hit_Car1/2`
    (XRSimpleInteractable), cap dips 12 mm, haptics; Dark / blinking amber (offer) / green (boxing). ASK button dark.
  - Presentation: TV map yellow frame + SC marker (`SC_Label`) + "SAFETY CAR" / "SAFETY CAR IN THIS LAP" / "GREEN FLAG";
    tower header SAFETY CAR / SC IN THIS LAP; pit board offer block with a countdown bar and SC tags;
    `Assets/Scripts/Race/SafetyCarVisuals.cs` (`--- SYSTEMS ---/SafetyCarVisuals`): beacons on the release light and the
    pit wall (x -4) flash, MarshalPost flags wave (taken out of static + `keepSeparate` of TrackDressing's combiner),
    crowd murmur / quieter / cheer at green; `PitLaneTraffic`: the SafetyCar model (`--- CARS ---/Traffic/SafetyCar`,
    light bar flashing) leads the train down the straight, all straight cars at its speed. Radio: 7 `sc_*` lines.
  - Built by `Assets/Editor/SafetyCarBuilder.cs`. Balance: Tools > Pit Stop > Race Sim Safety Car Table
    (`RaceSimReport.SafetyCarTable`), table in `Docs/GameLoopPlan.md` "Safety car".
  - Verified (Play mode via Unity CLI, scripted crew, short races 4x): BoxBoth, BoxOne, StayOut, Late (refused + radio),
    rain + damaged wing + double-stack (SC YC Wet + wing, queued, 0 mistakes), FreeChoice on in SC stops, time scale 0.82
    (= 4.1 x 0.2) while stopped, a natural safety car in seed 5. Untested by hand: button reach / feel, reading the
    countdown, beacon visibility, crowd level, the TTS lines.
- **Crew tasks (2026-11-26, roadmap prompt 10)**: `Assets/Scripts/CrewTasks.cs` (`--- SYSTEMS ---/CrewTasks`, per car: flap
  call + target, debris, `TyresInBox()`, practice `PracticeFlap/PracticeDebris`), built by `Assets/Editor/CrewTasksBuilder.cs`.
  - Flap adjust: the engineer adds `flap` (+-1..2 clicks, `flapCallChance` 0.35, own random stream) to some calls
    (`EngineerCall.flap`, `RaceCar.flapCall`); radio "Front wing, plus. Two clicks."; pit board FLAP+2 / FLAP OK. Front wing
    prefabs High / Low have `WingFlap` (setting -3..+3, `Indicator` TMPs) + two `FlapAdjuster` knobs (endplate outer face,
    wing-local (+-0.975, 0.12, -0.22), +Y = outward). `FlapWrench` (PitProps/FlapWrench, `--- INTERACTABLES ---/FlapWrench`,
    0.6 kg, dynamic attach) hangs tip down on `WheelGunHook/WrenchHolder` (pegs + socket, interaction layer 6 "Wrench") at
    (1.25, 1.02, -3.47). Engage: tip within 4.5 cm of the knob and pointing in (35 deg); every 45 deg of turn = one click,
    clockwise from outside = plus; haptic tick + `click_002`. Target = arrival setting + clicks (fixed at parking); the sim
    carries the setting (`RaceCar.flap`), done = `-flapBonus` 0.25 s/lap for the stint, missed = `+flapPenalty` 0.5.
  - Debris: `RaceSim` rolls `debrisChance` 0.2 per stop of ours at pit entry (own stream; 1-3 pieces, side); the director
    spawns them via `SidepodDebris` on each car (`F1_Chassis/Inlet_L|R` at chassis (-+0.45, 0.37, 0.39)), prefabs
    `Assets/Prefabs/Debris_Paper|Rubber|TearOff.prefab` (`DebrisPiece`, kinematic in the inlet, loose once grabbed, gone 3 s
    after landing); `DebrisBin` (`--- INTERACTABLES ---/DebrisBin` at (-1.45, 0, -3.35)). Radio "Debris in the left sidepod";
    pit board DEBRIS L/R. Left in: `DebrisLoss` 0.4 s/lap per piece per lap of the stint (max 3), "overheating" a lap later.
  - Used tyres: no automatic clearing in a race except Easy (`Difficulty.autoClearUsed`). A car parking with old wheels on the
    floor in our box (x -7..7, z -4..3.2) = mistake "TYRE IN BOX (xn)", +3 s each, max 2 (`PitStopTimer.tyreInBoxPenalty/Max`).
    Cart (`--- INTERACTABLES ---/UsedTireCart`): Rigidbody 40 kg (no Y motion, no tipping), low body collider, handle
    `HandleGrabZone` (GrabZone layer) + `JackFloorConstraint`. `UsedTyreBay` (`--- INTERACTABLES ---/UsedTyreBay` at
    (-5.38, 0, -5.85) yaw 90, open side +X; `ReturnZoneTrigger`): a wheel let go in it goes with a thud; the cart within 0.9 m
    is unloaded one wheel per 0.35 s. `UsedTireCart.Count / RemoveOne`.
  - `PitBox`: two cars arriving on the same tick no longer both drive into the box (tie-break: lower car number first) and a
    car keeps `followGap` 10 m behind the other in the pit lane (`PitCarController.FollowLimit`).
  - Headless: `RaceTuning.autoCrewTasks` (+ `autoCrewTaskTime` 2 race-s per task; ignored = TYRE IN BOX from the 2nd stop);
    Tools > Pit Stop > Race Sim Crew Tasks Table. Scripted crew `doTasks` / `DefaultDoTasks` (debris into the bin, flap via
    `FlapAdjuster.Twist`, clears floor wheels and pushes the cart to the bay and back between stops).
  - Verified (Play mode via Unity CLI): wrench engages the knob (12 mm, 0 deg), 2 x 50 deg clockwise = +2, task done; debris
    to the bin and onto the floor (gone after ~4 s); debug panel FLAP / DEBRIS; Typical crew short race with tasks: 3 flaps,
    6 debris pieces, 5 cart trips (20 wheels), 0 mistakes; without: TYRE IN BOX +6 s on stops 3-5, 3 flaps missed, 6 pieces
    left; double-stack with a full cart (crew clears first: that stop 47 s), 0 mistakes. Untested by hand: wrench grip and
    twist feel, reaching the knobs, pulling debris, pushing the cart, the 3D lines.
- **Tyre allocation (2026-11-27, roadmap prompt 11)**: sets per team per race in `RaceTuning.allocationShort` {S2 M2 H1 I2 W1}
  / `allocationNormal` {2,2,2,2,2} (a set = 2 front + 2 rear); Easy `unlimitedTyres`, Hard `softMediumSets` -1 (via
  `ForDifficulty`). Practice = unlimited (no sim).
  - Sim: `TeamTyres` per team (`RaceSim.teamTyres`, ours `OurTyres`: wheels left per compound + size, `NewSets`, `TakeWheel`,
    `ReturnWheel`, `TakeSet`, `SetsUsed`, `allocated`). Starting sets come out of it: ours planned by `TyrePlanner` (slick
    DP over the rest of the race on the car's share = half rounded up; `StartCompound(i)`), AI as before; no set left = the
    nearest compound of the class. Automatic stops (`TakeStopTyres`): a set or an alternative of the class, else a used set
    (ours: least worn kept; AI `aiUsedSetWear` 0.45). `ourUsedSets` (`UsedSet` compound + wear): headless = sets that came
    off; a real race = `RaceDirector.ScanUsedSets` every second from the used wheels lying in the garage (not on a car).
    `CompleteStop(..., fittedWear)`: a refitted used wheel keeps its wear; `RaceCar.stintUsed` (tower N / U).
    Counters `ourUsedStops`, `aiUsedStops`, `aiSwitched`.
  - Engineer: `ChooseTyres` picks among new sets still available (`Available`: minus a set the other car's open call
    holds) and used sets (not one the other call claimed) by a plan for the rest of the race (`TyrePlanner.WithFirst` for
    slicks, a 2-stint plan for rain tyres); a new set wins a close one. Call flags `used` / `usedWear` / `lastSet`; radio
    "Used set." / "Last new set of those." (2 new lines); pit board "USED SOFT", "LAST SET". The SC offer guess uses it too.
  - Scene: `Assets/Scripts/TyreAllocation.cs` (`--- SYSTEMS ---/TyreAllocation`, static `Instance`, `TryTake/Return/Left/Sets`).
    `TyreStackSpawner`: no wheel left of that size = `error_006` buzz + haptic, nothing spawns. `TyreStackReturn` (trigger
    `Grab_*/PutBack` from the top tyre down to 0.7 m): a new, never-fitted, unworn wheel of that stack let go there goes back
    (`impactSoft_medium_000`). `TyreBayCounter` per bay (`TireWall/Count_<Compound>`, on the coloured header sign at z
    -10.895, y 2.3): "x2" white, F / R wheels underneath when uneven, dark when out; empty with no allocation.
    `WheelInfo.Wear` / `SetWear` / `fitted` + `WearDot` (lamp disc on the outer sidewall, green < 1/3, amber, red > 2/3;
    practice arrivals 0.75). `PitCarController.SendCarIn(tyres, wing, wear)`, `GetFitted(..., wear)`.
  - Panels: setup board title bar `SetupPanel/Tyres` (START CAR 1 / CAR 2 compound + TYRE SETS); the forecast now wraps
    (a wet-start forecast ran off the board before). End panel: "TYRE SETS USED  S 2/2 ...". Tower: our cars N / U.
  - Scripted crew: prepared wheels come out of the allocation; a used-set call is fitted from the cart; the cart isn't
    emptied while we're down to <= 1 new slick set.
  - Balance + checks in `Docs/GameLoopPlan.md` "Tyre allocation".
  - Verified (Play mode via Unity CLI): start sets out of the allocation (wet start: Wet x1 short -> car 2 on Inters);
    counts through a race with a double-stack and the "last set" call; Medium stack run dry -> buzz, nothing spawned;
    put-back restores the count, a wheel dropped elsewhere doesn't; used Soft set (0.25) on the cart + no new slicks ->
    "used set, softs" -> fitted from the cart -> the sim car on 0.25 wear (0.98 two laps later), tower U; the other car
    took the other used set (no double-booking); end panel + setup board text. Untested by hand: reading the counts from
    the garage, the buzz, putting a wheel back on a stack, the dots in the headset.
- **Playtest fixes 2 (2026-12-02, first headset session over Link)**:
  - No far grabbing: `Assets/Scripts/NearOnlyGrabFilter.cs` (hover + select filter on both Near-Far Interactors, added
    by the builder): only objects whose nearest collider point is within 0.25 m of the hand's attach point. The ray still
    presses `ReleaseButton`, `PitConsole` and `PitDebugPanel` buttons (`IsRayButton`), the canvas panels (UI module) and
    teleports.
  - `Assets/Scripts/PlayerPropCollision.cs` on the XR Origin: `Physics.IgnoreCollision` between the CharacterController
    and every interactable's colliders (incl. ones registered later: wall wheels, debris). Fixes stepping up onto a jack
    and standing on a held gun. Walls, car, rack and boundary still block.
  - Holster: `GameSettings.HolsterHeight` 0.85 m (48.6% of a calibrated height); `HipHolster.CurrentHipHeight` drops
    0.75 x the head's drop below its standing height (highest seen, reset on a settings change; 5 cm dead zone, min 0.3 m).
  - Same-stop rule (narrowed 2026-12-04): `PitCarController.Visit` (+1 per SendCarIn / ParkInBox);
    `WheelCorner.FitTight` marks each arrival wheel `arrivedOn` / `arrivedVisit` (after the fit); `WheelSocketFilter` on
    that car's hubs refuses only those once off, during that visit, and always keeps the wheel it already holds. Wheels
    fitted during the stop can come off and go back on (rack / cart fine; used-set refits at a later stop still work).
  - Grab anywhere (2026-12-04): the near filter measures to the nearest collider surface (`Collider.ClosestPoint`;
    XRI's `GetDistanceSqrToInteractor` measured to the collider's transform = the wheel centre / the jack's floor-level
    root). `JackFloorConstraint` keeps the spot the hand took hold of under the hand (frame, shaft, handle) instead of
    snapping the handle grip to it. Verified: tyre tread +5 cm, all jack colliders, shaft at 0.15..0.77 m height
    allowed; mid-shaft carry 0.5 m: held spot <= 1.9 mm from the hand, upright.
  - Pass-bys: `PitLaneTraffic.audibleAtOnce` 1 (was `maxVoices` 4), `voiceInterval` 8 s, `passVolume` x0.7, stat
    `AudiblePasses` (measured 3 of 26 in 85 s).
  - PC bake (blotchy garage walls/floor): 64 / 1024 / 512 samples, OIDN on direct, indirect and AO, Gaussian 1 on
    indirect, HQ lightmap compression (Quest unchanged). Bake ~1 min on the desktop GPU.
  - Verified (Play mode via Unity CLI, no headset tracking): filters on both hands, far wheel / gun refused, near wheel
    and far RELEASE allowed; jack colliders 6/6 ignored by the body; removed wheel held at the hub 3 s with the car lifted
    not re-taken, a new wheel accepted; holster 0.85 -> 0.44 m for a 0.6 m crouch. Untested by hand: all of it in the
    headset (reach distance feel, crouch feel, pass-by level, the new bake).
- Scene `Assets/Scenes/PitStop_Greybox.unity` (in Build Settings) is built by `Assets/Editor/PitStopGreyboxBuilder.cs` (menu **Tools > Pit Stop > Build Greybox Scene**). Re-running the builder overwrites the scene, so do hand edits in the scene *or* the builder, not both.
- **Lighting is baked: a rebuild wipes the lightmaps, so always use Tools > Pit Stop > Rebuild + Bake** (builder, then
  `Lightmapping.BakeAsync`, then save; ~1 min). After a hand edit: Tools > Pit Stop > Bake Lighting. The APK build warns
  if the scene has no lighting data or was changed > 10 min after its bake.
- Layout: lane runs along X, car faces +X (its left is +Z), garage at -Z, pit wall at +Z. Car is at the origin.
  Zones (z, all x -80..80): garages -12..-4 | working lane -4..3 | fast lane 3..9 (white line at z 3) |
  pit wall 9.25..9.75 (1.1 m + 3 m fence posts every 4 m) | track 10..24 (edge lines) | grass 24..27 | grandstand from 27
  (6 steps of 0.5 m x 1 m, x -60..60, roof on posts).
  - Environment art (Blender script `ArtSource/build_environment.py`, header documents origins; `Assets/Models/Environment/`):
    - Garages: `Garage.fbx` at (x, 0, -4) for x 0 (ours, ENV_Team_Blue), +-12, +-24 (neighbours: renderer override on
      the ENV_Team slot, green/red/orange/yellow); `Garage_Closed` at x +-36..+-72 (to x +-78; team slot left Blue).
      Interior to z -12, inner walls x +-5.9, roof 4.5..4.75 (topdown view now shows the roofs), fascia z -4..-3.73,
      y 3.52..4.75, light strips (ENV_Glow), pilasters x >= 5.75 at z -4.25..-4, cabinets on -X wall x -5.9..-5.27,
      z -11.8..-8.4, extinguisher on +X wall at z -4.55. Colliders (boxes): floor, side walls, back wall, cabinets;
      closed = one solid block.
    - Pit wall: `PitWall_4m` every 4 m, x -78..78, z 9.5 + one long BoxCollider (`PitWall/WallCollider`, 1.16 m).
      `TimingStand` at (0, 0, 8.75) (z 8.3..9.2, no gap in the wall needed), desk collider; pit board TMPs are children of
      its `PitBoard_Screen` empty (screen 1.76 x 0.96, centre y 1.9): BOX +0.24 (auto-size 1.2..2.2), FRONT WING -0.06,
      LAST -0.30, facing -Z.
    - Track: greybox surface/lines/grass kept; `Track/TrackWall`: `TrackWall_4m` every 4 m along z 24 + one collider.
    - Grandstand: `Grandstand_10m_A/B` alternating for x -25..25, `Grandstand_10m_Far` (block crowd) for |x| >= 35, step 10,
      z 27 (rows to z 33.2, roof 6.75). No colliders. Triangle trim (2026-11-01): walls unbevelled, 5 fence cables,
      spectators without legs.
      Crowd ambience moved to (0, 3, 30).
    - `Assets/Scripts/StaticMeshCombiner.cs` on every env group (Garages, PitLane, NeighbourBoxes, PitWall, Track,
      Grandstand, PitEquipment): merges at load into one mesh per material per lightmap per 24 m of X (keeps merged
      meshes out of the scene file; the lightmapper still sees the pieces). Lightmap-aware (each piece's atlas rect is
      baked into UV2, merged renderer gets the lightmap index) and lightmapped pieces stop casting realtime shadows.
      Never merges TextMeshPro (it had frozen the pit board text since the env-art commit, fixed 2026-11-01);
      `keepSeparate` = PitEquipment/ReleaseLight (lamp materials swapped at runtime; its realtime shadows still go off).
      Static art (env, LOD car, TireRack/TireWall/UsedTireCart/ReleaseLight) imports with Read/Write + lightmap UVs;
      merged pieces are not batching-static. `CombineStaticGeometry` was removed (its merged UV2s overlapped).
    - Materials (F1CarSetup): `Assets/Models/Environment/Materials/` ENV_Palette (smoothness 0.25), ENV_Glow (white x3,
      baked emissive), ENV_Team_Blue/Green/Red/Orange/Yellow; `Assets/Models/F1Car/Materials/F1_Team_*` (same colours)
      for `F1_Car_LOD`'s "F1_Team" slot. Remaps: ENV_Palette/ENV_Glow/ENV_Team (-> Blue), F1_Team (-> Blue).
  - Pit boxes: ours = white outline x -4.5..4.5, z -1.5..1.5 (quads at y 0.005); neighbours same in team colour, empty
    (since 2026-11-26 their cars only come in for stops, see "Pit lane life").
  - Env groups under `--- ENVIRONMENT ---`: Garages, PitLane, NeighbourBoxes, PitWall, Track, Grandstand, PitEquipment (all static).
  - Greybox materials in `Assets/Materials/PitStop/` (M_Asphalt, M_TrackAsphalt, M_Concrete, M_WhiteLine,
    M_TeamGreen/Red/Orange/Yellow (box markings), M_Grandstand, M_Grass, M_Screen). M_GarageFloor/Dark, M_TeamBlue removed.
  - Lighting (builder `SetupLightingSettings` / `BuildLightProbes` / `SetLightmapScales`; details in
    `Docs/PERFORMANCE.md` "Lighting setup"): sun Mixed, **Subtractive**, realtime shadow colour (0.45, 0.49, 0.58);
    `Assets/Settings/PitStop_Lighting.lighting`: baked GI, GPU lightmapper, 10 texels/m, one 1024 atlas (packing Custom,
    repack off), compressed, 32/128/128 samples, 2 bounces, subtle AO, non-directional. Trilight ambient baked.
    Lightmap scale: our garage + box slab 1.5, neighbours 0.4-0.5, near pit wall/stand 0.6, far stuff 0.2-0.3; the lane
    floor is 3 slabs (x -12..12 = `LaneFloor_Box`). 252 light probes (`--- LIGHTING ---/LightProbes`: 1.5 m grid over
    garage/box/fast-lane edge at 0.4 + 1.6 m, S-curve grid, fast-lane line) + baked box reflection probes in the garage
    and over the box. Lightmap data in `Assets/Scenes/PitStop_Greybox/`. Realtime casters at runtime: car, wheels (not
    the nuts), jacks, gun (not its ring), wing.
- Props (world pos): TireRack (0,0,-3) | WheelGun on a hook at (1.25,0.954,-3.0), turned 90 (barrel +X), hanging by its
  top handle loop on the hook arm | UsedTireCart (-3.6,0,-3.1) rot 180
  (model handle is at +X, so 180 puts it at -X) | two-level WingStand around (3.55..4.15, 0, -4.06..-2.14), see Front wing below |
  FrontJack (3.10, 0.21, -1.6) / RearJack (-2.40, 0.18, -1.6) = start positions, JackPoint rotation, parked beside the car on
  the garage side (car path clears them; the front one sits ~0.3 m ahead of its jack point so pushing it straight in (+Z)
  passes in front of the front wing) | ReleaseLight (5.2,0,0) rot -90 (post at z -1.75, lamps face -X) |
  TireWall (0,0,-10.4), back at z -11.0 | TV_RaceMap + ResultsPanel on the garage's +X wall (see Screens below).
  The debug panel pedestal (-2, 0, -4.4) stands on the garage's 4 mm painted threshold line (cosmetic, no clash).
  WheelGun + jacks + wheels are under `--- INTERACTABLES ---` (not static); the rest under PitEquipment.
  Settings (holster side/height, gun assist, haptics, locomotion, audio, garage lights...) come from GameSettings: see
  "Options menu + settings" below.
- Wheels: `Assets/Prefabs/Wheel_Front.prefab` / `Wheel_Rear.prefab` (built by the builder from the FBX): XRGrabInteractable
  (dynamic attach, Default + Wheel, select mode **Multiple**), Rigidbody 10 / 12 kg, convex MeshCollider = a 24-sided
  cylinder of the tyre's size (`Assets/Prefabs/F1_Wheel_Front|Rear_Collider.asset`, 92 tris; the 2026-11-26 remodelled
  wheels have > 255 faces, so a hull of the render mesh would be partial), `WheelInfo` (size,
  compound, `nut`, `nutPoint`). The FBX has a separate child `Nut` (origin = wheel centre, axle = local X); `NutPoint` = its
  tip (child of the Nut, front x -0.173, rear -0.208), forward = outward (-X, outward on all four hubs).
  `WheelInfo.SetNut(out01, spin)`: flush = tight, backed out 30 mm along -X = loose; a new wheel starts backed out.
  - `Assets/Scripts/TyreCompound.cs`: enum Soft/Medium/Hard/Inter/Wet + helpers (IsGrooved, Next, Colour, Upper).
  - `WheelInfo.SetCompound()`: tyre stripe = material slot 1 -> `F1_Tyre_<Compound>`; Inter/Wet render the `_Grooved` mesh.
    The collider is the cylinder above for both (same outline).
    Grooved meshes have identical pivot, bounds and nut tip, so NutPoint and grabbing line up (verified 0.0 mm).
  - `Assets/Scripts/WheelFactory.cs` (`--- SYSTEMS ---/WheelFactory`, `WheelFactory.Instance.Create(size, compound, pos, rot)`):
    the only place wheels are made (car, rack, wall, tests). Keeps loose wheels (not in a socket/hand) <= 16, destroying the
    oldest loose one.
  - Two-hand carry: `Assets/Scripts/WheelCarry.cs` (grab transformer after XRGeneralGrabTransformer in the single-grab chain;
    multi-grab chain = XRGeneralGrabTransformer only). One hand: wheel hangs 12 cm lower and trails (smoothing 4, tighten 0).
    Two hands: XRI's normal multi-hand grab, no drop, no smoothing. Sockets: no change (socket drops it when a hand joins).
- Hubs: all four `Hub_*` have WheelAttach (identity), trigger r 0.35, XRSocketInteractor (layer Wheel),
  `WheelSocketFilter` (front hubs take Front wheels, rear hubs Rear) and `WheelCorner`.
- `Assets/Scripts/WheelCorner.cs` (FL/FR/RL/RR): `State` Tight / Loose / Empty, UnityEvents `OnTight/OnLoose/OnEmpty`.
  Acts as a select filter on its current wheel: the hub socket can always hold it; a hand only when Loose AND the car
  `IsLifted` (refusals logged, empty hands only). Not via layers: layer Nothing (or disabling the grab) would make the socket
  drop the wheel. Empty: socket active only while the car is Stopped and lifted; a snapped-in wheel is Loose.
  `GunToggle()` (Tight -> Loose needs the car lifted; Loose -> Tight any time), `CanGunToggle`, `FitTight(wheel)`,
  `DestroyWheel()`, `TightCompound` (compound when last tightened), `Attach`. Nut follows the state (`RefreshNut`: Tight
  flush, Loose 30 mm out; an empty corner has no nut, it leaves with the wheel); `ShowGunProgress(t)` while the gun runs:
  travels between the two and spins 5 whole turns over the 0.4 s (~12 turns/s), so it ends exactly at rest.
- `Assets/Scripts/WheelGun.cs` on `--- INTERACTABLES ---/WheelGun`: XRGrabInteractable (Default + Gun, attach `GripAttach` at
  the pistol grip, identity = barrel along the hand's forward), Rigidbody 4 kg. 2026-11-26 model: nut socket r 0.083 at
  the front (tip z 0.20), top carry handle (round bar, bottom 0.241 above the grip), thin hose stub below the grip (no
  collider); 4 boxes: motor housing (top y 0.19), nut socket, pistol grip, handle bar only (the loop stays open for the
  hook arm). Select mode Multiple: a second hand can hold the top handle (`secondaryAttachTransform` = `Attach_FrontGrip`;
  its own XRGeneralGrabTransformer with two-handed rotation FirstHandOnly, so the second hand steadies but doesn't
  steer); the buzzing `hand` is the first hand, or the other one when the first lets go. Engages a corner when
  Nozzle_Tip is within 6 cm of its NutPoint and the barrel is within 25 deg of the axle (yellow LineRenderer ring `NutCue`
  on the nut). Trigger (activate) held 0.4 s while engaged flips Tight <-> Loose (one action per pull). Buzz while running,
  strong pulse when done; UnityEvents `OnGunStart/OnGunStop/OnNutDone`. Drives the nut animation (only if the toggle would
  work; trigger released early or gun moved off -> the nut goes back). Status light = FBX child `StatusLight` (ring):
  dim amber (F1_Lamp_Amber + property block at 20%) while lined up, amber while running, then 3 flashes in 0.6 s green
  (tightened) or orange (loosened), then off. `LightState` for tests. Hangs on
  `PitEquipment/WheelGunHook/GunHookSocket` (socket, layer Gun only, starts holding the gun), or goes in the hip holster.
- Front wing (all wired by the builder):
  - Interaction layer 4 = "Wing". Prefabs `Assets/Prefabs/FrontWing_High/Low/Damaged.prefab` (from the FBX, origin = mount
    pivot, span 1.92 m along X): XRGrabInteractable (dynamic attach, Default + Wing, Multiple), Rigidbody 7 kg, 4 boxes
    (main plane, flap stack, 2 endplates, from the Blender script numbers), `WheelCarry` reused (one hand: 15 cm sag,
    smoothing 3; two hands steady), empties `Grip_L/Grip_R/Grip_Mid`, `Assets/Scripts/WingInfo.cs` (Level High/Low/
    Damaged), `Assets/Scripts/HoverTint.cs` (whole wing brighter on hand hover: it's one mesh, so not just the endplates),
    AudioSource + `WheelAudio` (thud into mount/stand slot after a hand had it, bump when loose).
  - Mount: `F1_Chassis/Mount_FrontWing` (the prefab's static wing removed): socket (Wing layer, `WingAttach` identity,
    trigger r 0.3) + `Assets/Scripts/FrontWingMount.cs` Fitted / Empty, select filter on its wing: hands only while the car
    is Stopped AND the front jack is Lifted (refusal logged); empty mount active only then too. `FitFresh(damaged)` on
    arrival (old wing destroyed, like the wheels), hidden at Exit, `HasDamagedWing`.
  - Damage: `PitStrategy.DamageNextCar` (one car, cleared on arrival; context menu / debug panel / key D) or serialized
    `damageChance` (0). Pit board `PitWall/TimingStand/PitBoardWing` "FRONT WING" (orange, y 1.57) while the car is
    Arriving/Stopped with the damaged wing on; "BOX" moved to y 1.86, "LAST" line to y 1.34 (smaller).
  - `Assets/Scripts/WingStand.cs` on `PitEquipment/WingStand`: frame (base, 2 posts at x 3.36 behind the wings, arms) +
    sockets `Slot_Spare` (y 0.98, filled with a High wing at Start / `FillSpare()`, also from FILL RACK) and
    `Slot_Damaged` (y 0.38, empty); wings turned 90 (span along Z, nose +X), hover preview on.
  - Release rule adds: mount not Empty ("WING", checked after the wheels, before the jacks). Leaving with the Damaged wing
    on = mistake "DAMAGED WING" (`HasDamagedWingMistake`), +8 s (`damagedWingPenalty`). Low for High is fine for now.
- Lamp materials (F1CarSetup): F1_Lamp_Off/Red/Green/Amber/Orange; Green/Amber/Orange glow x2 (x4 washed Green out to cyan).
- Physics layer 8 = "GrabZone": collides with nothing (collision matrix row/column off), but the starter rig's near-far
  sphere casters include it (builder adds it to their mask, which was Default only). Used for the jack handle volumes and
  a holstered gun: hands find them, physics ignores them.
- Hip holster: `Assets/Scripts/HipHolster.cs` on `XR Origin (XR Rig)/HipHolster` (+ `Socket`, layer Gun only, trigger
  r 0.14 centred 0.1 m up, hover mesh on, Ignore Raycast; thin dark `Clip`/`Strap` boxes). Position = head dropped to rig
  floor + 0.85 m since 2026-12-02 (lower when crouching, see "Playtest fixes 2"; measurements below are from 0.95 m), 0.25 m to the side (`side`, Right by default; was 0.22 before the wider 2026-11-26 gun) and 0.05 m
  forward of head yaw; yaw only, smoothed (snaps if > 0.75 m away, e.g. teleport). Gun pose (2026-11-26): upright like on
  the hook, barrel forward tipped 20 deg down, pistol grip at hip height, top handle ~1.19 m, hose stub along the thigh
  (the old barrel-down pose would push the new gun's hose 0.33 m out in front). Measured: gun 0.17-0.33 m to the side of
  the head axis, y 0.66-1.23, z -0.15..+0.30, both sides; no world colliders inside it. While holstered the gun's
  colliders go on GrabZone (no pushing the player/car), restored when drawn. The hook still works too.
- Strategy: `Assets/Scripts/PitStrategy.cs` (`--- SYSTEMS ---/PitStrategy`): `CalledCompound` (default Medium), `CycleCall()`,
  `OnCallChanged`, `ArrivalCompound` (Soft, or Medium when Soft is called: the car always arrives on a different compound).
  Pit board = TMP `PitBoard` on the timing stand screen facing the box: "BOX: <COMPOUND>" in the compound colour.
- Tyre flow: TireWall (supply) -> TireRack -> car -> UsedTireCart.
  - TireWall: `Assets/Scripts/TyreStackSpawner.cs` on `Grab_<Compound>_<Front|Rear>/GrabTarget` (10 bays): invisible box the
    size of the flat top tyre (0.72 x tyre width x 0.72, centred half a width below the empty) + XRSimpleInteractable. A hand
    selecting it gets a new wheel (factory, upright at the top tyre) via SelectExit target + SelectEnter wheel. Infinite.
    Wall box collider (0.65 m tall) so you can't walk into the stacks; garage TeleportArea now ends at z -9.9 (just in front
    of the wall, bays within reach).
  - TireRack: sockets on all 8 slots (layer Wheel, WheelSocketFilter: slots 0-1 front, 2-3 rear; bottom shelf = car 2
    later). `Assets/Scripts/TireRackFiller.cs`: `FillRack()` puts called-compound wheels into the empty top sockets; runs
    at Start (NewWheel removed: the filler fills the rack at the start).
  - UsedTireCart: sockets on UsedSlot_0..3 (layer Wheel, any wheel); `Assets/Scripts/UsedTireCart.cs` `EmptyCart()`
    destroys them (debug panel, Easy races). Pushable since prompt 10 (see "Crew tasks").
- Jacks (FrontJack / RearJack, all wired by the builder):
  - Interaction layer 2 = "Jack". Grab = XRGrabInteractable, layers Default + Jack (Jack only while socketed), VelocityTracking,
    attach = root child `GrabAttach` (handle grip rest pose; doesn't swing with the arm), Rigidbody 25 kg, rotation X/Z frozen,
    fixed inertia (6, 6, 0.5) with identity rotation (the automatic one is tilted by the shaft collider and tips the jack over).
  - Colliders: 2 wheel spheres at the axle (stands on them, rolls over the anchor discs), frame box ~8 cm off the floor,
    shaft box on the Arm. `Handle_Grip` in the FBX is misplaced, so the builder moves it to the handle end (front arm-space
    (0, 0.81, 1.25), rear (0, 0.75, -1.05)). Handle volume (GrabZone layer): box 0.65 x 0.25 x 0.25 on the grip around the
    T-bar + capsule r 0.1 up the upper half of the shaft (`Arm/ShaftGrabZone`); these are the lever's colliders. Centre of
    mass pinned (front (0, 0.114, 0.468), rear (0, 0.139, -0.503)) so the volumes don't change how it rolls.
  - `Assets/Scripts/JackFloorConstraint.cs` (XRBaseGrabTransformer, the jack's only grab transformer): while a hand holds it,
    root stays at floor height and upright, follows the hand in X/Z + yaw, grip under the hand. Keeps the jack's heading at
    pickup and turns with the hand's yaw from there (no snap).
  - `Assets/Scripts/JackSocketFilter.cs`: hover/select filter so each socket only takes its own jack.
  - Sockets `--- SYSTEMS ---/JackSockets/JackSocket_Front|Rear` (not parented to the car) at the parked car's JackPoint poses,
    trigger r 0.3, layer Jack, hover mesh on, attach offset = GrabAttach offset so the jack origin (cradle) lands on the jack
    point. Active only while the car is Stopped (PitCarController sets `socketActive`).
  - `Assets/Scripts/JackLever.cs`: handle = XRSimpleInteractable (Default) on Arm/Handle_Grip with the big volume, always on.
    Free jack: selecting it hands the hand to the jack grab (hand snaps to the grip). Socketed: it is the lever (the jack
    body is Jack-layer only, so a hand can't get both). Hover on handle or body tints the Arm brighter (property block,
    `HandleHighlighted`). Lever input uses the hand minus its grab offset, so grabbing the end of the volume works.
    Hand height between the grip's rest and lifted heights drives the arm 0..15 deg (smoothed with Time.deltaTime); the lift
    direction is measured from the model (front +X, rear -X: the rear arm is mirrored). Held past 90% = Lifted (latch, strong
    haptic pulse, `OnLifted` = clunk hook), held below 10% = Lowered (`OnLowered`); let go mid-way it settles to the latch.
    Pull-out: while Lowered, moving the hand on the handle > `pullOutDistance` (0.15 m) sideways/back hands the jack from the
    lever to that hand (SelectExit lever, SelectEnter jack), which takes it out of the socket.
    API: `InSocket`, `IsLifted`, `Fraction`, `LiftHeight` (front 94.9 mm, rear 108.6 mm), `CurrentRise`, `Lift()`/`Lower()`
    (context menu), `SetSocketActive()`. Runs before PitCarController (DefaultExecutionOrder).
- `--- SYSTEMS ---/CarPath` empties: Entry (-76,0,6), TurnIn (-12,0,6), Stop (0,0,0), TurnOut (12,0,6), Exit (76,0,6)
  (Entry/Exit moved out from +-60 on 2026-11-26 so cars appear / vanish beyond the footbridges at x +-66; car 2 waits at
  Entry. Drive out 4.11 s, in 4.13 s real; `aiPitLane` 28 -> 33.5 and `pitCostEstimate` 58 -> 63.5 race-s to match).
- Player area (`--- PLAYER ---/PlayArea`): TeleportArea = invisible colliders 2 mm above the floor over our garage
  (x -5.25..5.85 (stops at the cabinets), z -9.9..-4) + our box (x -7..7, z -4..3); 4 starter-asset Teleport Anchors at (+-1.75, 0, +-1.9) facing
  the wheels; invisible boundary walls (Ignore Raycast) at z 3.2 and x +-7.5. XR Origin starts at (1.8,0,-3.8) facing +Z.
- Hierarchy: empty organizers at the origin, `--- SYSTEMS ---`, `--- LIGHTING ---`, `--- PLAYER ---`, `--- ENVIRONMENT ---` (all static), `--- CARS ---`, `--- INTERACTABLES ---`. Keep new objects under the matching organizer and keep organizers at identity transforms.
- Car: `--- CARS ---/F1Car` = `F1Car.prefab` instance, parked at Stop (origin, rotation (0, 90, 0)). The prefab's 4 static
  wheels are removed; its wheels are Wheel_Front/Rear instances in the hub sockets. 4 BoxColliders on `F1_Chassis` (tub,
  both sidepods, nose) + a kinematic Rigidbody (moved by script).
- `Assets/Scripts/PitCarController.cs` on F1Car (all refs wired by the builder):
  - States `Away / Arriving / Stopped / Leaving`; `State` property. Public `SendCarIn()` (from Away) and `ReleaseCar()`
    (from Stopped), both also in the component's context menu. UnityEvents `OnArrived` (parked) and `OnDeparted` (released).
  - Path from the CarPath empties: straights + cubic Hermite S-curves TurnIn->Stop->TurnOut (tangents +X), sampled into an
    arc-length table; yaw follows the tangent. Cruise 22 m/s, constant-decel brake to 0 over 15 m, accelerate over 15 m.
  - Spins `Hub_*` (distance / 0.36 m; sign per hub from its X vs car right), so a socketed wheel spins too.
  - At Exit: car jumps to Entry hidden (renderers off, its 4 wheels hidden too), state Away. `SendCarIn()` destroys those
    wheels and spawns 4 fresh tight ones; wheels lying in the world stay. `startInBox` (default true) starts it Stopped with
    4 tight wheels.
  - Jack lift (Stopped only): pitches about the car's right axis and raises it so JackPoint_Front/Rear rise by each socketed
    jack's `CurrentRise` (cradle stays on the jack point vertically; it slides up to ~4 cm along the car because the arm moves
    on an arc). `IsLifted` = both jacks socketed and > 90%.
  - `ReleaseCar()` refuses (and logs why) unless all 4 corners are Tight, a front wing is on and both jacks are lowered AND
    out of their sockets. `IsSafeToRelease(out shortReason)` = that rule ("FR LOOSE", "RL EMPTY", "WING", "JACKS"); used by
    the light and the button.
  - `autoReleaseOnWheelFitted` now defaults to **false** (option kept): once a stop has started -> rule holds 1 s -> release.
    `WaitingReason` is only set in that mode. `Corners` list.
  - Compound check: when a corner goes Tight (while Stopped, not the arrival spawn) its compound vs the call -> "FL WRONG:
    SOFT"; once all 4 are Tight, different compounds -> "MIXED: SOFT/MEDIUM". At `ReleaseCar()` all four corners are judged
    again, touched or not (`JudgeAllCorners`): releasing on the arrival tyres = 4 x WRONG (OK'd: the light follows the
    rule literally, so it is green as soon as a fresh car parks). `ReportUnsafeRelease(reason)` adds "UNSAFE: FR LOOSE"
    once per stop. `Mistakes` (current state: a corrected corner drops out), `LatestMistake`, `OnMistakesChanged`,
    `WrongCompoundCount` / `HasMixedCompounds` / `HasUnsafeRelease`; logged; cleared on SendCarIn. Mistakes don't block release.
    Jacks stay where they were left when the car goes. Runs before the XR Interaction Manager (DefaultExecutionOrder) so
    socketed wheels don't lag the hubs.
- Release light + button + timer (all wired by the builder):
  - `Assets/Scripts/ReleaseLight.cs` on `PitEquipment/ReleaseLight`: Off while Away/Leaving, Red while Arriving or Stopped and
    not safe, Green while Stopped and safe; swaps Lamp_Red_L/R + Lamp_Green_L/R between F1_Lamp_Off/Red/Green. `State`,
    `Reason` (e.g. "FR LOOSE"), UnityEvent `OnGreen` (beep hook).
  - `Assets/Scripts/ReleaseButton.cs` on `--- INTERACTABLES ---/ReleaseButton/Button`: green mushroom button on a mount on the
    post's -X face, (5.095, 1.1, -1.55), facing the box, "RELEASE" label above. XRSimpleInteractable (select = press), cap
    dips 25 mm, haptic pulse. Stopped + safe -> `ReleaseCar()`; Stopped + unsafe -> UNSAFE penalty, car stays; else nothing.
    `Press()` in the context menu. Not static (the cap moves). Reach: walk/teleport next to the post (box area goes to x 7).
  - `Assets/Scripts/PitStopTimer.cs` on `--- SYSTEMS ---/PitStopTimer`: starts at `OnArrived` (or at play start when the car
    starts in the box), stops at `OnDeparted`. Penalties (serialized): wrong compound +5 s per corner, mixed +10 s, unsafe
    +5 s, damaged wing +8 s, from the car's mistakes at release. `StopResult` (number, time, penalty, total, mistakes), keeps the last 5
    (`Results`, newest first) + `BestClean`; `OnStopFinished`; logs "[PitStop] STOP 3  14.2 s  +5.0  = 19.2 (...)".
  - Screens on our garage's +X wall (inner face x 5.88), both yaw 125 = 35 deg off the wall toward the opening/box:
    `TV_RaceMap` 1.6 x 0.9 centred (5.26, 2.5, -4.96) (moved 6 cm in to clear the garage art's pilaster; both screens
    >= 6 cm from the garage mesh) + `TV_Text` = running timer "mm:ss.0" while stopped, then the result
    for 6 s ("STOP 3  14.2 s  +5.0" / "= 19.2"), "BEST 12.8" underneath; `ResultsPanel` 2.3 x 1.25 centred (5.14, 2.5,
    -8.0) + `Results_Text` (further back than first asked, OK'd, so the TV doesn't hide it from the box): last 5 stops,
    mistakes in red, best marked; `PitWall/TimingStand/PitBoardLast` = "LAST 19.2 s" under the pit board (red if that stop had mistakes;
    "BOX" moved up to y 1.8).
- `Assets/Scripts/PitDebugPanel.cs` on `--- SYSTEMS ---/PitDebugPanel` (dev tool, remove later): pedestal at (-2, 0, -4.4) inside
  the garage opening, plate tilted toward the lane (1.76 m), SEND CAR / RELEASE / FILL RACK (+ spare wing) / CALL: <COMPOUND> /
  EMPTY CART / DAMAGE: ON|OFF / FLAP CALL / DEBRIS (crew tasks practice; keys G / B)
  XRSimpleInteractable buttons (cap dips, haptic pulse) + TMP status "CAR: STOPPED  LIGHT: RED (FR LOOSE)", and the latest
  mistake in red underneath. Its RELEASE is a dev override: no UNSAFE penalty (the car's own release rule still applies). Editor keys: N = send, R = release, F = fill rack, C = cycle call, E = empty cart, D = damage next.
  Rack has BoxColliders for both shelves + cradle rails.
- Verified in Play mode via MCP (2026-10-29): car stops on Stop with 0.000 mm error and yaw exactly 90; all four wheels roll
  forward; min clearance on the way in/out >= 0.24 m (jacks), light post 1.55 m, neighbour cars 2.6 m; socketed wheels stay
  on the hubs at speed (0.00 mm). N key and RELEASE button drive the car; status label updates.
  Teleport raycasts land on our garage/box/anchors only.
- Wheel change verified in Play mode via MCP (2026-10-30), scripted XRDirectInteractors for the wheel hand and the gun hand
  (gun trigger via manual activate input): start = 4 Tight wheels 0.00 mm on the hubs, rack 4/4 (F,F,R,R), gun on its hook.
  Refusals: grab a tight wheel, loosen while not lifted, rear wheel on the FL hub, ReleaseCar with FL loose. Full stop on all
  4 corners (lift -> gun loosen (ring cue shown) -> pull off -> fit rack wheel (0.00-0.10 mm, 0.00 deg) -> gun tighten); panel
  "WAITING: FL EMPTY / FL LOOSE / JACKS"; gun hung back on the hook; jacks lowered + pulled out -> auto-release ~1 s -> exit
  (old wheels hidden) -> SendCarIn: old wheels destroyed, dropped wheels stay, 4 fresh Tight wheels at 0.00 mm; FILL RACK 4/4.
- Jacks verified in Play mode via MCP (2026-10-30) with a scripted XRDirectInteractor as the hand: carrying keeps the jack
  upright (0.00 deg tilt) on the floor with the grip <= 2 mm from the hand, also over the RR anchor disc; pushed from the parked
  spots into the sockets both seat at 0.00 mm; the wrong jack is rejected by the other socket; pulling the front lever down
  ~0.36 m latches Lifted; cradle-to-jack-point vertical gap 0.00 mm in every state (front only: 1.07 deg nose up; rear only:
  1.22 deg nose down; both: +102.5 mm, IsLifted true); a hand can't grab a Lifted jack; ReleaseCar refused while lifted / still
  socketed; fit wheel -> "WAITING: JACKS" -> jacks pulled out by hand -> car leaves, jacks don't move, wheel back on the rack.
  Handle pull-out: lowered + pull back 15 cm -> jack moves to the hand and out of the socket (0 deg heading change); pulling
  down still lifts; lifted + 40 cm sideways stays socketed; pickup with a tilted hand keeps the jack's heading.
- Compounds / tyre flow verified in Play mode via MCP (2026-10-31), scripted XRDirectInteractors: start = rack 4x Medium (the
  call), car on Soft, board "BOX: MEDIUM" in yellow. All 10 wall bays hand over the right wheel (size, stripe material,
  grooved mesh for Inter/Wet, upright, within 6 mm of the top tyre, NutPoint exact). One hand: 12 cm drop, 26.6 cm behind
  0.1 s after a quick 60 cm move, settles; two hands: no drop, no lag. Rack: front wheel refused in a rear slot, seats at
  0.00 mm in a front slot. Cart takes any wheel; EMPTY CART clears it; a wheel carried past other cart slots lands in the
  one it's released at. Stop 1 (FL from the Soft bay, rest from the rack): "FL WRONG: SOFT" + "MIXED: SOFT/MEDIUM", red on
  the panel, release still automatic; SendCarIn clears them; stop 2 (all Medium from the rack): no mistakes. All fits 0.0 mm.
  Spawn limit: 22 extra wall grabs -> 16 loose wheels.
- Release light / button / timer verified in Play mode via MCP (2026-10-31), scripted XRDirectInteractors, 4 stops: start =
  car parked, light GREEN (fresh car is safe), timer running. Stop 1 = RELEASE at once -> 4 x WRONG, +20 s, light OFF while
  leaving/away, presses while leaving/arriving do nothing, RED while arriving. Stop 2: jacks socketed -> RED (JACKS), FR
  loosened -> RED (FR LOOSE); RELEASE x2 -> one "UNSAFE: FR LOOSE", car stays; full Medium change; RED (JACKS) until both
  jacks lowered AND pulled out -> GREEN -> RELEASE: car leaves, timer 14.99 s, +5 = 19.99. Stop 3 (FL Soft): FL WRONG +
  MIXED = +15. Stop 4 (all Medium): clean 14.77 s = BEST. TV, pit board line and results panel matched the timer every
  time; TV falls back to "--:--.-" + BEST after 6 s. Cap dips 25 mm. No console errors (only the known Oculus one).
- Playtest fixes 1 verified in Play mode via MCP (2026-10-31), scripted XRDirectInteractors + overlap queries with the hand
  caster mask: arrival wheels nut 0.0 mm, rack wheels 30.0 mm; loosen/tighten FR + FL: nut travels linearly 0 <-> 30 mm over
  0.4 s while spinning, ends at exactly 30.0 / 0.0 mm and 0.0 deg, NutPoint stays on the nut; trigger released at 0.2 s ->
  back to 30 mm; pulled-off wheel keeps 30 mm, corner Empty. Gun light: lined up = DimAmber, run = Amber 0.40 s, then
  Orange/Off x3 (loosen) or Green/Off x3 (tighten) 0.10 s each, then DimAmber (still lined up) / Off. Jacks (both): volume
  found 42 cm along the T-bar, 22 cm above the grip, 18 cm off the shaft, not 60 cm out; socketed -> only the lever is
  selectable; lever grabbed at the T-bar end lifts (45 cm down) and lowers, pull 25 cm away -> jack in hand; free jack via
  the volume -> jack in hand, follows upright (0.00 deg) on the floor; hover tint on/off. Holster: after a teleport exactly
  (0.22, 0.95, 0.05) from the head in its yaw frame; gun released there -> holstered, GrabZone, 0.0 mm; 1.5 m move + head
  yaw 90 / pitch 10 -> holster yaw 88.7 only, still 0.0 mm; drawn -> Default layer; back on the hook works. Screens: no
  clipping (TV x 4.84..5.76, results x 4.48..5.80, below the fascia).
- Untested by hand (XR Device Simulator or headset): the new handle volume and hover tint with the real near-far
  interactor (tests used overlap queries + manual select), the jack jumping to put its grip under the hand when grabbed at
  the edge of the volume, holster pose/reach and whether the gun ever bumps the body or the controller while walking, gun
  light visibility, nut animation look; screens: readable from FR/box, but from the FL corner the TV covers part of the
  results panel and from the release button the results panel is mostly behind the TV; RELEASE button reach and press
  feel, pit board line readability; real controller feel for carrying a jack and working the lever; gun grip
  pose in the hand and how easy it is to line up the nozzle (6 cm / 25 deg); trigger feel; all haptics; how the nut ring and
  socket hover previews look; one- vs two-hand wheel carry feel (drop 12 cm / smoothing 4 may need tuning); reaching the
  wall bays from the teleport edge; reading the pit board from the box; debug panel button feel and cap dip.
- Front wing verified in Play mode via MCP (2026-10-31), scripted XRDirectInteractors (fresh hand objects per carry):
  start = High wing on the mount 0.0 mm, spare on the stand. DAMAGE NEXT -> car arrives Damaged, board line on while
  Arriving/Stopped, flag cleared; hand refused with the nose down; front jack lifted (1.07 deg nose up) -> two hands on the
  endplates pull it off -> mount Empty, light RED (WING), board line off -> bottom stand slot 0.0 mm -> spare from the top
  slot (two hands) -> mount Fitted High 0.0 mm / 0.00 deg -> RED (JACKS) until the front jack is lowered and pulled out ->
  GREEN -> clean release (6.2 s, +0). Stop 2 released with the damaged wing on -> "DAMAGED WING" +8.0 on the results.
  Car vs wing stand (frame + both wings) over 2 arrivals + 2 departures: min 1.23 m. FillSpare refills the top slot.
  Thuds logged at the mount and the stand slot. No console errors (only the known Oculus one).
- Untested by hand: wing carry feel with one/two real hands (15 cm sag, smoothing 3), reaching the bottom stand slot
  (0.38 m, bending down), hover tint on the wing, whether the wing ever clips the front jack handle or the nose while
  being fitted, readability of the "FRONT WING" pit board line.
- Interaction layers: 1 = "Wheel", 2 = "Jack", 3 = "Gun" (gun hook socket + hip holster), 4 = "Wing" (wing mount + stand), 5 = "RearWing" (rear mounts + setup stand), 6 = "Wrench" (flap wrench holder). The starter rig's hands use
  Default and teleport uses Teleport (31).
- Rig: starter-assets `XR Origin (XR Rig)`. Left stick = continuous move, right stick = teleport / snap turn. Continuous move stays on for the left controller (not yet tested in a headset).
- `com.unity.xr.oculus` was removed (2026-12-01): its input layouts claimed the Quest 3 Touch Plus controllers over
  Link as `OculusHMD` devices (no controller pose/buttons -> no hands, nothing interactable). OpenXR only; don't re-add it.
- Course template assets removed (2026-12-09, before making the repo public): `Assets/Challenges` is gone and `Assets/_Course Library`
  keeps only `_Prefabs/VR/TunnelingVignette/` (used by the starter-asset vignette) + `Licenses.txt`. Build Settings lists only `PitStop_Greybox`.
- **PC VR (2026-11-26, roadmap prompt 3; main target)**:
  - `Assets/Editor/PCSettings.cs` (Tools > Pit Stop > Apply PC Settings, run by the PC build): Windows Standalone x64,
    Mono (no Windows IL2CPP module needed, fast builds), Direct3D 11 only, linear, static batching, windowed 1280x720
    mirror, run in background; OpenXR loader for Standalone, Single Pass Instanced, profiles Oculus Touch + Meta Quest
    Touch Plus + Valve Index + HP Reverb G2. `Assets/Settings/URP_PC.asset` + `URP_PC_Renderer` (SSAO feature, intensity
    1.2, radius 0.12) on the Standalone quality level (Ultra; the Editor switches to it): MSAA 4x, HDR, scale 1.0, soft
    main light shadows, 2 cascades, 40 m, 2048. Apply Quest Settings switches the Editor back to Medium / URP_Quest.
  - `Assets/Editor/BuildPlatform.cs`: the active build target decides PC vs Quest; the builder leaves a
    `--- SYSTEMS ---/BuiltFor_PC|Quest` marker. Per platform: far bays (Quest only), shadow receive trims (Quest only),
    lightmaps 20 texels/m in 2048 atlases on PC (10 / 1024 Quest), reflection probes 256 (128), rain ~600 streaks (195),
    post-processing (PC only: global Volume `--- LIGHTING ---/PostProcess` with `Assets/Settings/PC_PostProcess.asset`:
    Neutral tonemapping, bloom threshold 1.1 / intensity 0.35, contrast +8, saturation +6; camera post-processing on).
    No motion blur / DoF / vignette / chromatic aberration / grain.
  - Builds: **Tools > Pit Stop > Build PC** -> `Builds/PC/PitStopVR.exe` (release) + `Builds/PC/BuildReport.txt`;
    Build Quest APK as before. Each build rebuilds + bakes the scene first (synchronous) if its marker is for the
    other platform. ProgressCapture renders post-processing when the scene has the Volume.
  - `Assets/Scripts/XRRefreshRate.cs` on SYSTEMS: Time.fixedDeltaTime = 1 / the headset's refresh rate (Link decides:
    72/80/90), 1/90 until the XR display reports it (was the 0.02 s default). Nothing else assumed 72 Hz.
  - `ArtSource/build_environment.py` has `QUALITY = "PC"` (bevelled walls, 9 fence cables, crowd with legs) / "QUEST"
    (the 2026-11-01 trim). **Not re-exported yet** (no Blender on the laptop): run it once with Blender to get the PC
    detail; the builder already uses the near grandstand bays everywhere on PC.
  - Menu button: still the left controller Menu (+ Esc); over Link the left Menu button reaches apps (the right Oculus
    button is the reserved one). Untested in a headset (laptop has none).
  - Perf (PerfProbe, one eye): see `Docs/PERFORMANCE.md` "PC VR".
- Quest build (fallback; details + numbers in `Docs/PERFORMANCE.md`):
  - Build: **Tools > Pit Stop > Build Quest APK** (`Assets/Editor/BuildScript.cs`; batch:
    `-executeMethod BuildScript.BuildQuestApk`) -> development `Builds/PitStopVR.apk` + `Builds/BuildReport.txt`
    (`Builds/`, `*.apk`, `/.utmp/` git-ignored). Active platform is now **Android**. First build 4 min, then ~15 s.
  - `Assets/Editor/QuestSettings.cs` (Tools > Pit Stop > Apply Quest Settings, run by the build): app "Pit Stop VR" /
    `com.TylerSeitz.PitStopVR` / company Tyler Seitz (OK'd), IL2CPP ARM64, min API 32, Vulkan only, ASTC, static batching,
    Game Activity entry point, OpenXR latency "prioritize input polling", only the pit stop scene enabled, and
    `Assets/Settings/URP_Quest.asset` (+ `URP_Quest_Renderer`) on the Android quality level (Medium): MSAA 4x, HDR off,
    scale 1.0, no depth/opaque texture, main light shadows 15 m / 1 cascade / 1024 / hard, mixed lighting on, additional lights off,
    intermediate texture Auto, SRP Batcher on. Editor Play mode uses it too (Medium is the editor's level).
  - OpenXR: OpenXR loader only (Oculus loader off), Meta Quest feature + Oculus Touch profile, targets incl. Quest 3,
    Single Pass Instanced, optimize buffer discards on (set by Meta's build validation). 72 Hz = runtime default.
  - The build selects the Android build target group first: OpenXR's Meta Quest validation otherwise throws a
    NullReferenceException (it reads the *selected* group).
  - Builder perf steps: `TrimShadows` (flat/TMP/floors/debug panel/anchors/small props don't cast; far scenery doesn't
    receive), `StaticMeshCombiner` merges (above), sun hard shadows, ResultsPanel static.
  - **Measurement correction (2026-11-01):** all editor numbers before 2026-11-01 were counted twice (the measuring
    camera was enabled and also rendered manually). Measure with the camera **disabled** + one `Render()` per frame.
  - Numbers after the bake (editor, one eye 1832x1920, 90 deg, fixed method), batches / triangles: player_start
    80 / 72k (before 95), overview 143 / 96k (134), mid-stop 94 / 76k (117), garage 93 / 50k (115); SetPass 12-14;
    shadow casters 26 at the box. All under target (150 batches, 100 SetPass, 150k tris). Occlusion culling not added
    (not needed, CPU cost). APK 77.7 MB (was 68.1: lightmapped shader variants, Read/Write meshes, lightmap, probes),
    0 errors (6 warnings = MCP plugin connection messages during the build).
  - Verified (2026-11-01, Play mode via MCP): car out + in parks at 0.00 / yaw 90, light GREEN; pit board updates
    (CycleCall); realtime car shadow on the baked lane (feature shot). Untested: everything on the headset (FPS,
    CPU/GPU level, frame time) - see "How to test on the headset" in `Docs/PERFORMANCE.md`; how the bake looks in the
    headset (a soft blotch on the garage +X wall behind the results screen is a lightmap/denoise artifact).
- Options menu + settings (all wired by the builder; menu built by `Assets/Editor/OptionsMenuBuilder.cs`):
  - `Assets/Scripts/GameSettings.cs`: every setting as a static property, saved in PlayerPrefs ("PitStop.<name>"),
    `Changed(name)` event ("All" after `ResetAll()`). Defaults = old behaviour. Derived: `HolsterHeight` (0.95 m, or
    54% of a calibrated `PlayerHeight`, + offset), `GunEngageDistance/Angle` (assist Off 4.5 cm/19 deg, Normal 6/25 =
    old, Easy 12/45; OK'd).
  - Appliers subscribe: `RigSettings` (XR Origin: per-hand `ControllerInputActionManager` smoothMotion/smoothTurn =
    dominant hand turns+teleports, other hand moves, move off = both teleport; snap angle, smooth turn speed, move speed
    x0.6/1/1.5 of 2.5 m/s; vignette = starter-asset `TunnelingVignette.prefab` under the camera (not in the rig, added
    from the Starter Assets sample, no package), Off/Low 0.8/High 0.55 aperture, providers move + smooth turn; seated =
    camera offset + `SeatedOffset` enforced in LateUpdate; haptics = `HapticImpulsePlayer.amplitudeMultiplier` on both
    controllers), `AudioSettingsApplier` (on PitAudio: exposed mixer params MasterVolume/SFXVolume/CarVolume/
    AmbienceVolume = group's own level + 20 log10(%), 0% = -80 dB; `PitAudioSetup.EnsureExposedVolumes()` exposes them),
    `HipHolster` (side mirrors the offset, a holstered gun moves with the socket; height), `WheelGun` (engage
    distance/angle), `WorldSettings` (`--- SYSTEMS ---/WorldSettings`: debug panel on/off; Garage lights 50-150% =
    runtime copies of `ENV_Palette_Garage` / `ENV_Glow_Garage` (our garage only, made by F1CarSetup) scaled + baked
    probes inside the garage bounds scaled from an unscaled copy of `LightmapSettings.lightProbes` (re-cached when the
    probe data changes; the lighting asset is never modified); Brightness 80-120% = sun + ambient intensity, realtime
    parts only).
  - `Assets/Scripts/OptionsMenu.cs` on `--- SYSTEMS ---/OptionsMenu` (+ `EventSystem` with XRUIInputModule):
    left controller Menu button (own InputAction `<XRController>{LeftHand}/{MenuButton}`, + Esc) toggles; opens 0.8 m
    in front of the head, 0.1 m below eye height, facing the player, stays put. Open = Time.timeScale 0,
    AudioListener.pause, both locomotion action maps off (`RigSettings.SetLocomotionPaused`), backdrop on. Canvas
    0.9 x 0.6 m (TrackedDeviceGraphicRaycaster), tabs AUDIO / COMFORT / BODY / GAMEPLAY / DISPLAY, rows from
    `Assets/Scripts/OptionsLayout.cs` (slider / < value > stepper / ON-OFF toggle / button), bound by name to the
    GameSettings property. Test click (SFX group, `ignoreListenerPause`) on releasing the Master/SFX slider and on
    every button. Reset needs a second press within 4 s. Calibrate height = eye height / 0.93.
  - Verified in Play mode via MCP (2026-11-01): open/close pauses + resumes (timer 9.068 s frozen over 1 s real; car
    leaving moved 0.0 mm while open, 3.8 m in 0.3 s after); each control drives its system (SFX 50% = -6.02 dB, Car 0% =
    -80, Master 25% = -12.04; snap 90; smooth turn 120; move FAST 3.75; vignette HIGH on; dominant LEFT = right stick
    moves; move OFF = both teleport; holster LEFT -10 cm with the gun holstered: holster + gun at (-0.22, 0.85, 0.05)
    from the head, still holstered; seated +0.40 m; calibrate; gun EASY 0.12 m / 45 deg; haptics 50% / off = x0.5 / x0;
    debug panel hidden; garage lights 150% = material x1.5 + 64 garage probes x1.5; brightness 120% = sun/ambient 1.2);
    values survive a play-mode restart; reset restores every default; the near-far ray hits CLOSE; poke (1 mm/frame)
    flips toggles, also while paused. No new console errors.
  - Untested by hand: Menu button on the real controller, panel distance/height and readability in the headset, ray
    and poke feel, slider dragging with the ray, the vignette look, seated mode with a real seated player, calibrate
    with a real height, snap/smooth turn and dominant-hand swap with real sticks, haptic strength feel, audio levels.
- Progress screenshots: `Assets/Editor/ProgressCapture.cs` (see the rule above), views `overview`, `topdown`, `player_start`,
  `car_closeup`, `garage`, `jacks`, `wheel_gun`, `pit_wall`, `screens`, `pit_console`; log in `Docs/Progress/PROGRESS.md`.
- Sound (all wired by the builder; clips logged in ASSETS.md):
  - Clips in `Assets/Audio/SFX/` and `Assets/Audio/Ambience/`: Kenney Impact + Interface Sounds (CC0), OpenGameArt crowd
    (starninjas, CC0), and generated ones (`ArtSource/Audio/generate_sfx.py`, numpy + wave, seeded: gun whine loop + brrap,
    limiter engine loop, jack rattle loop, distant track loop).
  - `Assets/Audio/PitStop.mixer`: Master > SFX, Car, Ambience (Voice later); every AudioSource routed. Made by
    `Assets/Editor/PitAudioSetup.cs` through the editor's internal AudioMixerController (no public API); it also sets
    Quest import settings (Vorbis q0.6; short SFX Decompress On Load, `_loop` clips Compressed In Memory, ambience Streaming;
    3D sounds Force To Mono) - menu Tools > Pit Stop > Apply Audio Import Settings, also run by the builder.
  - `Assets/Scripts/PitAudio.cs` on `--- SYSTEMS ---/PitAudio` (only listens to existing events): gun whine loop on
    OnGunStart/Stop + brrap on OnNutDone (pitch 1.08 tightening / 0.94 loosening, from the corner at the nozzle); jack
    OnLifted / OnLowered clunks, tick when a jack socket selects, rattle loop while a hand rolls a jack (volume by speed);
    ReleaseLight.OnGreen beep; RELEASE button click + buzzer when the car records an UNSAFE; limiter engine on the car
    while Arriving/Leaving (Perlin wobble; leaving = louder, pitch 1 -> 1.9 over 1.5 s; Doppler 0.3), off while Stopped;
    2D chime on PitStopTimer.OnStopFinished (TV). `PitAudio.LogTriggers` logs every trigger (used by tests).
  - `Assets/Scripts/WheelAudio.cs` on the wheel prefabs: thud when a socket takes the wheel after a hand had it (spawned
    wheels stay silent), rubber bump on hard hits of a loose wheel only (>= 1.2 m/s, every 0.15 s max).
  - Ambience under `PitAudio`: track bed 2D (0.25), crowd at the grandstand (0, 3, 30), spatialBlend 0.6, low-pass 1.8 kHz,
    0.3 (the OGA clip is a shouting crowd; swap it if it sounds wrong in the headset).
  - Verified in Play mode via MCP (2026-10-31): a full stop with scripted hands logged each trigger once at the right object
    (engine start/stop x2 loops, jack ticks/clunks x2, gun 8 loosen/tighten brraps with the right pitch, 8 hub/cart thuds,
    click/buzzer, beep, rattle start/stop per jack, 1 bump from a dropped wheel, chime); nothing retriggers per frame; no
    console errors. Not heard by ear yet (levels, the generated sounds, the crowd clip).
- Environment art verified (2026-10-31, editor + Play mode via MCP): no console errors (only the known Oculus one);
  teleport raycasts land only on our area (x -7..7, z -9.9..3); car out + in: closest environment piece pit wall
  collider 1.95 m, neighbour LOD car 2.50 m, garage 4.51 m, rack 1.42 m (jacks 0.39 m, as before); screens/props/sockets
  vs the garage mesh: no overlap. Stats after the trim (old method, counted twice; real = half): player_start
  190 batches / 144k tris, overview 268 / 200k, garage 230 / 141k. The player_start view faces +Z, so it shows the stand and
  grandstand but not the garage (that's in `garage` + feature shots). Not checked on the headset.
- Next: Tyler: headset playtest of a full race + perf check with OVR Metrics (APK); record the voice lines in
  `Docs/VoiceLines.md`; then tune `aiStationary` / `boxWarningLaps` to real stop times.
- Final art (Blender-script generated, see ASSETS.md) is in `Assets/Models/F1Car/` and `Assets/Models/PitProps/`;
  `Assets/Editor/F1CarSetup.cs` (Tools > Pit Stop > Set Up F1 Car) makes materials + `Assets/Prefabs/F1Car.prefab`.
  The car, one front wheel, the low front wing and all pit props are placed by the builder (see Props above). All models: 1 unit = 1 m, forward = +Z.
  - Chassis empties: `Hub_FL/FR/RL/RR` (wheel sockets), `Mount_FrontWing`, `Mount_RearWing`, `JackPoint_Front`, `JackPoint_Rear`.
  - Wheels: `F1_Wheel_Front/Rear` (slick) and `_Grooved` (inter/wet); pivot = wheel centre. Compound = swap the
    `F1_TyreCompound` slot to `F1_Tyre_Soft/Medium/Hard/Inter/Wet` (in `Assets/Models/F1Car/Materials/`).
  - Front wings: `F1_FrontWing_High/Low/Damaged`, pivot = `Mount_FrontWing` (prefabs: see Front wing above).
  - `WheelGun`: origin = pistol grip; empties `Attach_FrontGrip`, `Nozzle_Tip`.
  - `FrontJack`/`RearJack`: origin = cradle contact (matches `JackPoint_*`); child `Arm` pivots at the axle,
    lifted = local X +15 deg (front) / -15 deg (rear, mirrored arm); empties `Arm/Handle_Grip` (misplaced in the FBX, see
    Jacks above; fix in the Blender script some time), `Arm/Cradle`.
  - `TireRack`: empties `Slot_Bottom_0..3`, `Slot_Top_0..3` (wheel centres).
  - `ReleaseLight`: lamps `Lamp_Red_L/R`, `Lamp_Green_L/R` use `F1_Lamp_Off`; swap to `F1_Lamp_Red/Green` to light them.
  - Tyre storage plan: `TireWall` (garage back wall, 5 compound bays, infinite supply: grabbing at an empty
    `Grab_<Soft|Medium|Hard|Inter|Wet>_<Front|Rear>` spawns a wheel) -> carry to `TireRack` (ready rack by the box,
    top shelf = car 1, bottom = car 2) -> fit to car -> removed wheels go in `UsedTireCart` (`UsedSlot_0..3`).
