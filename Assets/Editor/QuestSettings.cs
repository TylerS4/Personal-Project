using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Quest 3 standalone settings, re-applied before every APK build (and from Tools > Pit Stop > Apply Quest Settings):
/// app name/ID, IL2CPP + ARM64, Vulkan only, ASTC, static batching, Game Activity entry point, OpenXR latency mode
/// "prioritize input polling", PitStop_Greybox as the only enabled scene, and a
/// Quest URP asset (Assets/Settings/URP_Quest.asset: MSAA 4x, HDR off, scale 1.0, no depth/opaque texture, main light
/// shadows 15 m / 1 cascade / 1024 / hard, mixed lighting on, no additional lights, intermediate texture Auto) on the
/// Android quality level.
/// OpenXR (Meta Quest feature on, OpenXR loader only) is already set up in XR Plug-in Management and is only checked.
/// </summary>
public static class QuestSettings
{
    const string ScenePath = "Assets/Scenes/PitStop_Greybox.unity";
    const string SourceUrp = "Assets/Settings/UniversalRenderPipelineAsset.asset";
    const string QuestUrp = "Assets/Settings/URP_Quest.asset";
    const string QuestRenderer = "Assets/Settings/URP_Quest_Renderer.asset";
    public const string AppId = "com.TylerSeitz.PitStopVR";

    [MenuItem("Tools/Pit Stop/Apply Quest Settings")]
    public static void Apply()
    {
        var android = NamedBuildTarget.Android;
        PlayerSettings.productName = "Pit Stop VR";
        PlayerSettings.companyName = "Tyler Seitz";
        PlayerSettings.SetApplicationIdentifier(android, AppId);
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;    // Quest minimum
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
        PlayerSettings.colorSpace = ColorSpace.Linear;
        EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
        SetStaticBatching(BuildTarget.Android, true);
        // OpenXR's Meta Quest build validation: Game Activity entry point (required for Unity 6) and input-polling latency mode.
        PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.GameActivity;
        var openXR = UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
        openXR.latencyOptimization = UnityEngine.XR.OpenXR.OpenXRSettings.LatencyOptimization.PrioritizeInputPolling;
        EditorUtility.SetDirty(openXR);

        // Only the pit stop scene is enabled (the others stay listed, off).
        var scenes = EditorBuildSettings.scenes;
        bool found = false;
        foreach (var s in scenes) { s.enabled = s.path == ScenePath; found |= s.enabled; }
        if (!found) ArrayUtility.Add(ref scenes, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes;

        AssignToAndroidQuality(EnsureQuestUrp());
        AssetDatabase.SaveAssets();
        Debug.Log("[Quest] settings applied: " + AppId + ", IL2CPP/ARM64, Vulkan, ASTC, " + QuestUrp);
    }

    // Copy of the project URP asset + renderer, tuned for Quest (re-tuned every time, so edits stay in this file).
    static UniversalRenderPipelineAsset EnsureQuestUrp()
    {
        if (AssetDatabase.LoadAssetAtPath<UniversalRendererData>(QuestRenderer) == null)
            AssetDatabase.CopyAsset("Assets/Settings/UniversalRenderPipelineAsset_Renderer.asset", QuestRenderer);
        if (AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(QuestUrp) == null)
            AssetDatabase.CopyAsset(SourceUrp, QuestUrp);
        var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(QuestRenderer);
        var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(QuestUrp);

        var r = new SerializedObject(renderer);
        r.FindProperty("m_IntermediateTextureMode").intValue = 0;     // Auto: no extra full-screen copy when not needed
        r.FindProperty("m_DepthPrimingMode").intValue = 0;            // Disabled
        r.ApplyModifiedPropertiesWithoutUndo();

        var u = new SerializedObject(urp);
        var list = u.FindProperty("m_RendererDataList");
        list.arraySize = 1;
        list.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
        u.FindProperty("m_DefaultRendererIndex").intValue = 0;
        u.FindProperty("m_MSAA").intValue = 4;
        u.FindProperty("m_SupportsHDR").boolValue = false;
        u.FindProperty("m_RenderScale").floatValue = 1f;
        u.FindProperty("m_RequireDepthTexture").boolValue = false;
        u.FindProperty("m_RequireOpaqueTexture").boolValue = false;
        u.FindProperty("m_MainLightShadowsSupported").boolValue = true;
        u.FindProperty("m_MainLightShadowmapResolution").intValue = 1024;
        u.FindProperty("m_ShadowDistance").floatValue = 15f;         // only the car + carried props cast realtime shadows now
        u.FindProperty("m_MixedLightingSupported").boolValue = true;  // Mixed sun, Subtractive baked lighting
        u.FindProperty("m_ShadowCascadeCount").intValue = 1;
        u.FindProperty("m_SoftShadowsSupported").boolValue = false;
        u.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.Disabled;   // no extra lights in the scene
        u.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
        u.FindProperty("m_UseSRPBatcher").boolValue = true;
        u.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(urp);
        EditorUtility.SetDirty(renderer);
        return urp;
    }

    // The quality level Android uses gets the Quest URP asset (other levels/platforms keep the project default).
    static void AssignToAndroidQuality(RenderPipelineAsset urp)
    {
        var q = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
        int level = -1;
        var perPlatform = q.FindProperty("m_PerPlatformDefaultQuality");
        for (int i = 0; i < perPlatform.arraySize; i++)
        {
            var e = perPlatform.GetArrayElementAtIndex(i);
            if (e.FindPropertyRelative("first").stringValue == "Android") level = e.FindPropertyRelative("second").intValue;
        }
        if (level < 0) { Debug.LogError("[Quest] no Android quality level"); return; }
        var lvl = q.FindProperty("m_QualitySettings").GetArrayElementAtIndex(level);
        lvl.FindPropertyRelative("customRenderPipeline").objectReferenceValue = urp;
        lvl.FindPropertyRelative("antiAliasing").intValue = 0;         // MSAA comes from the URP asset
        q.ApplyModifiedPropertiesWithoutUndo();
        QualitySettings.SetQualityLevel(level, true);                  // Editor Play mode = the Quest look too
    }

    // PlayerSettings has no public setter for batching; it is the same call the Player Settings window makes.
    static void SetStaticBatching(BuildTarget target, bool on)
    {
        var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
        var get = typeof(PlayerSettings).GetMethod("GetBatchingForPlatform", flags);
        var set = typeof(PlayerSettings).GetMethod("SetBatchingForPlatform", flags);
        var args = new object[] { target, 0, 0 };
        get.Invoke(null, args);
        set.Invoke(null, new object[] { target, on ? 1 : 0, args[2] });
    }
}
