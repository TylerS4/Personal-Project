using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Audio helpers for the scene builder: Quest-friendly import settings for everything in Assets/Audio, the mixer
/// Assets/Audio/PitStop.mixer (Master > SFX, Car, Ambience, Voice; Voice has a radio band-pass) and a helper that
/// adds a routed AudioSource.
/// Unity has no public API to create an AudioMixer, so the mixer is made through the editor's own (internal)
/// AudioMixerController, the same code path as Create > Audio Mixer.
/// </summary>
public static class PitAudioSetup
{
    public const string AudioFolder = "Assets/Audio";
    public const string MixerPath = AudioFolder + "/PitStop.mixer";
    public const string VoiceFolder = AudioFolder + "/Voice";
    static readonly string[] Groups = { "SFX", "Car", "Ambience", "Voice" };

    // Radio sound of the Voice group: band-pass 500 Hz .. 3 kHz + a little distortion (set VoiceDistortion to 0 for none).
    const float VoiceHighpassHz = 500f, VoiceLowpassHz = 3000f, VoiceDistortion = 0.2f;

    const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

    // Short SFX: Vorbis, decompressed on load. Loops: compressed in memory. Long ambience: streamed.
    // 3D sounds (everything in SFX + the mono track bed) forced to mono.
    // Radio voice (Assets/Audio/Voice): mono, Vorbis q0.5, decompressed on load (short fragments).
    [MenuItem("Tools/Pit Stop/Apply Audio Import Settings")]
    public static void ApplyImportSettings()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioFolder }))
            ApplyImportSettings(AssetDatabase.GUIDToAssetPath(guid));
    }

    /// <summary>Import settings for one clip under Assets/Audio (also used by VoiceLineTools for the voice clips).</summary>
    public static void ApplyImportSettings(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null) return;
        bool ambience = path.Contains("/Ambience/");
        bool voice = path.Contains("/Voice/");
        bool loop = path.Contains("_loop");

        var s = importer.defaultSampleSettings;
        s.compressionFormat = AudioCompressionFormat.Vorbis;
        s.quality = voice ? 0.5f : 0.6f;
        s.loadType = ambience ? AudioClipLoadType.Streaming
                   : loop ? AudioClipLoadType.CompressedInMemory
                   : AudioClipLoadType.DecompressOnLoad;
        s.preloadAudioData = !ambience;
        importer.defaultSampleSettings = s;
        importer.forceToMono = !ambience || path.Contains("track_");
        importer.loadInBackground = ambience;
        importer.SaveAndReimport();
    }

    static bool mixerChecked;   // groups + voice effects are checked once per domain load (EnsureMixer is called a lot)

    /// <summary>
    /// The PitStop mixer, created if it doesn't exist yet. Missing groups are added to an existing mixer (that is how
    /// "Voice" gets into the mixer made before the radio existed) and the Voice group gets its radio effects.
    /// Safe to re-run: groups and effects that are already there are left alone (so is hand tuning in the mixer window).
    /// </summary>
    public static AudioMixer EnsureMixer()
    {
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        if (mixer != null && mixerChecked) return mixer;

        var controllerType = typeof(Editor).Assembly.GetType("UnityEditor.Audio.AudioMixerController");
        // In the editor the AudioMixer asset is an AudioMixerController.
        object controller = mixer != null ? mixer
            : controllerType.GetMethod("CreateMixerControllerAtPath", Any).Invoke(null, new object[] { MixerPath });
        mixer = (AudioMixer)controller;
        var master = controllerType.GetProperty("masterGroup", Any).GetValue(controller);
        bool changed = false;
        foreach (var name in Groups)
        {
            if (mixer.FindMatchingGroups("Master/" + name).Length > 0) continue;   // already there
            var group = controllerType.GetMethod("CreateNewGroup", Any).Invoke(controller, new object[] { name, false });
            controllerType.GetMethod("AddChildToParent", Any).Invoke(controller, new[] { group, master });
            changed = true;
        }
        changed |= EnsureVoiceEffects(mixer);
        mixerChecked = true;
        if (changed)
        {
            EditorUtility.SetDirty(mixer);
            AssetDatabase.SaveAssets();
        }
        return AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
    }

    // ---------------------------------------------------------------- radio effects on the Voice group

    /// <summary>
    /// Radio band-pass on Master/Voice: "Highpass" 500 Hz + "Lowpass" 3 kHz (+ "Distortion"), added the way the mixer
    /// window's "Add effect" menu does it (internal API: new AudioMixerEffectController(name), group.InsertEffect,
    /// AddObjectToAsset, PreallocateGUIDs). An effect that is already on the group is not touched. Never throws:
    /// if the internal API has changed, it logs a warning that says what to add by hand. Returns true if it changed
    /// the mixer.
    /// </summary>
    static bool EnsureVoiceEffects(AudioMixer mixer)
    {
        bool changed = false;
        try
        {
            var groups = mixer.FindMatchingGroups("Master/Voice");
            if (groups.Length == 0) { Debug.LogWarning("[PitStop] Mixer has no Voice group: radio effects not added."); return false; }
            changed |= EnsureEffect(mixer, groups[0], "Highpass", "Cutoff freq", VoiceHighpassHz);
            changed |= EnsureEffect(mixer, groups[0], "Lowpass", "Cutoff freq", VoiceLowpassHz);
            if (VoiceDistortion > 0f) changed |= EnsureEffect(mixer, groups[0], "Distortion", "Level", VoiceDistortion);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[PitStop] Could not add the radio effects to the Voice mixer group (" + Inner(e).Message +
                             "). Add them by hand in the Audio Mixer window: Voice > Add Effect > Highpass (500 Hz) and Lowpass (3000 Hz).");
        }
        return changed;
    }

    // Adds one effect to the end of the group's chain and sets one parameter in every snapshot. False if it was there.
    static bool EnsureEffect(AudioMixer mixer, AudioMixerGroup group, string effectName, string parameter, float value)
    {
        var editorAsm = typeof(Editor).Assembly;
        var effectType = editorAsm.GetType("UnityEditor.Audio.AudioMixerEffectController");
        var groupType = editorAsm.GetType("UnityEditor.Audio.AudioMixerGroupController");
        var controllerType = editorAsm.GetType("UnityEditor.Audio.AudioMixerController");
        var effectNameProp = effectType.GetProperty("effectName", Any);

        var effects = (System.Array)groupType.GetProperty("effects", Any).GetValue(group);
        foreach (var existing in effects)
            if (existing != null && (string)effectNameProp.GetValue(existing) == effectName) return false;   // already there

        // Unknown effect name (renamed in a future Unity)? Stop before creating a broken effect.
        var definitions = editorAsm.GetType("UnityEditor.Audio.MixerEffectDefinitions");
        var exists = definitions != null ? definitions.GetMethod("EffectExists", Any) : null;
        if (exists != null && !(bool)exists.Invoke(null, new object[] { effectName }))
            throw new System.Exception("the mixer has no effect called '" + effectName + "'");

        var effect = System.Activator.CreateInstance(effectType, Any, null, new object[] { effectName }, null);
        Method(groupType, "InsertEffect", 2).Invoke(group, new object[] { effect, effects.Length });
        AssetDatabase.AddObjectToAsset((Object)effect, mixer);
        Method(effectType, "PreallocateGUIDs", 0).Invoke(effect, null);

        // Parameter value, in every snapshot (the mixer has one). A failure here keeps the effect at its default.
        try
        {
            var set = Method(effectType, "SetValueForParameter", 4);   // (controller, snapshot, parameterName, value)
            var snapshots = (System.Array)controllerType.GetProperty("snapshots", Any).GetValue(mixer);
            foreach (var snapshot in snapshots) set.Invoke(effect, new object[] { mixer, snapshot, parameter, value });
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[PitStop] Voice mixer effect '" + effectName + "' was added but its '" + parameter +
                             "' could not be set to " + value + " (" + Inner(e).Message + "). Set it in the Audio Mixer window.");
        }
        return true;
    }

    // A method by name and parameter count (GetMethod(name) throws when there are overloads).
    static MethodInfo Method(System.Type type, string name, int parameterCount)
    {
        foreach (var m in type.GetMethods(Any))
            if (m.Name == name && m.GetParameters().Length == parameterCount) return m;
        throw new System.MissingMethodException(type.Name, name);
    }

    static System.Exception Inner(System.Exception e) => e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;

    /// <summary>
    /// Exposes each group's volume as a mixer parameter "&lt;Group&gt;Volume" (MasterVolume, SFXVolume, CarVolume,
    /// AmbienceVolume, VoiceVolume) for the Options menu. Same internal API as the mixer window's "Expose to script". Safe to re-run.
    /// </summary>
    public static void EnsureExposedVolumes()
    {
        var mixer = EnsureMixer();
        const BindingFlags any = Any;
        var editorAsm = typeof(Editor).Assembly;
        var controllerType = editorAsm.GetType("UnityEditor.Audio.AudioMixerController");
        var groupType = editorAsm.GetType("UnityEditor.Audio.AudioMixerGroupController");
        var pathType = editorAsm.GetType("UnityEditor.Audio.AudioGroupParameterPath");
        var exposedProp = controllerType.GetProperty("exposedParameters", any);

        foreach (var name in new[] { "Master", "SFX", "Car", "Ambience", "Voice" })
        {
            string param = name + "Volume";
            if (mixer.GetFloat(param, out _)) continue;   // already exposed
            var group = mixer.FindMatchingGroups(name == "Master" ? "Master" : "Master/" + name)[0];
            var guid = groupType.GetMethod("GetGUIDForVolume", any).Invoke(group, null);
            var path = System.Activator.CreateInstance(pathType, group, guid);
            controllerType.GetMethod("AddExposedParameter", any).Invoke(mixer, new[] { path });

            // The new parameter gets a default name: rename the entry with this GUID.
            var list = (System.Array)exposedProp.GetValue(mixer);
            for (int i = 0; i < list.Length; i++)
            {
                var entry = list.GetValue(i);
                var guidField = entry.GetType().GetField("guid");
                if (!guidField.GetValue(entry).Equals(guid)) continue;
                entry.GetType().GetField("name").SetValue(entry, param);
                list.SetValue(entry, i);
            }
            exposedProp.SetValue(mixer, list);
        }
        EditorUtility.SetDirty(mixer);
        AssetDatabase.SaveAssets();
    }

    public static AudioMixerGroup Group(string name) => EnsureMixer().FindMatchingGroups("Master/" + name)[0];

    public static AudioClip Clip(string fileName)
    {
        foreach (var guid in AssetDatabase.FindAssets(System.IO.Path.GetFileNameWithoutExtension(fileName) + " t:AudioClip", new[] { AudioFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileName(path) == fileName) return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        throw new System.Exception("[PitStop] Missing audio clip: " + fileName);
    }

    /// <summary>AudioSource routed to a mixer group. spatial 1 = 3D (log rolloff between min and max distance).</summary>
    public static AudioSource AddSource(GameObject go, string group, float minDistance, float maxDistance,
                                        float spatial = 1f, AudioClip loopClip = null, float volume = 1f, float doppler = 0f)
    {
        var src = go.AddComponent<AudioSource>();
        src.outputAudioMixerGroup = Group(group);
        src.playOnAwake = loopClip != null;
        src.loop = loopClip != null;
        src.clip = loopClip;
        src.volume = volume;
        src.spatialBlend = spatial;
        src.minDistance = minDistance;
        src.maxDistance = maxDistance;
        src.rolloffMode = AudioRolloffMode.Logarithmic;
        src.dopplerLevel = doppler;
        return src;
    }
}
