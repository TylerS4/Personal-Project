using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Builds (menu or batch mode: Unity.exe -batchmode -quit -projectPath . -executeMethod BuildScript.BuildPc / BuildQuestApk):
/// - PC VR (main target): Tools > Pit Stop > Build PC -> Builds/PC/PitStopVR.exe (release) + Builds/PC/BuildReport.txt.
/// - Quest 3 fallback: Tools > Pit Stop > Build Quest APK -> development Builds/PitStopVR.apk + Builds/BuildReport.txt.
/// Each applies its platform's settings, switches the build target, and if the scene was last built for the other
/// platform (BuildPlatform marker) rebuilds and re-bakes it first (synchronous bake), so the right look always ships.
/// Reports: size + the 10 largest assets.
/// </summary>
public static class BuildScript
{
    const string ScenePath = "Assets/Scenes/PitStop_Greybox.unity";
    const string ApkPath = "Builds/PitStopVR.apk";

    [MenuItem("Tools/Pit Stop/Build PC")]
    public static void BuildPc() => BuildPcTo("Builds/PC", BuildOptions.None);

    // Same game as a development build, for headset measurements: PerfLogger logs from the start (the render counters
    // only exist in development builds) and the Unity Profiler can attach. -> Builds/PC_Dev/PitStopVR.exe
    [MenuItem("Tools/Pit Stop/Build PC (Development, perf log)")]
    public static void BuildPcDev() => BuildPcTo("Builds/PC_Dev", BuildOptions.Development);

    static void BuildPcTo(string folder, BuildOptions buildOptions)
    {
        PCSettings.Apply();
        EnsureSceneBuiltFor("PC");
        Directory.CreateDirectory(folder);
        string exe = folder + "/PitStopVR.exe";
        var options = new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = exe,
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = buildOptions,
        };
        var report = BuildPipeline.BuildPlayer(options);
        WriteReport(report, exe, folder + "/BuildReport.txt", DirectorySize(folder));
        if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    [MenuItem("Tools/Pit Stop/Build Quest APK")]
    public static void BuildQuestApk()
    {
        QuestSettings.Apply();
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        // OpenXR's Meta Quest build validation reads the group *selected* in Build Settings; if that is still Standalone
        // (no Meta Quest feature there) it throws a NullReferenceException during Preprocess Player.
        EditorUserBuildSettings.selectedBuildTargetGroup = BuildTargetGroup.Android;
        EnsureSceneBuiltFor("Quest");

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
        WriteReport(report, ApkPath, "Builds/BuildReport.txt", File.Exists(ApkPath) ? new FileInfo(ApkPath).Length : 0);
        if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    // The scene is built per platform (shadows, lightmap size, rain, grandstand bays, post-processing): rebuild + bake it
    // for this one if its marker says otherwise; else just check the bake isn't stale.
    static void EnsureSceneBuiltFor(string platform)
    {
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene(ScenePath);
        string builtFor = BuildPlatform.SceneBuiltFor();
        if (builtFor == platform) { CheckLighting(); return; }
        Debug.Log($"[Build] scene was built for {builtFor ?? "an older setup"}: rebuilding + baking for {platform} (takes a few minutes)");
        PitStopGreyboxBuilder.Build();
        Lightmapping.Bake();                                   // synchronous
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
    }

    static long DirectorySize(string dir) =>
        Directory.Exists(dir) ? new DirectoryInfo(dir).GetFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0;

    // The builder makes a new, unbaked scene: warn if the scene has no lighting data (rebuilt without baking) or the
    // lighting data is much older than the scene (edited after the bake). Fix: Tools > Pit Stop > Rebuild + Bake.
    static void CheckLighting()
    {
        const string scene = ScenePath;
        const string data = "Assets/Scenes/PitStop_Greybox/LightingData.asset";
        bool referenced = !File.ReadAllText(scene).Contains("m_LightingDataAsset: {fileID: 0}");
        if (!referenced || !File.Exists(data))
            Debug.LogWarning("[Build] PitStop_Greybox has no baked lighting (rebuilt without baking?). " +
                             "Run Tools > Pit Stop > Rebuild + Bake before building.");
        else if (File.GetLastWriteTime(scene) - File.GetLastWriteTime(data) > System.TimeSpan.FromMinutes(10))
            Debug.LogWarning("[Build] PitStop_Greybox was changed after its lighting was baked " +
                             $"({File.GetLastWriteTime(data):g}). Re-bake: Tools > Pit Stop > Bake Lighting.");
    }

    static void WriteReport(BuildReport report, string output, string reportPath, long bytes)
    {
        var s = report.summary;
        var lines = new System.Collections.Generic.List<string>
        {
            $"Result: {s.result}  errors {s.totalErrors}  warnings {s.totalWarnings}  time {s.totalTime:mm\\:ss}",
            $"Output: {output}  {bytes / (1024f * 1024f):0.0} MB",
            "Largest assets in the build:"
        };
        var assets = report.packedAssets.SelectMany(p => p.contents)
            .GroupBy(c => c.sourceAssetPath)
            .Select(g => (path: g.Key, size: g.Sum(c => (long)c.packedSize)))
            .OrderByDescending(a => a.size).Take(10);
        foreach (var (path, size) in assets) lines.Add($"  {size / 1024f,9:0.0} KB  {(string.IsNullOrEmpty(path) ? "(built-in / generated)" : path)}");
        File.WriteAllLines(reportPath, lines);
        Debug.Log("[Build] " + string.Join("\n", lines));
    }
}
