using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Audio helpers for the scene builder: Quest-friendly import settings for everything in Assets/Audio, the mixer
/// Assets/Audio/PitStop.mixer (Master > SFX, Car, Ambience) and a helper that adds a routed AudioSource.
/// Unity has no public API to create an AudioMixer, so the mixer is made through the editor's own (internal)
/// AudioMixerController, the same code path as Create > Audio Mixer.
/// </summary>
public static class PitAudioSetup
{
    public const string AudioFolder = "Assets/Audio";
    public const string MixerPath = AudioFolder + "/PitStop.mixer";
    static readonly string[] Groups = { "SFX", "Car", "Ambience" };   // "Voice" later

    // Short SFX: Vorbis, decompressed on load. Loops: compressed in memory. Long ambience: streamed.
    // 3D sounds (everything in SFX + the mono track bed) forced to mono.
    [MenuItem("Tools/Pit Stop/Apply Audio Import Settings")]
    public static void ApplyImportSettings()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            bool ambience = path.Contains("/Ambience/");
            bool loop = path.Contains("_loop");

            var s = importer.defaultSampleSettings;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.6f;
            s.loadType = ambience ? AudioClipLoadType.Streaming
                       : loop ? AudioClipLoadType.CompressedInMemory
                       : AudioClipLoadType.DecompressOnLoad;
            s.preloadAudioData = !ambience;
            importer.defaultSampleSettings = s;
            importer.forceToMono = !ambience || path.Contains("track_");
            importer.loadInBackground = ambience;
            importer.SaveAndReimport();
        }
    }

    /// <summary>The PitStop mixer, created with its groups if it doesn't exist yet.</summary>
    public static AudioMixer EnsureMixer()
    {
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        if (mixer != null) return mixer;

        var controllerType = typeof(Editor).Assembly.GetType("UnityEditor.Audio.AudioMixerController");
        const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        var controller = controllerType.GetMethod("CreateMixerControllerAtPath", any).Invoke(null, new object[] { MixerPath });
        var master = controllerType.GetProperty("masterGroup", any).GetValue(controller);
        foreach (var name in Groups)
        {
            var group = controllerType.GetMethod("CreateNewGroup", any).Invoke(controller, new object[] { name, false });
            controllerType.GetMethod("AddChildToParent", any).Invoke(controller, new[] { group, master });
        }
        EditorUtility.SetDirty((Object)controller);
        AssetDatabase.SaveAssets();
        return AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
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
