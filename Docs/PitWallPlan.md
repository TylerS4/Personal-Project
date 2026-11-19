# Pit Wall mode – design and build plan

Written 2026-11-16. Extends `Docs/GameLoopPlan.md` (the current race loop, called "Race Day" here).
Status: plan only, nothing built.

## 1. The idea in one paragraph

In Race Day the engineer decides when each car stops and the player carries it out. In Pit Wall the player
is the strategist as well: they read tyre wear, gaps and a rain radar, decide when each of their two cars
stops and what goes on it, and then do the stop with their own hands. The physical work is the same frozen
pit-stop mechanics. What changes is who makes the call, what information the player gets, and how the game
tells them afterwards whether the call was right.

Design rule: **strategy is expressed with hands, not menus.** The player commits to a plan by carrying tyres
to the rack and pressing a physical BOX button. There is no strategy menu.

## 2. How it fits with what exists

Pit Wall is not a separate game mode with its own code path. It is the top two settings of one new option,
**Engineer**, chosen on the start panel:

| Engineer setting | Who calls the stops | Advice | For |
|---|---|---|---|
| **Calls the race** (today's Race Day) | Engineer | Tells you what to prepare | First-time players, class demo |
| **Advises** | Player | Engineer suggests a lap and compound; a suggestion lights the BOX button | Learning strategy |
| **On request** | Player | Silent unless you press ASK | Full Pit Wall |

This keeps Race Day intact for demos and lets a player move up one step at a time.

## 3. Session flow

1. **Start panel**: race length, Engineer setting, difficulty (if built).
2. **Briefing board** (garage, world-space): circuit, laps, forecast for the race as a simple timeline,
   tyre allocation, grid positions. The player picks each car's start compound here with a stepper
   (the cars are on the grid, so this one choice can't be physical). Rear wing setup happens here too if
   that feature is built.
3. **Lights out.** Race runs.
4. **Race** (section 5).
5. **Chequered flag, then the review** (section 8): result, a strategy grade and a crew grade, and the one
   call that cost the most.

### Race length for this mode

Today a Normal race lap takes 25 real seconds, which is too short to think in. Pit Wall adds a third length:

| Length | Laps | Real seconds per lap | Tyre life scale | Session |
|---|---|---|---|---|
| Short | 8 | 22 | 1.0 | 4-5 min |
| Normal | 12 | 25 | 1.0 | 7-8 min |
| **Grand Prix** (new, default for Pit Wall) | 18 | 30 | 1.5 | about 12 min |

Tyre life scales with the lap count so a Grand Prix still has 2-3 stops per car. More laps between stops
means more time to read the race and prepare.

## 4. What the player decides

| Decision | How the player makes it | What makes it interesting |
|---|---|---|
| When to stop each car | Press that car's BOX button | Undercut a rival, cover one, or run long |
| Which compound | Whatever tyres they fit | Pace against life, and the allocation left |
| When to switch for rain | Same two actions | The radar is uncertain; early is slow, late is very slow |
| Both cars together or split | Press both, or one now and one next lap | Double-stack costs the second car time; splitting costs it a slow lap |
| Fix a damaged wing now or later | Fit the spare or not | 8 seconds of work now against 1.5 s per lap |
| Take a cheap stop under the safety car | BOX during the safety car | Free time if the tyres are old, wasted set if they're new |
| What to stage on the rack | Carrying tyres early | The rack holds two sets; staged tyres are a visible commitment |

### Rules that give strategy teeth

- **Two-compound rule**: in a dry race each car must use two different dry compounds, so a no-stop race is
  never possible. Breaking it costs a 20 race-second penalty at the flag.
- **Limited allocation** (from the tyre-allocation feature): a fixed number of sets per race.
- **Traffic**: a car within 1.0 s behind another loses 0.4 s per lap unless it is at least 1.0 s per lap
  faster. This makes rejoin position matter, which is what makes undercuts and overcuts real.
- **The cliff**: tyres past their life lose time fast (already in the sim).

## 5. Minute to minute

A typical Grand Prix lap from the player's side:

1. Glance at the strategy screen or the wrist display: both cars' tyre bars, gaps, the radar.
2. Decide what the next stop for each car probably is. Carry that set to the rack now.
3. Watch for a trigger: a rival behind pits (undercut threat), rain moves closer, a tyre bar turns red,
   the driver complains on the radio.
4. Press BOX. The pit board shows a countdown to the car's arrival.
5. Do the stop. The race runs at 0.2x while the car is in the box, as today.
6. Release, clear used tyres, look at where the car rejoined, and start again for the other car.

### The BOX button

- One button per car on the pit console by the rack.
- Pressed: the car stops the next time it reaches pit entry. If it is less than 12 real seconds from pit
  entry, the stop is scheduled for the following lap, and the pit board says so.
- Pressed again: cancels, until the car is 8 real seconds from pit entry. After that it is committed.
- Lit states: dark (idle), slow pulse (engineer suggests it, in Advises), solid (scheduled), flashing
  (committed, car in the lane).
- An **ASK** button on the console (On request setting) plays the engineer's current advice for both cars.

There is no prompt for the compound. The car leaves on whatever is fitted, and the sim uses that.

## 6. Information design

Everything must be readable in a headset at 3-4 m, in a glance, by someone holding a wheel.
Rule of thumb: bars and colours first, at most six numbers per car, no text smaller than 6 cm tall.

### Strategy screen (new, by the pit console, angled to the box)

Two columns, one per car, plus a weather strip along the bottom.

Per car:
- Position, and gap to the car ahead and behind (two numbers).
- Tyre: compound colour, a life bar (green, yellow, red, flashing past the cliff), "laps left" as a number.
- **"Box now, rejoin P7"**: the position the car would come out in with a typical stop. This single line
  is what makes undercut decisions possible without maths.
- Rival alert line: "HOLT: car behind pitted" or "VEGA: clear air if you box".
- Wing state icon if damaged.

Weather strip:
- Wetness now, and a radar timeline for the next 6 laps drawn as a band. The band is wide when the
  forecast is unsure and narrows as the rain gets close.
- The crossover marks: where slicks, inters and wets are each the right tyre.

### Wrist display (new)

A small panel on the left forearm, visible when the player turns their wrist toward their face, including
while carrying a wheel in two hands. It shows only: each car's tyre bar and laps left, each car's BOX
countdown if scheduled, and the next two laps of radar. It cannot press anything. Pressing BOX means
walking to the console, on purpose: the walk is part of the cost of a late decision.

### Existing screens

- **Standings tower**: add each rival's compound and tyre age (already there), and a small arrow when a
  car has just pitted.
- **TV map**: unchanged.
- **Pit board** (on the pit wall): BOX countdowns, and in "Calls the race" the engineer's calls as today.

### Sound

- Driver radio is information, not decoration: "Rears are going", "It's spitting at turn six", "Car behind
  just boxed". Each line maps to a real sim state.
- A soft chime when a tyre bar changes colour, and a distinct one when the radar band reaches the crossover.

## 7. The engineer as advisor

The existing `EngineerBrain` already computes when a stop pays. In this mode it stops acting on that and
speaks instead:

- **Advises**: when it would have called a stop, it says so ("I'd box Vega this lap for mediums") and the
  BOX button pulses. The player can follow, wait, or ignore. Its advice is good but not perfect: it uses
  the same forecast the player sees, so it is wrong when the forecast is wrong.
- **On request**: silent unless ASK is pressed. Driver radio lines still play.
- In both, it always warns about hard failures: a tyre past the cliff, the two-compound rule unmet with
  three laps left, a puncture.

New events that create decisions:
- **Slow puncture** (rare): the car loses 4 s per lap and must stop within a lap or two.
- **Safety car** (from that feature): half-price stops for a short window.
- **Rival strategy**: AI teams commit to visibly different plans (one-stoppers on hards, aggressive
  two-stoppers) so there is something to react to.

## 8. Feedback: the post-race review

Players can only learn strategy if the game shows what the right call was. After the flag:

- **Timeline per car**: a bar of stints in compound colours with the stop laps marked, and under it a
  second bar showing the best plan found for that same race.
- **How "best" is found**: the sim is seeded and runs headless, so after the race it replays the same
  race with other stop laps and compounds for the player's cars (using the player's own average stop
  time) and keeps the best result. It is a search over a few hundred replays, run in the background
  during the chequered-flag sequence.
- **Two grades, A to D**:
  - Strategy: how close the player's plan finished to the best plan, with stop times held equal.
  - Crew: the player's real stop times and mistakes against the typical-crew benchmark.
  Two grades tell the player which skill cost them the result.
- **The one line that matters**: the single decision with the biggest cost, in plain words.
  "Car 2 stayed on slicks two laps into the rain: 31 seconds lost."

## 9. Difficulty and onboarding

- The three Engineer settings are the learning ramp (section 2).
- **Strategy school**: one guided 6-lap race in the Advises setting, with the engineer explaining one
  idea at a time through the radio and pit board: tyre bars, the BOX button, the rejoin line, the radar.
- Difficulty levels (if built) scale the forecast's accuracy, the AI teams' sharpness and the allocation.

## 10. Balance targets

Measured headless with strategist bots (naive: pits when the bar is red; follower: does what the
advisor says; solver: the best plan) crossed with the existing fast, typical and slow crews:

- Typical crew: naive finishes around P6-P7, follower P4-P5, solver P2-P3.
- A fast crew with naive strategy and a typical crew with solver strategy finish about level. Both skills
  have to matter equally.
- The right rain call is worth 4-6 positions. A wrong one must never be recoverable by fast stops alone.
- Following the advisor blindly should lose to thinking about half the time in changeable weather.

## 11. Build plan

Each stage is one Claude Code session, verified and committed before the next. Stages 1-3 make a
playable Pit Wall mode. Stages 4-6 make it teach and feel fair.

| # | Stage | What gets built | Done when |
|---|---|---|---|
| 1 | Sim rules and solver | Grand Prix length, two-compound rule, traffic model, puncture, rival strategy profiles, forecast uncertainty band, headless plan search (`StrategySolver`) and a report | Report shows naive, follower and solver results over 30 seeds, in the target ranges |
| 2 | Player-called stops | Engineer setting on the start panel, pit console placed and wired (BOX per car, ASK, lit states, schedule, cancel, commit), pit board countdowns, advisor radio lines | A full race can be run with no engineer calls, using only the buttons |
| 3 | Strategy screen and wrist display | Both displays, rejoin projection, rival alerts, radar band, chimes | Every decision in section 4 can be made from the screen alone; readable at 4 m in screenshots |
| 4 | Briefing and review | Briefing board with start compounds, post-race timeline, the two grades, the biggest-cost line | Review matches the solver's numbers for scripted races |
| 5 | Driver radio and events | Sim-driven driver lines, slow puncture, safety-car hook, hard-failure warnings | Each line plays only when its sim condition is true |
| 6 | Strategy school and balance | The guided race, strategist bots through the real mechanics, tuning | Balance table in this doc filled in; a new player can finish the school race |

Depends on, or replaces parts of, the earlier prompts:
- **Safety car** prompt: its pit console and BOX buttons are the same ones as stage 2. Build stage 2
  first and have the safety-car session reuse them.
- **Limited tyre sets** prompt: run before stage 1, or fold its allocation into stage 1.
- **Difficulty** prompt: its Easy, Normal and Hard stay, and the Engineer setting is separate from them.
- Model: `PitConsole.fbx` already exists in `Assets/Models/PitProps/` (Button_Car1, Button_Car2).
  An ASK button and the strategy screen stand still need models or primitives.

## 12. Risks

| Risk | Mitigation |
|---|---|
| Too much to track while doing physical work | The three Engineer settings, the wrist display, and the single "rejoin P7" line that replaces the maths |
| Decision time is too short | Grand Prix length, 30 s laps, staging tyres ahead on the rack |
| Hard to balance by hand | The solver and strategist bots measure it; targets in section 10 |
| Player can't tell why they lost | The review with two grades and the biggest-cost line |
| Scope | Stages 1-3 are a complete mode; 4-6 can be cut |
| The advisor makes the player's choice pointless | It shares the player's uncertain forecast, so it is wrong when the forecast is |

## 13. Open questions

1. Should the wrist display be on by default in Race Day as well?
2. Should a second, smaller BOX console sit by the tyre wall, or is the walk the point?
3. Is a 12-minute Grand Prix acceptable for the class demo, or is Pit Wall only shown at Normal length?
