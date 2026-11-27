using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Progress screenshots: renders fixed, named viewpoints of the pit area to 1920x1080 PNGs with a temporary camera
/// (RenderTexture -> PNG), so before/after shots of each session line up. Works in Edit mode and in Play mode
/// (Play mode captures the live state). Menu: Tools > Pit Stop > Capture Progress Shots (pick folder + prefix).
/// Scripts/tests call CaptureAll(folder, prefix) or Capture(...) for one-off feature shots.
/// Keep existing views unchanged; add a new one when a session adds something none of them shows.
/// </summary>
public static class ProgressCapture
{
    public const int Width = 1920, Height = 1080;

    public struct View
    {
        public string name;
        public Vector3 position, target;
        public float fov;          // vertical field of view (perspective)
        public float orthoSize;    // > 0 = orthographic, half the visible height in m

        public View(string name, Vector3 position, Vector3 target, float fov = 50f, float orthoSize = 0f)
        {
            this.name = name; this.position = position; this.target = target; this.fov = fov; this.orthoSize = orthoSize;
        }
    }

    // World positions (1 unit = 1 m). Car at the origin facing +X, garage at -Z, pit wall at +Z.
    public static readonly View[] Views =
    {
        new View("overview",     new Vector3(-26f, 24f, -30f),  new Vector3(4f, 0f, 6f),       55f),  // garages, lane, wall, track, stands
        new View("topdown",      new Vector3(0f, 40f, -4f),     new Vector3(0f, 0f, -4f),      0f, 8f), // x -8..8+, z -12..4
        new View("player_start", new Vector3(1.8f, 1.7f, -3.8f), new Vector3(1.8f, 1.1f, 0f),  70f),  // XR Origin start, facing +Z
        new View("car_closeup",  new Vector3(3.4f, 1.5f, -3.0f), new Vector3(0.6f, 0.45f, 0f), 50f),  // 3/4 front from the garage side
        new View("garage",       new Vector3(1.2f, 2.3f, 2.6f),  new Vector3(-0.6f, 1.0f, -7.5f), 60f), // box -> garage
        new View("jacks",        new Vector3(0.2f, 0.45f, 4.6f), new Vector3(0.2f, 0.3f, 0f),  50f),  // low side view (fast-lane side)
        new View("wheel_gun",    new Vector3(2.5f, 0.9f, -1.9f), new Vector3(1.75f, 0.4f, -0.8f), 45f), // FR corner, nut side
        new View("pit_wall",     new Vector3(0.5f, 1.7f, 1.8f),  new Vector3(0f, 1.6f, 9f),    50f),  // box -> timing stand / pit board
        new View("screens",      new Vector3(1.2f, 1.7f, -5.2f), new Vector3(5.2f, 2.5f, -6.5f), 60f), // garage -> TV map + standings tower
        new View("pit_console",  new Vector3(2.6f, 1.55f, -5.45f), new Vector3(2.6f, 0.95f, -4.45f), 45f), // BOX CAR 1 / 2 console (safety car)
    };

    public static View Find(string name)
    {
        foreach (var v in Views) if (v.name == name) return v;
        throw new System.ArgumentException("[ProgressCapture] No view named " + name);
    }

    /// <summary>Every view as folder/prefix+name.png. Returns the written paths.</summary>
    public static List<string> CaptureAll(string folder, string prefix)
    {
        var paths = new List<string>();
        foreach (var v in Views) paths.Add(Capture(v, Path.Combine(folder, prefix + v.name + ".png")));
        Debug.Log($"[ProgressCapture] {paths.Count} views -> {folder} ({prefix}*)");
        return paths;
    }

    public static string Capture(string viewName, string path) => Capture(Find(viewName), path);

    /// <summary>One-off shot (feature close-ups) from any position toward a target.</summary>
    public static string Capture(Vector3 position, Vector3 target, float fov, string path) =>
        Capture(new View(Path.GetFileNameWithoutExtension(path), position, target, fov), path);

    public static string Capture(View v, string path)
    {
        var go = new GameObject("ProgressCaptureCamera") { hideFlags = HideFlags.HideAndDontSave };
        var cam = go.AddComponent<Camera>();
        // PC scenes have a post-processing Volume (tonemapping, bloom): render it like the player's camera does.
        UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing =
            Object.FindFirstObjectByType<UnityEngine.Rendering.Volume>() != null;
        var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
        var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        try
        {
            // Straight down needs an explicit up vector (+Z = up in the image).
            Vector3 dir = (v.target - v.position).normalized;
            Vector3 up = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up;
            go.transform.SetPositionAndRotation(v.position, Quaternion.LookRotation(dir, up));
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 1000f;   // horizon hills reach 540 m
            cam.orthographic = v.orthoSize > 0f;
            if (cam.orthographic) cam.orthographicSize = v.orthoSize; else cam.fieldOfView = v.fov;
            cam.targetTexture = rt;

            var request = new RenderPipeline.StandardRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
            else cam.Render();

            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            return path;
        }
        finally
        {
            cam.targetTexture = null;
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
        }
    }

    // ---------------------------------------------------------------- menu window

    [MenuItem("Tools/Pit Stop/Capture Progress Shots")]
    static void Open() => EditorWindow.GetWindow<ProgressCaptureWindow>(true, "Capture Progress Shots");

    class ProgressCaptureWindow : EditorWindow
    {
        string folder = "Docs/Progress/" + System.DateTime.Now.ToString("yyyy-MM-dd") + "_session";
        string prefix = "after_";

        void OnGUI()
        {
            EditorGUILayout.LabelField(EditorApplication.isPlaying ? "Play mode: captures the live state." : "Edit mode: captures the scene as built.");
            folder = EditorGUILayout.TextField("Folder (project root)", folder);
            prefix = EditorGUILayout.TextField("File prefix", prefix);
            if (GUILayout.Button($"Capture {Views.Length} views"))
            {
                var paths = CaptureAll(folder, prefix);
                EditorUtility.RevealInFinder(paths[0]);
            }
        }
    }
}
