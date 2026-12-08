using UnityEngine;

/// <summary>
/// PC build only: opens the desktop mirror window at 1920 x 1080 (windowed) so it can be recorded for the demo video.
/// Windows remembers the last window size per app, so a smaller size from an older build would otherwise stick.
/// The headset image is unaffected; this is only the copy on the monitor.
/// </summary>
public static class MirrorWindow
{
    const int Width = 1920, Height = 1080;

#if UNITY_STANDALONE && !UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void SetSize()
    {
        if (Screen.fullScreenMode == FullScreenMode.Windowed && (Screen.width != Width || Screen.height != Height))
            Screen.SetResolution(Width, Height, FullScreenMode.Windowed);
    }
#endif
}
