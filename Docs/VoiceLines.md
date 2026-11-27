# Voice lines - the race engineer's radio

Every line the game can play, in the order of `VoiceBank.LineIds` (`Assets/Scripts/Race/VoiceBank.cs`).
The ids are fixed: the game calls lines by id. Lines are short fragments that are chained into one message, e.g.
`Say("car_1", "box_next_lap", "mediums", "front_wing")` = *beep* "Car one. Box next lap. Mediums. And a new front wing."

The same table lives in `ArtSource/Voice/voice_lines.tsv` (read by the placeholder generator). If you change a line,
change it in all three places; **Tools > Pit Stop > Voice > Report Missing Lines** tells you when they differ.

All clips are currently **placeholders**, generated on this machine with Windows text-to-speech
(`ArtSource/Voice/generate_placeholder_voice.ps1`, voice "Microsoft David Desktop"). The final lines are recorded by Tyler.

## Lines (61 + the beep)

| id | File name | Text | When it plays |
|---|---|---|---|
| `car_1` | `vo_car_1.wav` | "Car one." | Prefix: the message is about car 1 (#1 Vega). |
| `car_2` | `vo_car_2.wav` | "Car two." | Prefix: the message is about car 2 (#2 Holt). |
| `box_box` | `vo_box_box.wav` | "Box, box, box." | The car is coming in now (pit entry this lap, final call). |
| `box_next_lap` | `vo_box_next_lap.wav` | "Box next lap." | Stop announced about a lap ahead. |
| `box_this_lap` | `vo_box_this_lap.wav` | "Box this lap." | Stop announced for this lap (late call: damage, weather). |
| `stay_out` | `vo_stay_out.wav` | "Stay out, stay out." | A stop that was announced is cancelled. |
| `softs` | `vo_softs.wav` | "Softs." | Compound to fit (after a box call). |
| `mediums` | `vo_mediums.wav` | "Mediums." | Compound to fit. |
| `hards` | `vo_hards.wav` | "Hards." | Compound to fit. |
| `inters` | `vo_inters.wav` | "Inters." | Compound to fit. |
| `wets` | `vo_wets.wav` | "Full wets." | Compound to fit. |
| `front_wing` | `vo_front_wing.wav` | "And a new front wing." | End of a box call when the wing must be changed too. |
| `wing_damage` | `vo_wing_damage.wav` | "Front wing damage." | The car picked up front wing damage (before the box call). |
| `your_call` | `vo_your_call.wav` | "Tyres are your call." | Rain stop where the player picks the compound (instead of a compound line). |
| `double_stack` | `vo_double_stack.wav` | "Double stack. Both cars this lap." | Both cars stop on the same lap. |
| `pit_entry` | `vo_pit_entry.wav` | "In the pit lane." | The car is in the pit lane, about to arrive (heads-up to look up). ADDED. |
| `rain_in_2` | `vo_rain_in_2.wav` | "Rain expected in two laps." | Forecast: rain in about two laps. |
| `rain_next_lap` | `vo_rain_next_lap.wav` | "Rain next lap." | Forecast: rain next lap. |
| `rain_now` | `vo_rain_now.wav` | "It's raining." | The track has started to get wet. |
| `track_drying` | `vo_track_drying.wav` | "The track is drying." | Wetness is falling, slicks soon. |
| `good_stop` | `vo_good_stop.wav` | "Good stop." | After a clean stop at or under the target time. |
| `best_stop` | `vo_best_stop.wav` | "That's our best stop." | After a clean stop that is the best of this race so far. ADDED. |
| `slow_stop` | `vo_slow_stop.wav` | "Slow stop. We lost time." | After a clean stop that was well over the target time. |
| `stop_penalty` | `vo_stop_penalty.wav` | "Penalty for that stop." | After a stop with a penalty (unsafe release, damaged wing left on, mixed set). |
| `wrong_tyres` | `vo_wrong_tyres.wav` | "Those were the wrong tyres." | After a stop where the wrong compound went on (the most common mistake). ADDED. |
| `radio_check` | `vo_radio_check.wav` | "Radio check. Good luck everyone." | Start panel / just before the start; also the Options menu's test line for the Radio voice slider. |
| `lights_out` | `vo_lights_out.wav` | "Lights out!" | Race start. |
| `last_lap` | `vo_last_lap.wav` | "Last lap." | The leader starts the last lap. |
| `chequered` | `vo_chequered.wav` | "Chequered flag." | Our first car finishes. |
| `wing_low` | `vo_wing_low.wav` | "Low downforce, copy. Watch the rears." | Race setup: the team fitted the Low rear wing (GO TO GRID). ADDED (prompt 8). |
| `wing_high` | `vo_wing_high.wav` | "High downforce, copy. Easy on the tyres." | Race setup: the High rear wing (also when the setup is skipped). ADDED (prompt 8). |
| `sc_out` | `vo_sc_out.wav` | "Safety car, safety car." | Safety car is out: the field slows down and bunches up behind it. ADDED (prompt 9). |
| `sc_offer` | `vo_sc_offer.wav` | "Box this lap? Your call. Use the box buttons." | Right after sc_out when at least one car can still make this lap's pit entry: the BOX CAR buttons on the pit console blink. ADDED (prompt 9). |
| `sc_boxing` | `vo_sc_boxing.wav` | "Copy, boxing this lap." | Chained after car_1 / car_2: the player pressed that car's BOX button in time. ADDED (prompt 9). |
| `sc_staying` | `vo_sc_staying.wav` | "Staying out." | Chained after car_1 / car_2: the offer window ran out (the car passed the pit entry) without a press. ADDED (prompt 9). |
| `sc_too_late` | `vo_sc_too_late.wav` | "Too late, we're past the pit entry." | Chained after car_1 / car_2: BOX pressed after the window closed (ignored). ADDED (prompt 9). |
| `sc_in` | `vo_sc_in.wav` | "Safety car in this lap." | The leader starts the last lap behind the safety car. ADDED (prompt 9). |
| `sc_green` | `vo_sc_green.wav` | "Green flag, green flag. Go, go." | Restart: the leader crosses the line, racing again. ADDED (prompt 9). |
| `flap_plus` | `vo_flap_plus.wav` | "Front wing, plus." | Chained in a box call: a front wing flap change, plus (then clicks_1 / clicks_2). ADDED (prompt 10). |
| `flap_minus` | `vo_flap_minus.wav` | "Front wing, minus." | Chained in a box call: a front wing flap change, minus (then clicks_1 / clicks_2). ADDED (prompt 10). |
| `clicks_1` | `vo_clicks_1.wav` | "One click." | After flap_plus / flap_minus. ADDED (prompt 10). |
| `clicks_2` | `vo_clicks_2.wav` | "Two clicks." | After flap_plus / flap_minus. ADDED (prompt 10). |
| `debris_left` | `vo_debris_left.wav` | "Debris in the left sidepod. Get it out." | Chained after car_1 / car_2: the parked car has debris in its left sidepod inlet. ADDED (prompt 10). |
| `debris_right` | `vo_debris_right.wav` | "Debris in the right sidepod. Get it out." | Chained after car_1 / car_2: debris in the right sidepod inlet. ADDED (prompt 10). |
| `overheating` | `vo_overheating.wav` | "Temperatures are climbing. Something's still in the sidepod." | Chained after car_1 / car_2: debris was left in, a lap into the stint. ADDED (prompt 10). |
| `tyre_in_box` | `vo_tyre_in_box.wav` | "Old tyre in the box. Keep it clear." | After a stop with a TYRE IN BOX penalty (old wheels on the floor when the car parked). ADDED (prompt 10). |
| `used_set` | `vo_used_set.wav` | "Used set." | Chained in a box call before the compound: the engineer wants one of our used sets on (no new set left that fits). ADDED (prompt 11). |
| `last_set` | `vo_last_set.wav` | "Last new set of those." | Chained after the compound: that's our last new set of it. ADDED (prompt 11). |
| `result_podium` | `vo_result_podium.wav` | "Podium! Great job, team." | End panel: best car finished P1-P3. |
| `result_points` | `vo_result_points.wav` | "Points finish. Well done." | End panel: best car finished P4-P10 (with only 10 cars: every other result). |
| `result_no_points` | `vo_result_no_points.wav` | "No points today. We go again." | End panel: no points (kept for a bigger grid / a retirement later). |
| `p_1` | `vo_p_1.wav` | "P one." | Position call, chained after car_1 / car_2 (after a stop, at the finish). |
| `p_2` | `vo_p_2.wav` | "P two." | Position call, chained after car_1 / car_2 (after a stop, at the finish). |
| `p_3` | `vo_p_3.wav` | "P three." | Position call, chained after car_1 / car_2 (after a stop, at the finish). |
| `p_4` | `vo_p_4.wav` | "P four." | Position call, chained after car_1 / car_2 (after a stop, at the finish). |
| `p_5` | `vo_p_5.wav` | "P five." | Position call, chained after car_1 / car_2 (after a stop, at the finish). |
| `p_6` | `vo_p_6.wav` | "P six." | Position call, chained after car_1 / car_2 (after a stop, at the finish). |
| `p_7` | `vo_p_7.wav` | "P seven." | Position call, chained after car_1 / car_2 (after a stop, at the finish). |
| `p_8` | `vo_p_8.wav` | "P eight." | Position call, chained after car_1 / car_2 (after a stop, at the finish). |
| `p_9` | `vo_p_9.wav` | "P nine." | Position call, chained after car_1 / car_2 (after a stop, at the finish). |
| `p_10` | `vo_p_10.wav` | "P ten." | Position call, chained after car_1 / car_2 (after a stop, at the finish). |
| (beep) | `vo_beep.wav` | radio beep / squelch, 0.24 s | Start of every message (generated by `ArtSource/Voice/generate_beep.py`; record your own only if you want to) |

Lines marked ADDED were not in the first list; they were added because the game clearly needs them.

Typical messages:

- `car_1` `box_next_lap` `mediums`
- `car_2` `wing_damage` - then `car_2` `box_this_lap` `softs` `front_wing`
- `double_stack` - then `car_1` `inters` / `car_2` `inters`
- `rain_next_lap` - then `car_1` `box_this_lap` `your_call`
- `car_1` `pit_entry`
- `good_stop` `car_1` `p_4`
- `chequered` `car_1` `p_3` - then `result_podium`

## Recording notes

- **Format:** WAV (16- or 24-bit) is best; OGG or MP3 also work. **Mono**, 44.1 or 48 kHz. Unity converts to mono
  Vorbis on import, so don't compress the files yourself if you can avoid it.
- **One file per line**, named exactly like the table: `vo_<id>.wav` (or `.ogg` / `.mp3`; upper/lower case doesn't matter).
- **Keep each fragment tight:** no silence before the first sound (trim to within ~10 ms) and at most ~50 ms after
  the last one. The game adds a 0.05 s gap between fragments itself; extra silence makes chained messages sound slow.
- **Fragments must stand alone.** They are chained in different orders, so say each one as its own short sentence with
  a falling tone at the end ("Mediums." not "Mediums, and..."). Exception: `front_wing` always comes last in a message.
- **Same voice, distance and energy for every line**, ideally in one session: 10-15 cm from the mic, slightly off-axis,
  quick and clipped like a real pit-wall radio. Do the ten `p_` lines and the five compound lines in one go each so
  they match.
- **Loudness:** peaks around -3 dBFS, never clipping; aim for about -16 LUFS (or simply: normalise every file to the
  same peak, -3 dB). All lines should sound equally loud when played one after the other.
- **Don't add a radio effect.** Record clean: the game's Voice mixer group adds the band-pass (500 Hz - 3 kHz) and a
  little distortion, and plays the beep before each message.
- No music, no background noise, no room echo if possible (a closet full of clothes works well).

## Where the files go and how to import them

1. Put the recordings in **`ArtSource/Voice/`** (project root, next to `voice_lines.tsv`), named `vo_<id>.wav`.
   You can do a few lines at a time; the rest stay placeholders.
2. In Unity: **Tools > Pit Stop > Voice > Import Recordings**. It copies each known file into `Assets/Audio/Voice/`
   over the placeholder (if the extension is different, the old placeholder is deleted so there is only one
   `vo_<id>.*`), applies the import settings (mono, Vorbis quality 0.5, Decompress On Load), rebuilds
   `Assets/Audio/Voice/VoiceBank.asset` and logs "Imported N ... Still placeholder: ...".
   No scene rebuild is needed: the scene only references the VoiceBank asset.
3. Update the voice row in `ASSETS.md` (recorded lines are original work, not placeholders any more).

Other menu items under **Tools > Pit Stop > Voice**:

- **Rebuild Voice Bank** - re-scan `Assets/Audio/Voice/` (after adding or deleting clips by hand).
- **Report Missing Lines** - which ids have no clip, which are still placeholders, and whether this list, the tsv and
  the code agree.
- **Generate Placeholder Clips** - runs the PowerShell script again (Windows TTS). It skips every line that already has
  a recording in `ArtSource/Voice/`, so it never overwrites your voice.

To change a placeholder's wording: edit `voice_lines.tsv` (third column = optional spelling for the TTS voice, e.g.
"Checkered flag."), this table, then Generate Placeholder Clips. To add a line: also add the id to `VoiceBank.LineIds`.
