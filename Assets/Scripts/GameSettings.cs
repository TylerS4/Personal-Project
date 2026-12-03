using System;
using UnityEngine;

/// <summary>
/// Every player setting in one place, saved in PlayerPrefs. Loaded before the first scene loads, so systems can read
/// it in Awake/Start. Setting a property saves it and raises <see cref="Changed"/> (with the setting's name); systems
/// subscribe and re-apply. Defaults = the game's behaviour before the Options menu existed.
/// </summary>
public static class GameSettings
{
    public enum TurnMode { Snap, Smooth }
    public enum Hand { Left, Right }
    public enum Level { Off, Low, High }                 // comfort vignette
    public enum Assist { Off, Normal, Easy }             // wheel gun engage help
    public enum Speed { Slow, Normal, Fast }             // continuous move

    /// <summary>Raised after any setting changes; the argument is the property name (or "All" after load/reset).</summary>
    public static event Action<string> Changed;

    // ---- AUDIO (0..1, mapped to dB by AudioSettingsApplier)
    public static float MasterVolume   { get => Get(nameof(MasterVolume), 1f);   set => Set(nameof(MasterVolume), value); }
    public static float SfxVolume      { get => Get(nameof(SfxVolume), 1f);      set => Set(nameof(SfxVolume), value); }
    public static float CarVolume      { get => Get(nameof(CarVolume), 1f);      set => Set(nameof(CarVolume), value); }
    public static float AmbienceVolume { get => Get(nameof(AmbienceVolume), 1f); set => Set(nameof(AmbienceVolume), value); }
    public static float VoiceVolume    { get => Get(nameof(VoiceVolume), 1f);    set => Set(nameof(VoiceVolume), value); }      // engineer radio

    // ---- COMFORT
    public static TurnMode Turn       { get => (TurnMode)Get(nameof(Turn), 0);   set => Set(nameof(Turn), (int)value); }
    public static int SnapAngle        { get => Get(nameof(SnapAngle), 45);       set => Set(nameof(SnapAngle), value); }
    public static float SmoothTurnSpeed { get => Get(nameof(SmoothTurnSpeed), 60f); set => Set(nameof(SmoothTurnSpeed), value); }   // deg/s
    public static bool MoveEnabled     { get => Get(nameof(MoveEnabled), 1) == 1; set => Set(nameof(MoveEnabled), value ? 1 : 0); }
    public static Speed MoveSpeed      { get => (Speed)Get(nameof(MoveSpeed), 1); set => Set(nameof(MoveSpeed), (int)value); }
    public static Level Vignette       { get => (Level)Get(nameof(Vignette), 0);  set => Set(nameof(Vignette), (int)value); }

    // ---- BODY
    public static Hand HolsterSide     { get => (Hand)Get(nameof(HolsterSide), 1); set => Set(nameof(HolsterSide), (int)value); }
    public static float HolsterHeightOffset { get => Get(nameof(HolsterHeightOffset), 0f); set => Set(nameof(HolsterHeightOffset), value); }  // m, -0.15..0.15
    public static float PlayerHeight   { get => Get(nameof(PlayerHeight), 0f);   set => Set(nameof(PlayerHeight), value); }   // m, 0 = not calibrated
    public static bool Seated          { get => Get(nameof(Seated), 0) == 1;     set => Set(nameof(Seated), value ? 1 : 0); }
    public static float SeatedOffset   { get => Get(nameof(SeatedOffset), 0.4f); set => Set(nameof(SeatedOffset), value); }   // m added to the camera
    public static Hand DominantHand    { get => (Hand)Get(nameof(DominantHand), 1); set => Set(nameof(DominantHand), (int)value); }  // turns/teleports

    // ---- GAMEPLAY
    public static bool Haptics         { get => Get(nameof(Haptics), 1) == 1;    set => Set(nameof(Haptics), value ? 1 : 0); }
    public static float HapticStrength { get => Get(nameof(HapticStrength), 1f); set => Set(nameof(HapticStrength), value); }   // 0.2..1
    // Until the player picks one in Options, the gun assist follows the difficulty (Easy -> EASY, Hard -> OFF).
    public static Assist GunAssist     { get => PlayerPrefs.HasKey(Prefix + nameof(GunAssist)) ? (Assist)Get(nameof(GunAssist), 1) : DifficultyAssist;
                                         set => Set(nameof(GunAssist), (int)value); }
    static Assist DifficultyAssist => Difficulty == 0 ? Assist.Easy : Difficulty == 2 ? Assist.Off : Assist.Normal;
    // Race difficulty: 0 Easy, 1 Normal, 2 Hard (start panel stepper; RaceTuning.difficulties).
    public static int Difficulty       { get => Get(nameof(Difficulty), 1);       set => Set(nameof(Difficulty), Mathf.Clamp(value, 0, 2)); }
    public static bool ShowDebugPanel  { get => Get(nameof(ShowDebugPanel), 1) == 1; set => Set(nameof(ShowDebugPanel), value ? 1 : 0); }

    // ---- DISPLAY
    public static float GarageLights   { get => Get(nameof(GarageLights), 1f);   set => Set(nameof(GarageLights), value); }   // 0.5..1.5
    public static float Brightness     { get => Get(nameof(Brightness), 1f);     set => Set(nameof(Brightness), value); }     // 0.8..1.2
    // Particle effects (sparks, smoke, spray...): High on PC, Low on the Quest by default (PitEffects).
    public static Level Effects        { get => (Level)Get(nameof(Effects), Application.isMobilePlatform ? 1 : 2); set => Set(nameof(Effects), (int)value); }

    // ---- derived values used by more than one system
    /// <summary>Standing holster height above the floor: 0.85 m by default, 48.6% of a calibrated height, plus the offset
    /// (10 cm lower than the first version after the 2026-12-02 playtest). HipHolster lowers it when the player crouches.</summary>
    public static float HolsterHeight => (PlayerHeight > 0.5f ? PlayerHeight * 0.486f : 0.85f) + HolsterHeightOffset;
    public static float GunEngageDistance => GunAssist == Assist.Easy ? 0.12f : GunAssist == Assist.Normal ? 0.06f : 0.06f * 0.75f;
    public static float GunEngageAngle    => GunAssist == Assist.Easy ? 45f : GunAssist == Assist.Normal ? 25f : 25f * 0.75f;

    const string Prefix = "PitStop.";
    static readonly string[] AllKeys =
    {
        nameof(MasterVolume), nameof(SfxVolume), nameof(CarVolume), nameof(AmbienceVolume), nameof(VoiceVolume), nameof(Turn),
        nameof(SnapAngle), nameof(SmoothTurnSpeed), nameof(MoveEnabled), nameof(MoveSpeed), nameof(Vignette), nameof(HolsterSide),
        nameof(HolsterHeightOffset), nameof(PlayerHeight), nameof(Seated), nameof(SeatedOffset), nameof(DominantHand),
        nameof(Haptics), nameof(HapticStrength), nameof(GunAssist), nameof(ShowDebugPanel), nameof(GarageLights), nameof(Brightness),
        nameof(Effects)    // Difficulty is a race choice on the start panel, not an Option: Reset keeps it
    };

    // PlayerPrefs is the store; nothing to cache. Loaded "before systems read them" simply means: available from the
    // first frame (PlayerPrefs needs no load step), and Changed("All") tells late subscribers nothing special.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Load() => Changed = null;    // drop subscribers left over from a previous play session (domain reload off)

    /// <summary>Back to the defaults (deletes the saved values) and tells every system.</summary>
    public static void ResetAll()
    {
        foreach (var k in AllKeys) PlayerPrefs.DeleteKey(Prefix + k);
        PlayerPrefs.Save();
        Changed?.Invoke("All");
    }

    static float Get(string key, float def) => PlayerPrefs.GetFloat(Prefix + key, def);
    static int Get(string key, int def) => PlayerPrefs.GetInt(Prefix + key, def);

    static void Set(string key, float v)
    {
        if (PlayerPrefs.HasKey(Prefix + key) && Mathf.Approximately(PlayerPrefs.GetFloat(Prefix + key), v)) return;
        PlayerPrefs.SetFloat(Prefix + key, v);
        PlayerPrefs.Save();
        Changed?.Invoke(key);
    }

    static void Set(string key, int v)
    {
        if (PlayerPrefs.HasKey(Prefix + key) && PlayerPrefs.GetInt(Prefix + key) == v) return;
        PlayerPrefs.SetInt(Prefix + key, v);
        PlayerPrefs.Save();
        Changed?.Invoke(key);
    }
}
