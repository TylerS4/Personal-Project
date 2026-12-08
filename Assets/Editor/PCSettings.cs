using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;

/// <summary>
/// PC VR settings (main target since 2026-11-26: Windows, OpenXR, Quest 3 over Link on an RTX 4070 Ti), re-applied by
/// Tools > Pit Stop > Apply PC Settings and before every PC build. Every value is set here, so switching back and forth
/// with Apply Quest Settings never leaves the other platform's values behind.
/// - Windows Standalone x64, Mono backend (builds fast and needs no extra Editor module; IL2CPP would need the Windows
///   IL2CPP module and only helps CPU-bound games, which this isn't on a 4070 Ti), Direct3D 11 only (the most mature
///   graphics API for OpenXR on Windows; D3D12 support is newer), linear colour, static batching.
/// - OpenXR loader for Standalone, Single Pass Instanced, interaction profiles Oculus Touch + Meta Quest Touch Plus
///   (Quest 3 controllers) with Valve Index and HP Reverb G2 as spares.
/// - Assets/Settings/URP_PC.asset + URP_PC_Renderer (SSAO feature) on the Standalone quality level (Ultra), which the
///   Editor's Play mode then uses too: MSAA 4x, HDR, scale 1.0 (Link does its own supersampling), soft main light
///   shadows, 2 cascades, 40 m, 2048 map. Post-processing (tonemapping, mild bloom, slight colour) is a global Volume the
///   scene builder adds on PC.
/// The scene itself is built per platform (BuildPlatform): after switching, Rebuild + Bake.
/// </summary>
public static class PCSettings
{
    const string SourceUrp = "Assets/Settings/UniversalRenderPipelineAsset.asset";
    const string SourceRenderer = "Assets/Settings/UniversalRenderPipelineAsset_Renderer.asset";
    public const string PcUrp = "Assets/Settings/URP_PC.asset";
    const string PcRenderer = "Assets/Settings/URP_PC_Renderer.asset";

    [MenuItem("Tools/Pit Stop/Apply PC Settings")]
    public static void Apply()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
        EditorUserBuildSettings.selectedBuildTargetGroup = BuildTargetGroup.Standalone;

        var standalone = NamedBuildTarget.Standalone;
        PlayerSettings.productName = "Pit Stop VR";
        PlayerSettings.companyName = "Tyler Seitz";
        PlayerSettings.SetScriptingBackend(standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;      // the mirror window on the desktop
        PlayerSettings.defaultScreenWidth = 1920;                     // 1080p so the mirror can be recorded (MirrorWindow)
        PlayerSettings.defaultScreenHeight = 1080;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.enableFrameTimingStats = true;                 // CPU / GPU frame times for PerfLogger
        PlayerSettings.runInBackground = true;                        // keep rendering to the headset when the window loses focus
        SetStaticBatching(BuildTarget.StandaloneWindows64, true);

        SetUpOpenXR();
        AssignToStandaloneQuality(EnsurePcUrp());
        AssetDatabase.SaveAssets();
        Debug.Log("[PC] settings applied: Windows x64, Mono, D3D11, OpenXR (Touch / Touch Plus / Index / Reverb G2), " + PcUrp);
    }

    // OpenXR loader on for Standalone (the only loader), Single Pass Instanced, the controller profiles.
    static void SetUpOpenXR()
    {
        var perTarget = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
        if (perTarget == null || perTarget.Manager == null)
            Debug.LogError("[PC] no XR settings for Standalone: open Project Settings > XR Plug-in Management once");
        else
        {
            XRPackageMetadataStore.AssignLoader(perTarget.Manager, typeof(OpenXRLoader).FullName, BuildTargetGroup.Standalone);
            perTarget.InitManagerOnStart = true;
            EditorUtility.SetDirty(perTarget);
        }

        var openXR = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Standalone);
        openXR.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
        foreach (var feature in openXR.GetFeatures())
        {
            if (feature is OculusTouchControllerProfile || feature is MetaQuestTouchPlusControllerProfile ||
                feature is ValveIndexControllerProfile || feature is HPReverbG2ControllerProfile)
            {
                feature.enabled = true;
                EditorUtility.SetDirty(feature);
            }
        }
        EditorUtility.SetDirty(openXR);
    }

    // Copy of the project URP asset + renderer, tuned for the PC (re-tuned every time, so edits stay in this file).
    static UniversalRenderPipelineAsset EnsurePcUrp()
    {
        if (AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PcRenderer) == null) AssetDatabase.CopyAsset(SourceRenderer, PcRenderer);
        if (AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PcUrp) == null) AssetDatabase.CopyAsset(SourceUrp, PcUrp);
        var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PcRenderer);
        var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PcUrp);

        // Subtle SSAO (contact shadows under props and in corners) as a renderer feature, added once.
        ScreenSpaceAmbientOcclusion ssao = null;
        foreach (var f in renderer.rendererFeatures) if (f is ScreenSpaceAmbientOcclusion s) ssao = s;
        if (ssao == null)
        {
            ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
            ssao.name = "SSAO";
            AssetDatabase.AddObjectToAsset(ssao, renderer);
            var rso = new SerializedObject(renderer);
            var features = rso.FindProperty("m_RendererFeatures");
            features.arraySize++;
            features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = ssao;
            var map = rso.FindProperty("m_RendererFeatureMap");
            map.arraySize++;
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out _, out long localId);
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            rso.ApplyModifiedPropertiesWithoutUndo();
        }
        var sso = new SerializedObject(ssao);
        sso.FindProperty("m_Settings.Intensity").floatValue = 1.2f;   // URP default 3 is strong; subtle
        sso.FindProperty("m_Settings.Radius").floatValue = 0.12f;     // m (default 0.035): visible under props and in corners
        sso.FindProperty("m_Settings.Downsample").boolValue = true;
        sso.FindProperty("m_Settings.DirectLightingStrength").floatValue = 0.25f;
        sso.ApplyModifiedPropertiesWithoutUndo();
        ssao.SetActive(true);

        var r = new SerializedObject(renderer);
        r.FindProperty("m_IntermediateTextureMode").intValue = 1;     // Always (post-processing + SSAO use it anyway)
        r.ApplyModifiedPropertiesWithoutUndo();

        var u = new SerializedObject(urp);
        var list = u.FindProperty("m_RendererDataList");
        list.arraySize = 1;
        list.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
        u.FindProperty("m_DefaultRendererIndex").intValue = 0;
        u.FindProperty("m_MSAA").intValue = 4;
        u.FindProperty("m_SupportsHDR").boolValue = true;
        u.FindProperty("m_RenderScale").floatValue = 1f;
        u.FindProperty("m_RequireDepthTexture").boolValue = false;
        u.FindProperty("m_RequireOpaqueTexture").boolValue = false;
        u.FindProperty("m_MainLightShadowsSupported").boolValue = true;
        u.FindProperty("m_MainLightShadowmapResolution").intValue = 2048;
        u.FindProperty("m_ShadowDistance").floatValue = 40f;
        u.FindProperty("m_ShadowCascadeCount").intValue = 2;
        u.FindProperty("m_SoftShadowsSupported").boolValue = true;
        u.FindProperty("m_MixedLightingSupported").boolValue = true;
        u.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
        u.FindProperty("m_UseSRPBatcher").boolValue = true;
        u.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(urp);
        EditorUtility.SetDirty(renderer);
        return urp;
    }

    // The quality level Standalone uses gets the PC URP asset; the Editor switches to it (Play mode = the PC look).
    static void AssignToStandaloneQuality(RenderPipelineAsset urp)
    {
        var q = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
        int level = -1;
        var perPlatform = q.FindProperty("m_PerPlatformDefaultQuality");
        for (int i = 0; i < perPlatform.arraySize; i++)
        {
            var e = perPlatform.GetArrayElementAtIndex(i);
            if (e.FindPropertyRelative("first").stringValue == "Standalone") level = e.FindPropertyRelative("second").intValue;
        }
        if (level < 0) { Debug.LogError("[PC] no Standalone quality level"); return; }
        var lvl = q.FindProperty("m_QualitySettings").GetArrayElementAtIndex(level);
        lvl.FindPropertyRelative("customRenderPipeline").objectReferenceValue = urp;
        lvl.FindPropertyRelative("antiAliasing").intValue = 0;         // MSAA comes from the URP asset
        lvl.FindPropertyRelative("vSyncCount").intValue = 0;           // the headset paces the frames
        q.ApplyModifiedPropertiesWithoutUndo();
        QualitySettings.SetQualityLevel(level, true);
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
