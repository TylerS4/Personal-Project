using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Quest 3 APK: Tools > Pit Stop > Build Quest APK, or batch mode:
///   Unity.exe -batchmode -quit -projectPath . -executeMethod BuildScript.BuildQuestApk
/// Applies QuestSettings, switches to Android if needed, builds a development APK to Builds/PitStopVR.apk and writes a
/// short report (size + the 10 largest assets) to Builds/BuildReport.txt.
/// </summary>
public static class BuildScript
{
    const string ApkPath = "Builds/PitStopVR.apk";

    [MenuItem("Tools/Pit Stop/Build Quest APK")]
    public static void BuildQuestApk()
    {
        QuestSettings.Apply();
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        // OpenXR's Meta Quest build validation reads the group *selected* in Build Settings; if that is still Standalone
        // (no Meta Quest feature there) it throws a NullReferenceException during Preprocess Player.
        EditorUserBuildSettings.selectedBuildTargetGroup = BuildTargetGroup.Android;
        CheckLighting();

        Directory.CreateDirectory("Builds");
        var options = new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = ApkPath,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.Development,
        };
        var report = BuildPipeline.BuildPlayer(options);
        WriteReport(report);
        if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    // The builder makes a new, unbaked scene: warn if the scene has no lighting data (rebuilt without baking) or the
    // lighting data is much older than the scene (edited after the bake). Fix: Tools > Pit Stop > Rebuild + Bake.
    static void CheckLighting()
    {
        const string scene = "Assets/Scenes/PitStop_Greybox.unity";
        const string data = "Assets/Scenes/PitStop_Greybox/LightingData.asset";
        bool referenced = !File.ReadAllText(scene).Contains("m_LightingDataAsset: {fileID: 0}");
        if (!referenced || !File.Exists(data))
            Debug.LogWarning("[Build] PitStop_Greybox has no baked lighting (rebuilt without baking?). " +
                             "Run Tools > Pit Stop > Rebuild + Bake before building.");
        else if (File.GetLastWriteTime(scene) - File.GetLastWriteTime(data) > System.TimeSpan.FromMinutes(10))
            Debug.LogWarning("[Build] PitStop_Greybox was changed after its lighting was baked " +
                             $"({File.GetLastWriteTime(data):g}). Re-bake: Tools > Pit Stop > Bake Lighting.");
    }

    static void WriteReport(BuildReport report)
    {
        var s = report.summary;
        var lines = new System.Collections.Generic.List<string>
        {
            $"Result: {s.result}  errors {s.totalErrors}  warnings {s.totalWarnings}  time {s.totalTime:mm\\:ss}",
            $"APK: {s.outputPath}  {(File.Exists(ApkPath) ? new FileInfo(ApkPath).Length / (1024f * 1024f) : 0):0.0} MB",
            "Largest assets in the build:"
        };
        var assets = report.packedAssets.SelectMany(p => p.contents)
            .GroupBy(c => c.sourceAssetPath)
            .Select(g => (path: g.Key, size: g.Sum(c => (long)c.packedSize)))
            .OrderByDescending(a => a.size).Take(10);
        foreach (var (path, size) in assets) lines.Add($"  {size / 1024f,9:0.0} KB  {(string.IsNullOrEmpty(path) ? "(built-in / generated)" : path)}");
        File.WriteAllLines("Builds/BuildReport.txt", lines);
        Debug.Log("[Build] " + string.Join("\n", lines));
    }
}
