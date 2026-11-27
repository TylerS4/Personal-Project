# Asset Log – Pit Stop VR

Every asset in this project that did not come from a Unity package is listed here.
Rule: online assets must be **CC0**. Add a row the moment an asset is added (see CLAUDE.md).

## Downloaded (online, CC0)
| Project path | Asset | Author | Source URL | License | Date added |
|---|---|---|---|---|---|
| Assets/Audio/SFX/impactMetal_heavy_000.ogg | Impact Sounds: impactMetal_heavy_000 (jack lifted clunk) | Kenney | https://kenney.nl/assets/impact-sounds | CC0 (license on the page; Kenney packs also ship a CC0 License.txt) | 2026-10-31 |
| Assets/Audio/SFX/impactMetal_medium_001.ogg | Impact Sounds: impactMetal_medium_001 (jack lowered clunk) | Kenney | https://kenney.nl/assets/impact-sounds | CC0 (license on the page; Kenney packs also ship a CC0 License.txt) | 2026-10-31 |
| Assets/Audio/SFX/impactMetal_light_002.ogg | Impact Sounds: impactMetal_light_002 (jack seats in socket) | Kenney | https://kenney.nl/assets/impact-sounds | CC0 (license on the page; Kenney packs also ship a CC0 License.txt) | 2026-10-31 |
| Assets/Audio/SFX/impactSoft_heavy_001.ogg | Impact Sounds: impactSoft_heavy_001 (wheel snaps onto hub/slot) | Kenney | https://kenney.nl/assets/impact-sounds | CC0 (license on the page; Kenney packs also ship a CC0 License.txt) | 2026-10-31 |
| Assets/Audio/SFX/impactSoft_medium_000.ogg | Impact Sounds: impactSoft_medium_000 (wheel rubber bump) | Kenney | https://kenney.nl/assets/impact-sounds | CC0 (license on the page; Kenney packs also ship a CC0 License.txt) | 2026-10-31 |
| Assets/Audio/SFX/click_002.ogg | Interface Sounds: click_002 (release button click) | Kenney | https://kenney.nl/assets/interface-sounds | CC0 (license on the page; Kenney packs also ship a CC0 License.txt) | 2026-10-31 |
| Assets/Audio/SFX/error_006.ogg | Interface Sounds: error_006 (UNSAFE release buzzer) | Kenney | https://kenney.nl/assets/interface-sounds | CC0 (license on the page; Kenney packs also ship a CC0 License.txt) | 2026-10-31 |
| Assets/Audio/SFX/confirmation_001.ogg | Interface Sounds: confirmation_001 (release light green beep) | Kenney | https://kenney.nl/assets/interface-sounds | CC0 (license on the page; Kenney packs also ship a CC0 License.txt) | 2026-10-31 |
| Assets/Audio/SFX/bong_001.ogg | Interface Sounds: bong_001 (stop finished chime) | Kenney | https://kenney.nl/assets/interface-sounds | CC0 (license on the page; Kenney packs also ship a CC0 License.txt) | 2026-10-31 |
| Assets/Audio/Ambience/crowd_shouting_0.ogg | Crowd shouting/speaking ambience (grandstand crowd, played quiet + low-passed) | starninjas | https://opengameart.org/content/crowd-shoutingspeaking-ambience | CC0 (license on the page) | 2026-10-31 |

## Original (made for this project)
| Project path | Asset | Made with | Source file | Date added |
|---|---|---|---|---|
| Assets/Models/F1Car/ (11 FBX + F1_Palette.png) | F1 car: chassis, one-mesh LOD car for other teams (F1_Car_LOD, 2026-11-01), front/rear wheels (slick + grooved rain), high/low/damaged front wings, high/low rear wings | Blender Python script written with Claude | ArtSource/build_f1_car.py, ArtSource/F1Car.blend | 2026-10-24 (rain tyres, damaged wing 2026-10-29; separate wheel Nut 2026-10-31) |
| Assets/Models/PitProps/ (7 FBX) | Wheel gun (StatusLight ring added 2026-10-31), front jack, rear jack, tyre rack, release light, tyre wall, used-tyre cart | Blender Python script written with Claude | ArtSource/build_f1_car.py, ArtSource/F1Car.blend | 2026-10-29 |
| Assets/Models/PitProps/ (8 more FBX) | Pit console (BOX buttons), rear wing setup stand, flap wrench, 3 sidepod debris pieces, used-tyre return bay, safety car | Blender Python script written with Claude | ArtSource/build_f1_car.py, ArtSource/F1Car.blend | 2026-11-16 |
| Assets/Models/F1Car/ + PitProps/WheelGun.fbx (remodelled) | Wheels with spoked rims, lugged wheel nut, detailed wheel gun; car detail: driver, steering wheel, sidepod inlets and louvres, bargeboards, brake discs and calipers | Blender Python script written with Claude | ArtSource/build_f1_car.py, ArtSource/F1Car.blend | 2026-11-16 |
| Assets/Models/Environment/Props/ (15 FBX) | Garage: air-line boom, tool chest, telemetry desk, nose rack, tyre blanket cart, helmet shelf. Track: start-light gantry, speed limit sign, pit entry sign, tyre barrier 4 m, marshal post, camera tower, crowd flags A/B/C | Blender Python script written with Claude | ArtSource/build_props.py, ArtSource/EnvironmentProps.blend | 2026-11-16 |
| Assets/Models/Environment/Props/ (17 more FBX) | Pit building upper floor A/B, footbridge, backdrop hills ring, tree cluster, skyline; static figures (4 crew poses, 2 engineers, marshal); floodlight tower, sponsor board 6 m, podium, trophy | Blender Python script written with Claude | ArtSource/build_props.py, ArtSource/EnvironmentProps.blend | 2026-11-16 |
| Assets/Models/PitProps/ (refreshed + 3 new) | More detailed jacks, tyre rack, used-tyre cart, release light and tyre wall (top tyres show real rims); pit console ASK button; strategy screen stand, briefing board, wrist display | Blender Python script written with Claude | ArtSource/build_f1_car.py, ArtSource/F1Car.blend | 2026-11-16 |
| Assets/Models/F1Car/Driver_Helmet_Car1.fbx, Driver_Helmet_Car2.fbx | Per-driver helmet designs | Blender Python script written with Claude | ArtSource/build_f1_car.py | 2026-11-16 |
| Assets/Models/Environment/ (8 FBX + ENV_Palette.png) | Pit-lane environment: garage module (open + closed), pit wall 4 m, timing stand, track wall 4 m, grandstand 10 m bays A/B with seated crowd + far bay with block crowd (trimmed for Quest 2026-11-01) | Blender Python script written with Claude | ArtSource/build_environment.py, ArtSource/Environment.blend | 2026-11-01 |
| Assets/Models/F1Car/Materials/ | Palette, tyre compound, release-lamp and gun status-light (Amber/Orange, 2026-10-31) materials, F1_Team_Blue/Green/Red/Orange/Yellow for the LOD car (2026-10-31) | Created by Assets/Editor/F1CarSetup.cs | – | 2026-10-29 |
| Assets/Models/Environment/Materials/ | ENV_Palette, ENV_Glow (baked emissive), ENV_Team_Blue/Green/Red/Orange/Yellow, ENV_Palette_Garage / ENV_Glow_Garage (our garage's copies, 2026-11-01) | Created by Assets/Editor/F1CarSetup.cs | – | 2026-10-31 |
| Assets/Editor/F1CarSetup.cs | Import/material/prefab setup script for the car, pit props and environment | Written with Claude | – | 2026-10-24 (updated 2026-10-29, environment 2026-10-31) |
| Assets/Audio/SFX/gun_whine_loop.wav, gun_brrap.wav | Wheel gun running loop + nut-done "brrap" | Python (numpy + wave) script written with Claude | ArtSource/Audio/generate_sfx.py | 2026-10-31 |
| Assets/Audio/SFX/engine_limiter_loop.wav | F1 pit-limiter engine loop | Python (numpy + wave) script written with Claude | ArtSource/Audio/generate_sfx.py | 2026-10-31 |
| Assets/Audio/Ambience/rain_loop.wav | Rain loop (hiss + patter + drop ticks, 7 s seamless) | Python (numpy + wave) script written with Claude | ArtSource/Audio/generate_sfx.py | 2026-11-15 |
| Assets/Audio/Voice/vo_*.wav (61 lines, not vo_beep; wing_low / wing_high, 7 sc_* safety car lines and 8 crew task lines added 2026-11-26, used_set / last_set 2026-11-27) | PLACEHOLDER race engineer radio lines (list in Docs/VoiceLines.md); to be replaced by Tyler's own recordings | placeholder, generated with Windows TTS (System.Speech, voice "Microsoft David Desktop") on this machine by a PowerShell script written with Claude | ArtSource/Voice/generate_placeholder_voice.ps1, ArtSource/Voice/voice_lines.tsv | 2026-11-15 |
| Assets/Audio/Voice/vo_beep.wav | Radio beep / squelch before each message | Python (numpy + wave) script written with Claude | ArtSource/Voice/generate_beep.py | 2026-11-15 |
| Assets/Audio/Voice/VoiceBank.asset | Voice line bank (id -> clip) | Created by Assets/Editor/VoiceLineTools.cs | – | 2026-11-15 |
| Assets/Materials/PitStop/M_Rain.mat | Rain streak material (URP Particles/Unlit, transparent) | Created by Assets/Editor/WeatherBuilder.cs | – | 2026-11-15 |
| Assets/Materials/PitStop/M_ScreenVertexColour.mat, Assets/Settings/RaceTuning.asset | Screen mesh material (map, standings) and the race tuning asset | Created by Assets/Editor/RaceBuilder.cs | – | 2026-11-14 |
| Assets/Audio/SFX/jack_rattle_loop.wav | Jack rolling rattle loop | Python (numpy + wave) script written with Claude | ArtSource/Audio/generate_sfx.py | 2026-10-31 |
| Assets/Audio/Ambience/track_distant_loop.wav | Distant track noise loop | Python (numpy + wave) script written with Claude | ArtSource/Audio/generate_sfx.py | 2026-10-31 |
| Assets/Audio/PitStop.mixer | Audio mixer (Master > SFX, Car, Ambience, Voice with radio band-pass; Voice added 2026-11-15) | Created by Assets/Editor/PitAudioSetup.cs | – | 2026-10-31 |
