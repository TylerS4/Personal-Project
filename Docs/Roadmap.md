# Pit Stop VR – Roadmap and open items

Last updated 2026-11-26. Covers everything planned in the planning chat that isn't built yet.
Checked against the project on 2026-11-26: no session has run since the Nov 15 game loop, so every item
below is still open. Tick items off as they're finished (Claude Code sessions should tick theirs).

Companion docs in this project:
- **Prompts.md** (claude.ai project: PitStopVR_Prompts.md): the full Claude Code prompt for every numbered item.
- **PitWallPlan.md** (claude.ai project: PitStopVR_PitWallPlan.md): the design for Pit Wall mode (option D).
In the Unity project all three live in `Docs/` (Roadmap.md, Prompts.md, PitWallPlan.md).

## Where the project stands (as of 2026-11-16)

Built and committed: F1 car and all pit props (Blender scripts), full pit-lane layout, car drive in/out,
jacks, 4-corner wheel change with the wheel gun, tyre compounds, tyre wall / rack / cart, two-hand carry,
release light, stop timer and penalties, nut feedback + gun status light, hip holster, front wing change,
sound, Quest build and performance pass, environment art, lighting bake, options menu (audio, comfort,
body, display, gameplay), and the whole game loop (race sim, map TV, standings, engineer calls, voice
placeholders, weather, second car + double-stack, start/end flow, scoring).

Not yet tested in a headset: front wing change, options menu, and a full race (everything after Oct 31).

New art already in the Unity project (imported, .meta files exist) but not yet placed or checked in Unity:
- Remodelled wheels, wheel nut and wheel gun.
- Car detail (driver, steering wheel, sidepods, bargeboards, brakes) and per-driver helmets.
- Refreshed jacks, tyre rack, used-tyre cart, release light, tyre wall.
- Gameplay props: pit console (BOX x2 + ASK), rear wing stand, flap wrench, debris, used-tyre bay,
  safety car, strategy screen stand, briefing board, wrist display.
- Scenery: pit building upper floor, footbridge, hills/trees/skyline backdrop, crew/engineer/marshal
  figures, air boom, tool chest, telemetry desk, nose rack, tyre blanket cart, helmet shelf, start gantry,
  signs, tyre barrier, marshal post, camera tower, flags, floodlights, sponsor boards, podium, trophy.
All Blender sources are in `ArtSource/` (build_f1_car.py, build_environment.py, build_props.py).

## Checklist, in recommended order

### 1. Art hookup and PC VR (do first)
- [x] **Gun and wheel refit** (prompt 1): colliders, hook and holster poses for the new gun; nut cue on the new wheels.
- [x] **Place the scenery** (prompt 2): imports all new art, places the scenery, checks the refreshed props.
      Large session: split after step 4 if it runs long.
- [x] **PC VR switch** (prompt 3; PC art detail still needs one Blender run of build_environment.py): Windows/OpenXR over Quest Link, PC graphics profile, art detail back,
      PC re-bake. Keep the Quest build as a fallback.

### 2. Playtest (you, in the headset)
- [x] Full race over Link, plus the front wing and options menu (2026-12-02, plus two outside testers). Use the checklist at the end of this doc.
- [x] Fix-and-tune session from your notes (Playtest fixes 2 on 12/2 and grab anywhere on 12/4) (prompt written after the playtest). Main things to judge: box
      warning time vs. carrying 4 tyres, your real stop times vs. the AI's, gun alignment tolerance.

### 3. Additions (each is one session; order is flexible)
Low effort:
- [x] **Pit lane life** (prompt 4, Opus): neighbour teams pit into their boxes, traffic on the main straight.
- [x] **Effects** (prompt 5): gun sparks, launch smoke, rain spray, brake glow.
- [x] **Difficulty levels** (prompt 6): Easy / Normal / Hard. Run before limited tyre sets.
- [x] **Per-stop breakdown** (prompt 7): where the time went in each stop.
Medium effort:
- [x] **Rear wing setup** (prompt 8): pre-race wing choice.
- [x] **Safety car** (prompt 9, Opus). If you build Pit Wall mode, do its stage 2 first and reuse that console.
- [x] **More crew tasks** (prompt 10, Opus): flap adjust, sidepod debris, used-tyre clearing.
- [x] **Limited tyre sets** (prompt 11). Run before Pit Wall stage 1.

### 4. Pit Wall mode (option D, optional)
- [ ] Stage 1: sim rules (two-compound rule, traffic, punctures, rival strategies) and the plan solver.
- [ ] Stage 2: player-called stops, pit console wired (BOX per car, ASK).
- [ ] Stage 3: strategy screen and wrist display.
- [ ] Stage 4: briefing board and post-race review (two grades).
- [ ] Stage 5: driver radio and events.
- [ ] Stage 6: strategy school and balance.
Stage prompts not written yet; ask for them in a planning chat. Stages 1-3 alone give a playable mode.

### 5. Finish
- [ ] **Tutorial / first-stop guidance** (prompt not written yet). Most important missing piece for a demo.
      Option: use the Challenge-mode idea below as the tutorial.
- [ ] **Record the voice lines** in `Docs/VoiceLines.md` (42+, more if prompts 8-11 add lines) into
      `ArtSource/Voice/`, then use the import menu. Do this after the last prompt that adds lines.
- [ ] **Release cleanup**: hide dev tools, credits panel built from `ASSETS.md`, final PC build.
- [ ] **Class deliverables**: report / video / presentation using `Docs/Progress/` screenshots.

## Open decisions
- Is PC VR approved for the final demo (as it was for the midterm)? If the grader needs a standalone
  build, the Quest fallback must stay working.
- Pit Wall mode at Normal length for the class demo; Grand Prix (12 min) only for yourself.
- Wrist display in Race Day mode too? (Suggested: yes.)
- Second BOX console by the tyre wall? (Suggested: no, the walk is the cost of a late decision.)

## Future ideas (not planned)
- **Challenge mode** (option C): twelve 2-3 minute levels with order cards and star ratings; the first
  three levels double as the tutorial. Good for classmates trying the headset.
- **Season** (option B): five-round championship with an upgrade shop between rounds. Too long for a
  class demo; after the class.
- Three-race championship / second circuit. Animated pit crews (not recommended).

## Notes for every Claude Code session
- Start each prompt in a fresh session (`/clear`). Sonnet unless the prompt says Opus.
- Every prompt ends with progress screenshots, a PROGRESS.md entry, a CLAUDE.md status update and a commit.
- All online assets must be CC0 and logged in `ASSETS.md`.
- Art changes are made in the Blender scripts in a planning chat, not in Unity.

## Headset playtest checklist
Play 3-4 full stops / one full race. For each line, note anything that feels off.

| Area | What to check |
|---|---|
| Comfort | Teleport, joystick move, snap turn, any discomfort when cars pull in |
| Jacks | Carrying one, how easily it snaps in, lever travel |
| Wheel gun | Grip angle, lining up with the nut (too strict / too loose), haptics, holster reach |
| Wheels | One-hand vs two-hand carry, snapping onto a hub, reaching the rack |
| Front wing | Removing the damaged one, fitting the spare |
| Layout | Walking distances, anything in the way, rack and tyre wall reach |
| Readability | TV map, standings, pit board, results, release light, from where you stand |
| Race | Enough warning to prep tyres? Rain readable? Double-stack clear? Session length |
| Options | Every tab works over Link, the Menu button opens it |
