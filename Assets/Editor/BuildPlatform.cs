using UnityEditor;
using UnityEngine;

/// <summary>
/// Which platform the scene is built for: PC VR (Windows, OpenXR over Quest Link; the main target since 2026-11-26) or
/// the Quest standalone fallback (Android). Decided by the active build target. The scene builder switches its
/// Quest-only savings on this (shadow trims, lightmap size, rain count, far grandstand bays, no post-processing) and
/// leaves a marker object in the scene, so a build for the other platform knows it must rebuild + re-bake first.
/// </summary>
public static class BuildPlatform
{
    public static bool IsQuest => EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android;
    public static string Name => IsQuest ? "Quest" : "PC";

    const string MarkerPrefix = "BuiltFor_";

    /// <summary>Empty object under SYSTEMS naming the platform this scene was built and baked for.</summary>
    public static void AddMarker(Transform systems)
    {
        var marker = new GameObject(MarkerPrefix + Name);
        marker.transform.SetParent(systems, false);
    }

    /// <summary>"PC" / "Quest" from the open scene's marker, or null if the scene predates the marker.</summary>
    public static string SceneBuiltFor()
    {
        var systems = GameObject.Find("--- SYSTEMS ---");
        if (systems == null) return null;
        foreach (Transform t in systems.transform)
            if (t.name.StartsWith(MarkerPrefix)) return t.name.Substring(MarkerPrefix.Length);
        return null;
    }
}
