# Game loop plan – Pit Stop VR

Goal: a complete 5-8 minute race. The pit-stop mechanics are frozen; this adds a race around them.
Written 2026-11-14 (Stage 0). Numbers here are starting values; the tuned ones are in the code (`RaceTuning`).

## Systems (all in `Assets/Scripts/Race/` unless noted)

| System | What it does |
|---|---|
| `RaceTuning` (ScriptableObject, `Assets/Settings/RaceTuning.asset`) | Every tuning number in one asset. |
| `RaceSim` (plain C#, seeded, no Unity objects) | 10 cars, laps, tyres, pit strategy for the 8 AI cars, classification. Runs headless. |
| `Circuit` (plain C#) | Fictional track polyline + pit lane polyline (normalised 2D), lap fraction -> point. |
| `Weather` (plain C#, part of the sim) | Wetness 0..1 over race time from a seeded script; forecast with a little error. |
| `Engineer` | Decides when our cars box, announces ~1 lap ahead, "your call" stops, wing damage calls. |
| `RaceDirector` (MonoBehaviour, `--- SYSTEMS ---/RaceDirector`) | Ticks the sim, owns the time scale (compression, pit slow-down, dev 4x), sends the real cars in, feeds stop results back. |
| `PitBox` (MonoBehaviour) | Which real car owns the box now (`Active`), the queue for a double-stack, events for both cars. |
| `GameFlow` (MonoBehaviour) | Menu -> lights -> race -> finish; Race vs Practice mode; saved best result. |
| `RaceMapScreen`, `StandingsTower`, `PitBoardCalls` | TV map, standings tower, pit board lines. |
| `WeatherVisuals` | Rain particles around the player, sun/ambient/fog, wet sheen, rain audio. |
| `RadioVoice` | Plays voice lines (beep + clip) through the Voice mixer group. |
| `StartPanel`, `EndPanel` | World-space uGUI panels in the garage. |
| Editor: `RaceBuilder` (called by `PitStopGreyboxBuilder`), `VoiceLineTools` | Scene wiring; TTS placeholders + import of recordings. |

Existing scripts that get small multi-car changes (behaviour in Practice stays the same): `PitCarController`
(arrival compound/wing from the sim, queue hold point, jack-socket ownership), `PitStopTimer`, `ReleaseLight`,
`ReleaseButton`, `WheelGun`, `PitAudio`, `PitStrategy`, `PitDebugPanel`, `TireRackFiller` (they follow `PitBox.Active`).

## Data flow

```
Weather --wetness/forecast--> RaceSim <--tick(dt * timeScale)-- RaceDirector <-- GameFlow (start/finish)
                                 |  ^                              |   ^
                 standings, laps |  | stop result                  |   | OnArrived / OnDeparted (PitBox)
                                 v  |                              v   |
   RaceMapScreen, StandingsTower   Engineer --call--> PitBoardCalls, RadioVoice
                                                   --box--> RaceDirector --SendCarIn(compound, wing)--> real F1Car
```

Stop result fed back at release: compounds on the four corners, wing state, `PitStopTimer` penalties.
The sim car rejoins when the real car reaches Exit (plus the penalty seconds).

## Race model

- Race seconds: one lap is ~90 race-s. Real time = race time / compression.
- Lap time = base 90 + car pace + compound pace + wear + weather mismatch + damage + mixed + noise (sigma 0.25).
- Car pace (s/lap): fastest team -0.5 ... slowest +0.6; ours 0.0 and +0.1. Grid: ours P5 and P8.
- Compounds (dry): Soft -0.9, Medium 0, Hard +0.7. Life (laps): Soft 3.5, Medium 5, Hard 7.
  Wear penalty = 3.0 * (age/life)^2, plus 2.5 per lap-of-life past the end (the cliff).
- Wet track (wetness W 0..1): slicks +25 * ((W-0.15)/0.85)^1.2 above W 0.15 (very slow);
  Inter +5 on a dry track and wears 3x, best at W 0.35-0.65, +6 at W 1;
  Wet +8 on a dry track and wears 4x, +3 at W 0.5, best above W 0.8. Crossovers ~W 0.3 and ~W 0.72.
- Damaged front wing +1.5 s/lap until changed. Mixed compounds +0.8 s/lap (life = the shortest).
- Overtaking: order by distance covered; no blocking.
- AI: pit when wear passes a per-stint threshold (85-115% of life), choose the next compound from the laps left;
  react to weather 0-2 laps late, 12% chance of the neighbouring rain compound. AI pit loss = 26 race-s pit lane +
  stationary 20-28 race-s. 2% per lap chance of a small incident (3-8 s).
- Finish: leader completes the last lap, everyone else finishes at their next line crossing.
  Points 25-18-15-12-10-8-6-4-2-1.

## Time while working

- Compression: Normal 12 laps at 3.6x (25 s real per lap), Short 8 laps at 4.1x (22 s per lap).
- While one of our cars is stopped in the box (or queued behind it) the whole sim runs at **0.2x**.
  A 40 s real stop = 29 race-s stationary; a 25 s stop = 18; a 60 s stop = 43.
- Pit-lane loss for our cars = the real drive in + out (about 26 race-s, same as the AI) + `pitLaneLossExtra` (0).
- Penalties from `PitStopTimer` are added 1:1 as race seconds at the rejoin.
- Expected session: Short ~5 min (1-2 stops per car), Normal ~8 min (2-3 stops per car).
- Dev key T (Editor only): sim speed 1x / 4x.

## Engineer

- Plans each stint from wear and the forecast; calls the stop when the car is `boxWarningLaps` (1.3) from pit entry.
- Call types: tyres ("Box, box, car 1, mediums"), wing ("front wing damage, box this lap"), rain "your call"
  (no wrong-compound penalty; the sim decides if it was smart), double-stack ("both cars this lap").
- Pit board: car number, compound in its colour (or YOUR CALL), laps until box, FRONT WING line.
- Car 2's stop is moved a lap later if both would box together, unless weather or damage forces a double-stack.

## Decisions

1. Names are invented (your answer): team **Kestrel GP** (blue) #1 Ines Vega (VEG), #2 Danny Holt (HOL);
   Verdant #14 BRA, #15 OYE; Scarlet Forge #21 MOR, #22 KAL; Ember Racing #33 DUB, #34 NAK; Solaris GP #41 REY, #42 LIN.
   Circuit: **Harrowgate Ring**. All in `RaceTuning`, easy to rename.
2. Housekeeping is automatic in a race (your answer): when a car leaves, the cart empties, loose wheels on the
   floor are removed and the spare wing is refilled. Practice keeps the manual buttons.
3. The engineer picks the start tyres (your answer): car 1 Medium, car 2 Soft.
4. Two real `F1Car` instances share one box. A `PitBox` component says which one is active; the light, button,
   timer, gun and audio follow it. Car 2 waits at a hold point on the fast lane (x -22, z 6).
5. Stop cost uses the slow-down (your default), not a separate formula.
6. The race rack starts empty; the prep loop is fetching tyres from the wall. Practice fills it like today.
7. The game starts at the start panel with both cars away. Practice parks car 1 in the box like today.
8. Map and tower are drawn as one vertex-colour mesh each plus TextMeshPro, no render texture.
9. Voice placeholders: Windows System.Speech on this machine, logged in ASSETS.md as placeholder.
10. Commits go straight to `master`, one per stage, like the earlier sessions.

(More decisions are appended here as stages are built.)

## Test plan

- Stage 1: headless sim, 20 seeds: every race finishes, AI stop counts vary, no negative gaps, winner spread.
- Stage 2: Play mode via MCP: call -> car arrives on its sim compound -> scripted stop -> rejoin; stop cost matches.
- Stage 3: forced double-stack: car 2 holds, enters after car 1 leaves, clearances.
- Stage 4: wet race: slicks lose, right rain tyre wins; visuals on/off with wetness; garage dry.
- Stage 5: every line in `Docs/VoiceLines.md` has a clip; import swaps one in; Voice slider drives the mixer.
- Stage 6: menu -> race -> end -> menu; saved best survives a restart; Practice identical to before.
- Stage 7: scripted pit crews (fast-clean, slow-sloppy, wrong-compound-in-rain), a few seeds each -> Balance table.
- Always: no console errors, perf at player_start/overview vs `Docs/PERFORMANCE.md`, APK builds.

## Balance

(filled in at Stage 7)
