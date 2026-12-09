# Game loop plan – Pit Stop VR

Goal: a complete 5-8 minute race. The pit-stop mechanics are frozen; this adds a race around them.
Written 2026-11-14 (Stage 0), updated 2026-11-15 after Stage 7 with the tuned numbers.
Every number below lives in `Assets/Scripts/Race/RaceTuning.cs` (defaults) and `Assets/Settings/RaceTuning.asset`
(Tools > Pit Stop > Reset Race Tuning copies the code defaults into the asset).

## Systems (all in `Assets/Scripts/Race/` unless noted)

| System | What it does |
|---|---|
| `RaceTuning` (ScriptableObject) | Every tuning number in one asset. |
| `RaceSim` (plain C#, seeded) | 10 cars, laps, tyres, pit strategy for the 8 AI cars, classification. Runs headless. |
| `Circuit` (plain C#) | Fictional track polyline + pit lane polyline, lap fraction -> point. |
| `Weather` (plain C#, part of the sim) | Wetness 0..1 from a seeded scenario; forecast with a small timing error. |
| `EngineerBrain` / `Engineer` | Decides when our cars box, about 1.3 laps ahead; "your call" stops; keeps our two cars' stops apart (no double-stacks since 2026-12-09). |
| `RaceDirector` | Ticks the sim, owns the time scale, sends the real cars in, feeds stop results back, housekeeping. |
| `PitBox` (`Assets/Scripts/`) | Which real car has the box (`Active`), a queue as a safety net, events for both cars. |
| `GameFlow` | Menu -> lights -> race -> finish; Race vs Practice; saved best result. |
| `RaceMapScreen`, `StandingsTower`, `PitBoardCalls` | TV map, standings tower, pit board. |
| `WeatherVisuals` | Rain particles, sun / probes / fog / sky, wet asphalt, rain loop. |
| `RadioVoice`, `VoiceBank`, `RaceRadio` | Voice line queue, the id -> clip bank, what is said when. |
| Editor: `RaceBuilder`, `FlowBuilder`, `WeatherBuilder`, `VoiceLineTools`, `RaceSimReport` | Scene wiring, voice tools, headless runs. |
| Dev (Editor only): `ScriptedPitCrew`, `PerfProbe` | Scripted crew for automated races, perf measuring camera. |

## Data flow

```
Weather --wetness/forecast--> RaceSim <--tick(dt * timeScale)-- RaceDirector <-- GameFlow (start/finish)
                                 |  ^                              |   ^
                 standings, laps |  | stop result                  |   | Arrived / Departed (PitBox), PitStopTimer
                                 v  |                              v   |
   RaceMapScreen, StandingsTower   Engineer --call--> PitBoardCalls, RaceRadio -> RadioVoice
                                                   --pit entry--> RaceDirector --SendCarIn(tyres, wing)--> real F1Car
```

At the release the director passes the four fitted compounds (and whether each wheel was changed), the wing state
and the `PitStopTimer` penalty to the sim; the sim car rejoins when the real car reaches Exit, then serves the penalty.

## Race model (tuned values)

- One lap = 90 race-s. Lap time = base + car pace + compound pace + wear + wet-track mismatch + damage + mixed + noise (0.25).
- Car pace: fastest team -0.5 ... slowest +0.6 s/lap; ours 0.0 and +0.1. Grid: ours P5 and P8.
- Compounds (dry): Soft -1.6, Medium 0, Hard +0.9 s/lap. Life: Soft 2.0, Medium 3.0, Hard 4.2, Inter 4.5, Wet 5.5 laps.
  Wear costs 6 x (age/life)^2 s/lap, plus 6 s/lap per lap-of-life past the end (the cliff).
- Wet track: slicks lose up to 25 s/lap above wetness 0.15; Inter is right from 0.35 to 0.65, Wet above 0.8;
  rain tyres on a dry track are slow and wear 3-4x faster. Crossovers at wetness 0.30 and 0.72.
- Damaged front wing +1.5 s/lap; mixed compounds +0.8 s/lap.
- Strategy (AI and our engineer): a stop is only made when it saves more than it costs (`pitCostEstimate` 58 race-s)
  over the laps left; the compound is the cheapest one for those laps. AI teams are less sure (x0.7-1.2), react to
  the weather 0-2 laps late and sometimes pick the neighbouring rain tyre. Result: about 2.2 stops per car in a
  Normal race, 1.3 in a Short one, more when it rains.
- 2026-11-26: the car path ends moved from x +-60 to +-76 (beyond the new footbridges), so our real drive in + out
  grew by 1.45 s; `aiPitLane` 28 -> 33.5 and `pitCostEstimate` 58 -> 63.5 keep AI and real stops matched as before. The
  balance tables below were measured before this change (stops now cost ~5.5 race-s more for everyone).
- AI stop = 33.5 race-s pit lane + 27-37 race-s stationary (a typical player's stop). Our pit lane is the real drive
  in and out (also about 28 race-s).

## Time while working

- Normal: 12 laps at 3.6 race-s per second (25 s per lap). Short: 8 laps at 4.1 (22 s per lap).
- While one of our cars is stopped in the box or queued behind it, the race runs at **0.2x**:
  a 26 s stop = 19-22 race-s, 38 s = 28-32, 65 s = 47-53.
- `PitStopTimer` penalties are served 1:1 in race seconds at the pit exit.
- Dev key T (Editor): sim speed 1x / 4x.

## Decisions

1. Names are invented: team **Kestrel GP** (blue) #1 Ines Vega, #2 Danny Holt; Verdant, Scarlet Forge, Ember Racing,
   Solaris GP; circuit **Harrowgate Ring**. All in `RaceTuning`.
2. Housekeeping is automatic in a race: when a car is released the cart empties, used loose wheels and the damaged
   wing are removed and the spare wing is refilled. Unused wheels (your prepared tyres) are never removed.
3. The engineer picks the start tyres: car 1 Medium, car 2 Soft (rain tyres for everyone on a wet start).
4. Two real `F1Car` instances share one box through `PitBox`; car 2 has a yellow T-cam and its number on the nose
   and fin. The queue point is at x -22 on the fast lane.
5. Stop cost = the 0.2x slow-down, not a separate formula.
6. A race starts with an empty rack; Practice fills it as before.
7. The game starts at the start panel with both cars away; Practice parks car 1 in the box.
8. Map and tower: one vertex-colour mesh each plus TextMeshPro, no render texture.
9. Voice placeholders are Windows TTS made on this machine (must not ship; record the lines in `Docs/VoiceLines.md`).
10. Commits go straight to `master`, one per stage.
11. Every call comes about 1.3 laps before the pit entry (also for damage and rain), so there is always time to prepare.
12. Every stop is a tyre stop; a wing change is added to it ("+ WING"). A car that isn't changed keeps its worn tyres.
13. "Your call" only happens on a rain stop that isn't the car's first stop (60% chance).
14. Two wear stops that would land within 55 race-s of each other are split by a lap; rain and damage stack.
15. All ten finishers score (25-18-15-12-10-8-6-4-2-1), so "No points today" is never said.
16. In a race the debug panel is hidden even if the Options toggle is on; a corner panel above the cabinets abandons
    the race (two presses) or leaves Practice.
17. Rain cannot dim the baked lightmaps: the gloom comes from fog, the sky, the sun and the outdoor light probes.
18. The scripted crew switches a jack socket off to pull the jack out (a hand keeps hold of it instead); test-only.

## Balance

Headless, 30 seeds each, random weather, automatic crew with a fixed stop time (race-s):

| Race | Stop | Like a real stop of | Average position | Team points | Podiums per race |
|---|---|---|---|---|---|
| Normal 12 laps | 22 | 26 s (fast) | 2.0 | 39.9 | 1.77 |
| Normal 12 laps | 32 | 44 s (typical) | 4.0 | 28.1 | 1.17 |
| Normal 12 laps | 52 | 72 s (slow) | 8.5 | 6.6 | 0.00 |
| Short 8 laps | 22 | 27 s (fast) | 3.6 | 30.9 | 1.17 |
| Short 8 laps | 32 | 39 s (typical) | 5.2 | 21.4 | 0.67 |
| Short 8 laps | 52 | 63 s (slow) | 8.2 | 8.2 | 0.10 |

Late-rain races, 12 each (before the last retune): right tyres = average position 4.0, slicks kept on = 9.5.

Play mode, scripted crew through the real mechanics (Fast = 1.0 s per action, clean, tyres ready; Typical = 1.5 s;
Sloppy = 2.1 s, tyres not ready, wrong tyre / early release sometimes; WrongInRain = Typical but Mediums when rain
tyres are called):

| Crew | Race | Seed | Weather | Car 1 | Car 2 | Points | Stops (real s each) | Mistakes | Session |
|---|---|---|---|---|---|---|---|---|---|
| Fast | Short | 1 | dry | P1 | P8 | 29 | 2 (26.4) | 0 | 238 s |
| Typical | Short | 1 | dry | P5 | P10 | 11 | 2 (38.5) | 0 | 259 s |
| Sloppy | Short | 1 | dry | P10 | P9 | 3 | 2 (64) | 3 | 311 s |
| Fast | Short | 2 | dry | P1 | P6 | 33 | 2 (26.5) | 0 | 241 s |
| Typical | Short | 2 | dry | P2 | P8 | 22 | 2 (38.5) | 0 | 260 s |
| Sloppy | Short | 2 | dry | P9 | P10 | 3 | 2 (66) | 2 | 309 s |
| Typical | Short | 3 | late rain | P7 | P1 | 31 | 4 (38.6) | 0 | 340 s |
| WrongInRain | Short | 3 | late rain | P10 | P9 | 3 | 4 (38.6) | 4 | 357 s |
| Typical | Short | 4 | late rain | P5 | P2 | 28 | 3 (38.6) | 0 | 302 s |
| WrongInRain | Short | 4 | late rain | P4 | P10 | 13 | 3 (38.6) | 4 | 312 s |
| Fast | Normal | 5 | dry | P1 | P2 | 43 | 4 (26.5) | 0 | 427 s |
| Typical | Normal | 5 | dry | P1 | P5 | 35 | 4 (38.5) | 0 | 471 s |
| Sloppy | Normal | 5 | dry | P10 | P9 | 3 | 6 (64) | 13 | 655 s |

Fast and clean finishes clearly higher, wrong tyres in the rain hurt, and a Short race takes 4-5 min, a Normal one
7-8 min with a fast or typical crew (a very slow crew stretches a Normal race to 11 min).
Still to judge by hand: whether a real player's stops are nearer 40 s or 60 s. If they are slower than the typical
crew, raise `aiStationary` (and `pitCostEstimate` with it) so the mid-field waits as long as the player does.

## Test plan (done per stage, see `Docs/Progress/PROGRESS.md`)

- Stage 1: headless sim, 20 seeds: every race finishes, strategies vary.
- Stage 2: call -> car arrives on its sim compound -> scripted stop -> rejoin with the stop cost.
- Stage 3: double-stack: car 2 holds, enters after car 1 leaves (closest 9.3 m).
- Stage 4: wet race: slicks lose; visuals follow the sim; garage dry.
- Stage 5: every line has a clip; import swaps one in; Voice slider drives the mixer.
- Stage 6: menu -> practice -> race -> end -> play again -> abandon -> menu; saved best survives a restart.
- Stage 7: scripted crews (table above); perf; APK.

## Difficulty (2026-11-26, roadmap prompt 6)

Chosen on the start panel (`GameSettings.Difficulty`, `< EASY / NORMAL / HARD >`), applied when a race is prepared:
the sim runs on `RaceTuning.ForDifficulty(level)` (a runtime copy; Normal = the asset itself), the stop timer's
penalties are scaled, Easy fills the rack with the called compound on every call and shows the next step on the pit
board, the gun assist default follows the level until the player sets it in Options. Saved best per level.

| | Easy | Normal | Hard |
|---|---|---|---|
| Call before pit entry (boxWarningLaps) | 1.8 laps | 1.3 | 0.9 |
| AI stationary (race-s) / pitCostEstimate | 34-46 / 73.5 | 27-37 / 63.5 | 24-32 / 61.5 |
| AI wrong rain tyre / weather delay | 0.20 / 3 laps | 0.12 / 2 | 0.05 / 1 |
| Penalties | x0.5 | x1 | x1.5 |
| Gun assist default | EASY | NORMAL | OFF |
| Step hints / rack ready | yes / yes | no / no | no / no |
| Wing damage per lap / "your call" chance | 0.02 / 0.6 | 0.03 / 0.6 | 0.05 / 0.35 |
| Pit slow-down | 0.15 | 0.2 | 0.2 |

Balance (Short races, scripted crews through the real mechanics at 4x; seed 1 dry, seed 2 late rain):

| Crew | Level | Seed | Car 1 | Car 2 | Points |
|---|---|---|---|---|---|
| Typical | Easy | 1 | P1 | P5 | 35 |
| Typical | Easy | 2 | P5 | P2 | 28 |
| Typical | Normal | 1 | P5 | P8 | 14 |
| Typical | Normal | 2 | P6 | P4 | 20 |
| Typical | Hard | 1 | P6 | P9 | 10 |
| Typical | Hard | 2 | P10 | P4 | 13 |
| Fast | Hard | 1 | P2 | P8 | 22 |
| Fast | Hard | 2 | P5 | P4 | 22 |
| Sloppy | Easy | 1 | P10 | P6 | 9 |

Typical lands P1-P5 on Easy, mid-pack on Normal, lower on Hard; a fast crew still reaches the podium on Hard (a first
Hard version with pit slow-down 0.3 and AI 22-30 race-s left it at P5-P10, so it was eased).

## Rear wing setup (2026-11-26, roadmap prompt 8)

Before each race (START RACE -> SETUP) the player fits a High or Low rear wing to car 1; both of our cars race with it.
High = the tuned baseline. Low (RaceTuning): `lowWingDryPace` -1.0 s/lap, `lowWingWetLoss` +3.2 s/lap x wetness (Low is
slower above wetness ~0.31), `lowWingWear` x1.02 (tyres here already run past their life, so 1.04+ cost more than the pace
gains). AI teams: Low with chance `aiLowWingChance` 0.6 - `aiLowWingRainWeight` 1.1 x forecast + 0.15 (both cars of a team).
The setup board shows a forecast "chance of rain" drawn from `forecastRainChance` per scenario (dry 10-45 %, late rain
45-80, shower 30-65, wet start 40-70 = "stays damp longer"), so 40-60 % is a genuine guess.

Headless table (Tools > Pit Stop > Race Sim Wing Table, `RaceSimReport.WingTable`, RaceTuning.asset, seeds 1-40, our
crew 32 race-s; "Low better" = strictly more team points with Low on the same seed):

| Laps | Scenario | High pts / pos | Low pts / pos | Low better | AI on Low | Forecast avg |
|---|---|---|---|---|---|---|
| 8 | 0 dry | 14.6 / 6.6 | 22.6 / 5.1 | 37/40 | 45 % | 28 % |
| 8 | 1 late rain | 27.2 / 4.0 | 25.8 / 4.3 | 3/40 | 9 % | 63 % |
| 8 | 2 passing shower | 28.7 / 4.2 | 29.7 / 4.0 | 10/40 | 22 % | 48 % |
| 8 | 3 wet start | 21.2 / 5.0 | 22.8 / 4.6 | 18/40 | 13 % | 56 % |
| 12 | 0 dry | 15.2 / 6.4 | 25.4 / 4.5 | 39/40 | 45 % | 28 % |
| 12 | 1 late rain | 27.1 / 4.5 | 25.3 / 4.8 | 6/40 | 9 % | 63 % |
| 12 | 2 passing shower | 24.1 / 4.5 | 24.9 / 4.2 | 13/40 | 22 % | 48 % |
| 12 | 3 wet start | 25.2 / 4.2 | 30.4 / 3.4 | 31/40 | 13 % | 56 % |

Reading: Low wins a dry race, High wins when the rain comes and stays; the shower and the drying wet start are close
(the wet start favours Low over 12 laps because the track is dry for most of it). Earlier tunings tried: Low wear x1.12
(Low lost even in the dry, 0/40), x1.04-1.05 with -0.8 to -1.0 s (Low lost the short dry race). Note: AI teams on Low are
quicker in the dry than before this change, so the dry-race points for High are a bit lower than in the older tables.

## Safety car (2026-11-26, roadmap prompt 9)

One safety car in 40 % of races (`scChance`), out on lap 3..laps-2 for 2-3 laps, green with at least 2 laps to race.
Behind it: laps at 1.6 x baseLap, the field bunches to ~1 s, no overtaking, tyre wear x0.3. A stop costs about half:
measured 29-32 race-s lost vs staying out (a normal stop ~64). AI cars on used tyres (30-60 % of their life, per car)
take the cheap stop 85 % of the time when it pays (4-6 AI stops per safety car). The player gets "box this lap? your
call" for each car without a call; window = until that car's pit entry, at least half a lap (~12-30 s real).

Headless table (Tools > Pit Stop > Race Sim Safety Car Table, `RaceSimReport.SafetyCarTable`, forced safety car, seeds
1-80, our crew 32 race-s). Per seed three races in lockstep: both stay out / box car 1 / box car 2; a boxed car is compared
with itself staying out, binned by its most-worn tyre when the offer opened. "Places" = places won by boxing.

| Laps | Weather | Wear at offer | Cars | Box better / worse / same | Places | Points | Engineer says box |
|---|---|---|---|---|---|---|---|
| 12 | dry | 0-20 % | 43 | 16 / 27 / 0 | -1.30 | -2.3 | 12 % |
| 12 | dry | 20-40 % | 11 | 5 / 4 / 2 | +1.18 | +2.8 | 82 % |
| 12 | dry | 40-60 % | 22 | 17 / 5 / 0 | +2.77 | +5.7 | 82 % |
| 8 | dry | 0-20 % | 41 | 1 / 32 / 8 | -2.20 | -4.0 | 0 % |
| 8 | dry | 20-40 % | 7 | 0 / 7 / 0 | -4.14 | -7.9 | 0 % |
| 8 | dry | 40-60 % | 8 | 0 / 6 / 2 | -1.25 | -1.9 | 0 % |
| 12 | random | 0-20 % | 39 | 7 / 28 / 4 | -1.74 | -3.6 | 13 % |
| 12 | random | 20-40 % | 8 | 3 / 5 / 0 | -2.13 | -4.9 | 63 % |
| 12 | random | 40-60 % | 19 | 6 / 11 / 2 | -0.84 | -0.6 | 79 % |
| 8 | random | 0-20 % | 32 | 7 / 22 / 3 | -1.66 | -2.9 | 3 % |
| 8 | random | 40-60 % | 11 | 1 / 7 / 3 | -0.64 | -1.1 | 18 % |

Reading: in a dry Normal race the cheap stop pays from about a third of the tyre life on, and costs places on fresh
tyres (the target). Short races are one-stop races (Hards from lap ~3 to the end), so a safety car stop is an extra stop
and rarely pays. In mixed weather it's a gamble: a rain change often follows, so slicks fitted under the safety car get
thrown away (`Recommend` doesn't look at the forecast yet, it says box too often there). Cars with high wear mostly
already have a call when the safety car comes (no offer, they pit cheaply anyway: ~half the cars).
Tuning tried: `scLapFactor` 1.8 (stop ~30 s, fresh tyres broke even in 12 laps); 1.6 chosen. Green flag on the last lap
(before `scRacingLapsAfter`) made boxing pointless in short races. Note: with 40 % safety cars the older balance tables
(difficulty, wing) no longer match the code exactly.

## Crew tasks (2026-11-26, roadmap prompt 10)

Three extra jobs: a called front wing flap change (35 % of stop calls, +-1..2 clicks; done = -0.25 s/lap for the stint,
missed = +0.5 s/lap), sidepod debris (20 % of our stops, 1-3 pieces; left in = +0.4 s/lap per piece per lap of the stint,
max 3 s/lap) and used tyres (no automatic clearing outside Easy; old wheels on the floor when a car parks = TYRE IN BOX,
+3 s each, max 2). The engineer calls a stop 1.5 laps ahead now (was 1.3) so there's time to clear the box first.

Headless table (Tools > Pit Stop > Race Sim Crew Tasks Table, `RaceSimReport.TasksTable`, RaceTuning.asset, seeds 1-60,
random weather, our crew 32 race-s; "done" = flap made, debris pulled, +2 race-s per task; "ignored" = flap missed,
debris left in, +6 s TYRE IN BOX from the 2nd stop):

| Laps | Tasks done: team pts / avg pos | Tasks ignored: team pts / avg pos | Done better / worse | Flap calls / race | Stops / race |
|---|---|---|---|---|---|
| 8 | 19.1 / 5.7 | 16.6 / 6.2 | 32 / 1 of 60 | 1.1 | 2.9 |
| 12 | 22.7 / 5.0 | 16.1 / 6.4 | 50 / 2 of 60 | 1.6 | 4.5 |

Reading: doing the tasks is worth ~2.5 points in a short race and ~6.6 in a normal one; each task on its own is small, so
skipping one under pressure is a real choice, but ignoring them all costs a lot.

## Tyre allocation (2026-11-27, roadmap prompt 11)

Sets per team per race (a set = 2 front + 2 rear): Short S2 M2 H1 I2 W1, Normal 2 each; Easy unlimited, Hard one set
fewer of Soft and Medium. The starting sets come out of it (ours picked by the engineer's planner). The engineer only
calls what's left (minus a set the other car's call holds), plans the rest of the race with a small DP over stints and
sets (each car plans on half the team's slick sets, rounded up), warns on the last new set and falls back to a used set.
AI teams: same allocation, simple rule (another compound of the class, else a used set at 45 % wear).

Headless check (`RaceSimReport.Simulate`, RaceTuning.asset, seeds 1-40/60, our crew 32 race-s, random weather):

| Level | Laps | Team points | Our stops | Our used-set stops | AI used-set stops | Worst finish wear |
|---|---|---|---|---|---|---|
| Easy (unlimited) | 8 | 24.7 | 2.6 | 0 | 0 | 1.22 |
| Easy (unlimited) | 12 | 32.2 | 4.4 | 0 | 0 | 1.25 |
| Normal | 8 | 18.0 | 3.0 | 0 | 0.35 | 1.26 |
| Normal | 12 | 20.4 | 4.1 | 0.15 | 0.15 | 1.54 |
| Hard | 8 | 16.6 | 3.0 | 0.65 | 3.18 | 1.40 |
| Hard | 12 | 12.5 | 4.2 | 0.88 | 3.48 | 1.64 |

Normal unlimited vs allocation (60 seeds): 8 laps 19.1 -> 19.5 points, 12 laps 22.7 -> 20.4 (in this sim Hards dominate
and there are only two Hard sets for two cars). Tried and dropped: greedy pick per stop (both cars burnt the Hards early,
12 laps 18.0), a 2-stint lookahead (same), car 2 planning on half rounded down (0.3 / 1.8 points worse). Races still
finish sensibly; a car that runs out of everything stays out on what it has. Note: the sim's stop cost (~64 race-s) means
the engineer often prefers a worn set to the end over a second stop in short races.
