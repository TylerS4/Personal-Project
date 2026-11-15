using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// AUDIO settings -> PitStop.mixer. Each group's exposed volume ("MasterVolume", "SFXVolume", "CarVolume",
/// "AmbienceVolume", "VoiceVolume", set up by PitAudioSetup) = the group's own mixed level + the slider in dB. The slider maps 0..1 on
/// a log curve (20 log10), 0 = -80 dB (silent), so 100% keeps the mix exactly as it was.
/// </summary>
public class AudioSettingsApplier : MonoBehaviour
{
    [SerializeField] AudioMixer mixer;

    static readonly string[] Params = { "MasterVolume", "SFXVolume", "CarVolume", "AmbienceVolume", "VoiceVolume" };
    readonly float[] baseDb = new float[Params.Length];

    void Awake()
    {
        for (int i = 0; i < Params.Length; i++)
        {
            mixer.ClearFloat(Params[i]);                       // the mixer asset's own level
            mixer.GetFloat(Params[i], out baseDb[i]);
        }
    }

    void OnEnable()
    {
        GameSettings.Changed += OnChanged;
        Apply();
    }

    void OnDisable() => GameSettings.Changed -= OnChanged;

    void OnChanged(string key) => Apply();

    // Mixer values set before the first frame can be ignored; set them again in Start.
    void Start() => Apply();

    void Apply()
    {
        Set(0, GameSettings.MasterVolume);
        Set(1, GameSettings.SfxVolume);
        Set(2, GameSettings.CarVolume);
        Set(3, GameSettings.AmbienceVolume);
        Set(4, GameSettings.VoiceVolume);
    }

    void Set(int i, float volume01) => mixer.SetFloat(Params[i], Mathf.Max(-80f, baseDb[i] + ToDb(volume01)));

    public static float ToDb(float volume01) => volume01 <= 0.0001f ? -80f : 20f * Mathf.Log10(volume01);

    public float CurrentDb(int i) => mixer.GetFloat(Params[i], out var v) ? v : float.NaN;
}
