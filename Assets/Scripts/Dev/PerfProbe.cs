#if UNITY_EDITOR
using UnityEngine;

/// <summary>
/// Editor-only measuring tool (Docs/PERFORMANCE.md method): one camera at a Quest 3 eye's size (1832 x 1920, 90 deg),
/// kept DISABLED and rendered once per frame by hand, with the XR camera switched off meanwhile, so the editor's
/// frame statistics count exactly one eye. Measure(view) returns batches / SetPass / triangles / shadow casters.
/// </summary>
public class PerfProbe : MonoBehaviour
{
    Camera cam, xrCamera;
    RenderTexture rt;
    public int Batches, SetPass, Triangles, ShadowCasters, Frames;

    public static PerfProbe Begin(Vector3 position, Vector3 target)
    {
        foreach (var old in FindObjectsByType<PerfProbe>(FindObjectsSortMode.None)) old.End();
        var probe = new GameObject("PerfProbe").AddComponent<PerfProbe>();
        probe.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
        return probe;
    }

    void Awake()
    {
        xrCamera = Camera.main;
        if (xrCamera != null) xrCamera.enabled = false;
        rt = new RenderTexture(1832, 1920, 24) { antiAliasing = 4 };
        cam = gameObject.AddComponent<Camera>();
        cam.enabled = false;
        cam.fieldOfView = 90f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 1000f;   // same as the rig camera (horizon to 540 m)
        cam.targetTexture = rt;
    }

    void LateUpdate()
    {
        // Last frame's totals = our one manual render (nothing else draws while the XR camera is off).
        Batches = UnityEditor.UnityStats.batches;
        SetPass = UnityEditor.UnityStats.setPassCalls;
        Triangles = UnityEditor.UnityStats.triangles;
        ShadowCasters = UnityEditor.UnityStats.shadowCasters;
        Frames++;
        cam.Render();
    }

    public string Report() => $"{Batches} batches, {SetPass} SetPass, {Triangles / 1000}k tris, {ShadowCasters} shadow casters ({Frames} frames)";

    public void End()
    {
        if (xrCamera != null) xrCamera.enabled = true;
        cam.targetTexture = null;
        rt.Release();
        Destroy(gameObject);
    }
}
#endif
