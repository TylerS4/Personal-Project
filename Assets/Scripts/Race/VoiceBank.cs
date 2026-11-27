using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The race engineer's radio lines: (id, clip) pairs plus the radio beep. One asset (Assets/Audio/Voice/VoiceBank.asset),
/// rebuilt by VoiceLineTools from the vo_&lt;id&gt; files, so the scene only references this asset and recordings can
/// be swapped without a scene rebuild. The id list here is the one place the ids live in code
/// (Docs/VoiceLines.md and ArtSource/Voice/voice_lines.tsv must match it).
/// </summary>
[CreateAssetMenu(menuName = "Pit Stop/Voice Bank", fileName = "VoiceBank")]
public class VoiceBank : ScriptableObject
{
    /// <summary>Every line the game may ask for. File name = "vo_" + id.</summary>
    public static readonly string[] LineIds =
    {
        "car_1", "car_2",
        "box_box", "box_next_lap", "box_this_lap", "stay_out",
        "softs", "mediums", "hards", "inters", "wets",
        "front_wing", "wing_damage",
        "your_call", "double_stack", "pit_entry",
        "rain_in_2", "rain_next_lap", "rain_now", "track_drying",
        "good_stop", "best_stop", "slow_stop", "stop_penalty", "wrong_tyres",
        "radio_check", "lights_out", "last_lap", "chequered",
        "wing_low", "wing_high",
        "sc_out", "sc_offer", "sc_boxing", "sc_staying", "sc_too_late", "sc_in", "sc_green",
        "flap_plus", "flap_minus", "clicks_1", "clicks_2", "debris_left", "debris_right", "overheating", "tyre_in_box",
        "used_set", "last_set",
        "result_podium", "result_points", "result_no_points",
        "p_1", "p_2", "p_3", "p_4", "p_5", "p_6", "p_7", "p_8", "p_9", "p_10",
    };

    [Serializable]
    public struct Line
    {
        public string id;
        public AudioClip clip;
    }

    [SerializeField] List<Line> lines = new List<Line>();
    [SerializeField] AudioClip beep;

    Dictionary<string, AudioClip> lookup;   // built on first use (not serialized)

    public AudioClip Beep => beep;
    public int Count => lines.Count;

    /// <summary>The clip for a line id, or null if the bank has none.</summary>
    public AudioClip Get(string id)
    {
        if (lookup == null)
        {
            lookup = new Dictionary<string, AudioClip>(lines.Count);
            foreach (var line in lines)
                if (line.clip != null && !string.IsNullOrEmpty(line.id)) lookup[line.id] = line.clip;
        }
        return id != null && lookup.TryGetValue(id, out var clip) ? clip : null;
    }

    /// <summary>Replaces the contents (used by the editor tool that rebuilds the bank).</summary>
    public void Set(List<Line> newLines, AudioClip newBeep)
    {
        lines = newLines;
        beep = newBeep;
        lookup = null;
    }

    void OnEnable() => lookup = null;   // asset reloaded: rebuild the lookup on the next Get
}
