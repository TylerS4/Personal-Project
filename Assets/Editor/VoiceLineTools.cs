using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor tools for the engineer's radio lines (Tools > Pit Stop > Voice):
/// - Generate Placeholder Clips: runs ArtSource/Voice/generate_placeholder_voice.ps1 (Windows TTS on this machine).
/// - Import Recordings: copies the developer's own recordings from ArtSource/Voice/ over the placeholders.
/// - Rebuild Voice Bank: Assets/Audio/Voice/VoiceBank.asset from every vo_&lt;id&gt; clip in that folder.
/// - Report Missing Lines: compares the clips with VoiceBank.LineIds (and the generator's voice_lines.tsv).
/// The scene only references the VoiceBank asset, so none of this needs a scene rebuild.
/// </summary>
public static class VoiceLineTools
{
    public const string VoiceFolder = "Assets/Audio/Voice";
    public const string BankPath = VoiceFolder + "/VoiceBank.asset";
    public const string RecordingsFolder = "ArtSource/Voice";                 // project root, outside Assets
    const string GeneratorScript = RecordingsFolder + "/generate_placeholder_voice.ps1";
    const string Prefix = "vo_";
    const string BeepId = "beep";
    static readonly string[] Extensions = { ".wav", ".ogg", ".mp3" };          // first one wins if a line has several

    static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);

    // ---------------------------------------------------------------- bank

    /// <summary>Creates/updates VoiceBank.asset from the vo_* clips in Assets/Audio/Voice (id = name without "vo_").</summary>
    public static VoiceBank EnsureBank()
    {
        if (!AssetDatabase.IsValidFolder(VoiceFolder)) AssetDatabase.CreateFolder("Assets/Audio", "Voice");

        var bank = AssetDatabase.LoadAssetAtPath<VoiceBank>(BankPath);
        if (bank == null)
        {
            bank = ScriptableObject.CreateInstance<VoiceBank>();
            AssetDatabase.CreateAsset(bank, BankPath);
        }

        var clips = FindClips();
        var lines = new List<VoiceBank.Line>();
        foreach (var id in VoiceBank.LineIds)                                   // known lines first, in list order
            if (clips.TryGetValue(id, out var path))
                lines.Add(new VoiceBank.Line { id = id, clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path) });
        foreach (var kv in clips)                                               // then any extra vo_ clips
            if (kv.Key != BeepId && System.Array.IndexOf(VoiceBank.LineIds, kv.Key) < 0)
                lines.Add(new VoiceBank.Line { id = kv.Key, clip = AssetDatabase.LoadAssetAtPath<AudioClip>(kv.Value) });

        AudioClip beep = clips.TryGetValue(BeepId, out var beepPath) ? AssetDatabase.LoadAssetAtPath<AudioClip>(beepPath) : null;
        if (beep == null) Debug.LogWarning("[Voice] No " + Prefix + BeepId + " clip in " + VoiceFolder + ": messages will play without the radio beep.");

        bank.Set(lines, beep);
        EditorUtility.SetDirty(bank);
        AssetDatabase.SaveAssets();
        return bank;
    }

    // id -> asset path of every vo_<id>.wav/.ogg/.mp3 directly in Assets/Audio/Voice.
    static Dictionary<string, string> FindClips()
    {
        var found = new Dictionary<string, string>();
        string folder = Path.Combine(ProjectRoot, VoiceFolder);
        if (!Directory.Exists(folder)) return found;
        foreach (var ext in Extensions)
            foreach (var file in Directory.GetFiles(folder))
            {
                string id = IdOf(file);
                if (id == null || Path.GetExtension(file).ToLowerInvariant() != ext) continue;
                if (found.ContainsKey(id)) Debug.LogWarning("[Voice] Two clips for line '" + id + "': using " + Path.GetFileName(found[id]) + ", ignoring " + Path.GetFileName(file));
                else found[id] = VoiceFolder + "/" + Path.GetFileName(file);
            }
        return found;
    }

    // "…/VO_Box_Box.WAV" -> "box_box"; null if the file isn't named like a voice clip.
    static string IdOf(string file)
    {
        string name = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
        string ext = Path.GetExtension(file).ToLowerInvariant();
        if (!name.StartsWith(Prefix) || name.Length == Prefix.Length || System.Array.IndexOf(Extensions, ext) < 0) return null;
        return name.Substring(Prefix.Length);
    }

    static bool IsKnown(string id) => id == BeepId || System.Array.IndexOf(VoiceBank.LineIds, id) >= 0;

    static void ApplyVoiceImportSettings()
    {
        foreach (var path in FindClips().Values) PitAudioSetup.ApplyImportSettings(path);   // mono, Vorbis q0.5, Decompress On Load
    }

    // Line ids that have a real recording in ArtSource/Voice (the rest are placeholders).
    static HashSet<string> RecordedIds()
    {
        var ids = new HashSet<string>();
        string folder = Path.Combine(ProjectRoot, RecordingsFolder);
        if (!Directory.Exists(folder)) return ids;
        foreach (var file in Directory.GetFiles(folder))
        {
            string id = IdOf(file);
            if (id != null && IsKnown(id)) ids.Add(id);
        }
        return ids;
    }

    // ---------------------------------------------------------------- menus

    [MenuItem("Tools/Pit Stop/Voice/Rebuild Voice Bank")]
    public static void RebuildBank()
    {
        AssetDatabase.Refresh();
        ApplyVoiceImportSettings();
        var bank = EnsureBank();
        Debug.Log("[Voice] VoiceBank rebuilt: " + bank.Count + " lines" + (bank.Beep != null ? " + beep" : ", NO beep") + ".");
        ReportMissing();
    }

    [MenuItem("Tools/Pit Stop/Voice/Report Missing Lines")]
    public static void ReportMissing()
    {
        var clips = FindClips();
        var recorded = RecordedIds();
        var missing = new List<string>();
        var placeholder = new List<string>();
        foreach (var id in VoiceBank.LineIds)
        {
            if (!clips.ContainsKey(id)) missing.Add(id);
            else if (!recorded.Contains(id)) placeholder.Add(id);
        }
        var extra = new List<string>();
        foreach (var id in clips.Keys) if (!IsKnown(id)) extra.Add(id);

        string summary = "[Voice] " + VoiceBank.LineIds.Length + " lines: " + (VoiceBank.LineIds.Length - missing.Count) + " have a clip, " +
                         (VoiceBank.LineIds.Length - missing.Count - placeholder.Count) + " recorded, " + placeholder.Count + " placeholder." +
                         (clips.ContainsKey(BeepId) ? "" : " Beep MISSING.");
        if (missing.Count > 0) summary += "\nMISSING (no clip): " + string.Join(", ", missing);
        if (placeholder.Count > 0) summary += "\nStill placeholder: " + string.Join(", ", placeholder);
        if (extra.Count > 0) summary += "\nClips that are not in VoiceBank.LineIds: " + string.Join(", ", extra);
        summary += TsvMismatch();
        if (missing.Count > 0) Debug.LogWarning(summary); else Debug.Log(summary);
    }

    // The placeholder generator reads voice_lines.tsv: tell if it has drifted from VoiceBank.LineIds.
    static string TsvMismatch()
    {
        string tsv = Path.Combine(ProjectRoot, RecordingsFolder, "voice_lines.tsv");
        if (!File.Exists(tsv)) return "\n(" + RecordingsFolder + "/voice_lines.tsv not found: placeholders can't be generated.)";
        var ids = new HashSet<string>();
        foreach (var line in File.ReadAllLines(tsv))
            if (line.Trim().Length > 0 && !line.StartsWith("#")) ids.Add(line.Split('\t')[0].Trim());
        var notInTsv = new List<string>();
        foreach (var id in VoiceBank.LineIds) if (!ids.Remove(id)) notInTsv.Add(id);
        string text = "";
        if (notInTsv.Count > 0) text += "\nIn VoiceBank.LineIds but not in voice_lines.tsv: " + string.Join(", ", notInTsv);
        if (ids.Count > 0) text += "\nIn voice_lines.tsv but not in VoiceBank.LineIds: " + string.Join(", ", ids);
        return text;
    }

    [MenuItem("Tools/Pit Stop/Voice/Import Recordings")]
    public static void ImportRecordings()
    {
        string source = Path.Combine(ProjectRoot, RecordingsFolder);
        string target = Path.Combine(ProjectRoot, VoiceFolder);
        if (!Directory.Exists(source)) { Debug.LogWarning("[Voice] No folder " + RecordingsFolder + ": nothing to import."); return; }
        Directory.CreateDirectory(target);

        var imported = new List<string>();
        var ignored = new List<string>();
        var done = new HashSet<string>();
        foreach (var ext in Extensions)                                         // .wav wins over .ogg over .mp3
            foreach (var file in Directory.GetFiles(source))
            {
                if (Path.GetExtension(file).ToLowerInvariant() != ext) continue;
                string id = IdOf(file);
                if (id == null || !IsKnown(id)) { ignored.Add(Path.GetFileName(file)); continue; }
                if (!done.Add(id)) { ignored.Add(Path.GetFileName(file) + " (second file for this line)"); continue; }

                // Only one vo_<id>.* may exist: delete the old clip if its extension differs. Same extension = copy
                // over the file, which keeps the asset's GUID.
                string newName = Prefix + id + ext;
                foreach (var old in Directory.GetFiles(target))
                    if (IdOf(old) == id && Path.GetFileName(old) != newName)
                        AssetDatabase.DeleteAsset(VoiceFolder + "/" + Path.GetFileName(old));
                File.Copy(file, Path.Combine(target, newName), true);
                imported.Add(id);
            }

        AssetDatabase.Refresh();
        ApplyVoiceImportSettings();
        EnsureBank();

        var recorded = RecordedIds();
        var placeholder = new List<string>();
        foreach (var id in VoiceBank.LineIds) if (!recorded.Contains(id)) placeholder.Add(id);
        string summary = "[Voice] Imported " + imported.Count + " recording(s) from " + RecordingsFolder +
                         (imported.Count > 0 ? ": " + string.Join(", ", imported) : "") + "." +
                         "\nStill placeholder (" + placeholder.Count + "): " + (placeholder.Count > 0 ? string.Join(", ", placeholder) : "none") +
                         (recorded.Contains(BeepId) ? "" : "\nBeep: generated one (record " + Prefix + BeepId + " to replace it).");
        if (ignored.Count > 0) summary += "\nIgnored (not a known line id): " + string.Join(", ", ignored);
        Debug.Log(summary);
    }

    [MenuItem("Tools/Pit Stop/Voice/Generate Placeholder Clips")]
    public static void GeneratePlaceholders()
    {
        string script = Path.Combine(ProjectRoot, GeneratorScript);
        if (!File.Exists(script)) { Debug.LogError("[Voice] Missing " + GeneratorScript); return; }

        // Windows PowerShell + System.Speech: the clips are made on this machine. Lines that already have a recording
        // in ArtSource/Voice are skipped by the script.
        var info = new System.Diagnostics.ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + script + "\" -OutDir \"" +
                        Path.Combine(ProjectRoot, VoiceFolder) + "\"",
            WorkingDirectory = ProjectRoot,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        try
        {
            using (var process = new System.Diagnostics.Process { StartInfo = info })
            {
                var errors = new System.Text.StringBuilder();
                process.ErrorDataReceived += (_, e) => { if (e.Data != null) errors.AppendLine(e.Data); };
                process.Start();
                process.BeginErrorReadLine();
                string output = process.StandardOutput.ReadToEnd();           // the script takes a few seconds
                process.WaitForExit();
                if (process.ExitCode != 0 || errors.Length > 0)
                    Debug.LogError("[Voice] Placeholder generator failed (exit " + process.ExitCode + "):\n" + errors + "\n" + output);
                else
                    Debug.Log("[Voice] Placeholder generator:\n" + output);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError("[Voice] Could not run PowerShell (Windows only): " + e.Message);
            return;
        }
        RebuildBank();
    }
}
