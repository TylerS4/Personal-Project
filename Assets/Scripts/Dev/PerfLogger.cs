using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;

/// <summary>
/// Frame-rate and resource logger for real headset sessions (Docs/PERFORMANCE.md "Headset numbers").
/// Installs itself when the game starts. Logs automatically in a development build (Tools > Pit Stop > Build PC
/// (Development, perf log)); in the editor or a release build press F9 to start / stop. F10 shows a small readout in
/// the desktop mirror window only (OnGUI never reaches the headset).
/// Writes one CSV row per second to PerfLogs/perf_yyyyMMdd_HHmmss.csv next to the build (project root in the editor):
/// game mode, fps, frame time avg / worst, share of frames over the headset's budget (1000 / refresh rate), CPU and
/// GPU frame time (FrameTimingManager), batches / SetPass / draw calls / triangles (development builds only) and memory.
/// A _summary.txt with averages, 1% lows and peaks is written when logging stops or the game quits.
/// </summary>
public class PerfLogger : MonoBehaviour
{
    static PerfLogger instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("PerfLogger");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<PerfLogger>();
        if (Debug.isDebugBuild && !Application.isEditor) instance.StartLogging();
    }

    ProfilerRecorder batches, setPass, drawCalls, triangles, totalUsed, gfxUsed, gcUsed, gcAlloc;
    readonly FrameTiming[] timing = new FrameTiming[1];
    readonly List<float> frameMs = new List<float>();   // whole session, for percentiles
    readonly StringBuilder rows = new StringBuilder();
    StreamWriter csv;
    string path;
    bool overlay;
    GameFlow flow;

    // per-second accumulators
    float secStart, sumMs, maxMs, sumCpu, sumGpu, gcAllocSum;
    int frames, overBudget, timingSamples;
    long sumBatches, sumSetPass, sumDraw, sumTris;
    // session peaks
    double peakUsedMb, peakGfxMb;
    int sessionFrames, sessionOver;
    float sessionStart;

    public bool Logging => csv != null;
    public string CsvPath => path;

    void Update()
    {
        if (KeyDown(UnityEngine.InputSystem.Key.F9)) { if (Logging) StopLogging(); else StartLogging(); }
        if (KeyDown(UnityEngine.InputSystem.Key.F10)) overlay = !overlay;
        if (!Logging) return;

        FrameTimingManager.CaptureFrameTimings();
        float ms = Time.unscaledDeltaTime * 1000f;
        frames++; sessionFrames++;
        sumMs += ms;
        maxMs = Mathf.Max(maxMs, ms);
        frameMs.Add(ms);
        if (ms > Budget() * 1.05f) { overBudget++; sessionOver++; }
        if (FrameTimingManager.GetLatestTimings(1, timing) > 0)
        {
            sumCpu += (float)timing[0].cpuFrameTime;
            sumGpu += (float)timing[0].gpuFrameTime;
            timingSamples++;
        }
        sumBatches += Last(batches); sumSetPass += Last(setPass); sumDraw += Last(drawCalls); sumTris += Last(triangles);
        gcAllocSum += Last(gcAlloc);

        if (Time.unscaledTime - secStart >= 1f) WriteRow();
    }

    static bool KeyDown(UnityEngine.InputSystem.Key key) =>
        UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current[key].wasPressedThisFrame;

    static long Last(ProfilerRecorder r) => r.Valid ? r.LastValue : -1;

    /// <summary>Frame budget in ms: 1000 / the headset's refresh rate (90 Hz if unknown).</summary>
    static float Budget()
    {
        float hz = 0f;
        displays.Clear();
        SubsystemManager.GetSubsystems(displays);
        foreach (var d in displays)
            if (d.running && d.TryGetDisplayRefreshRate(out float r)) hz = r;
        if (hz < 30f) hz = 90f;
        return 1000f / hz;
    }

    static readonly List<UnityEngine.XR.XRDisplaySubsystem> displays = new List<UnityEngine.XR.XRDisplaySubsystem>();

    public void StartLogging()
    {
        if (Logging) return;
        string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "PerfLogs");
        Directory.CreateDirectory(dir);
        path = Path.Combine(dir, $"perf_{System.DateTime.Now:yyyyMMdd_HHmmss}.csv");
        csv = new StreamWriter(path);
        csv.WriteLine("time_s,mode,refresh_hz,fps,frame_ms_avg,frame_ms_worst,pct_over_budget,cpu_ms,gpu_ms," +
                      "batches,setpass,draw_calls,triangles,mem_used_mb,gfx_mem_mb,gc_used_mb,gc_alloc_kb_per_s");
        batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
        setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
        drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        totalUsed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
        gfxUsed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Gfx Used Memory");
        gcUsed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory");
        gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        frameMs.Clear();
        sessionFrames = sessionOver = 0;
        peakUsedMb = peakGfxMb = 0;
        sessionStart = secStart = Time.unscaledTime;
        ResetSecond();
        Debug.Log("[Perf] logging to " + path);
    }

    public void StopLogging()
    {
        if (!Logging) return;
        if (frames > 0) WriteRow();
        csv.Close();
        csv = null;
        foreach (var r in new[] { batches, setPass, drawCalls, triangles, totalUsed, gfxUsed, gcUsed, gcAlloc }) r.Dispose();
        WriteSummary();
    }

    void OnApplicationQuit() => StopLogging();
    void OnDestroy() => StopLogging();

    void ResetSecond()
    {
        frames = overBudget = timingSamples = 0;
        sumMs = maxMs = sumCpu = sumGpu = gcAllocSum = 0;
        sumBatches = sumSetPass = sumDraw = sumTris = 0;
    }

    void WriteRow()
    {
        float elapsed = Time.unscaledTime - secStart;
        if (flow == null) flow = FindFirstObjectByType<GameFlow>();
        string mode = flow != null ? flow.Current.ToString() : "-";
        if (Time.timeScale == 0f) mode += "(paused)";
        double used = Last(totalUsed) / 1048576.0, gfx = Last(gfxUsed) / 1048576.0, gc = Last(gcUsed) / 1048576.0;
        peakUsedMb = System.Math.Max(peakUsedMb, used);
        peakGfxMb = System.Math.Max(peakGfxMb, gfx);
        float n = Mathf.Max(1, frames), t = Mathf.Max(1, timingSamples);
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        csv.WriteLine(string.Format(ci,
            "{0:0.0},{1},{2:0},{3:0.0},{4:0.00},{5:0.00},{6:0.0},{7:0.00},{8:0.00},{9},{10},{11},{12},{13:0},{14:0},{15:0},{16:0.0}",
            secStart + elapsed - sessionStart, mode, 1000f / Budget(), frames / Mathf.Max(0.001f, elapsed), sumMs / n, maxMs,
            100f * overBudget / n, sumCpu / t, sumGpu / t, sumBatches / (long)n, sumSetPass / (long)n, sumDraw / (long)n,
            sumTris / (long)n, used, gfx, gc, gcAllocSum / 1024f / Mathf.Max(0.001f, elapsed)));
        csv.Flush();
        secStart = Time.unscaledTime;
        ResetSecond();
    }

    void WriteSummary()
    {
        if (frameMs.Count == 0 || path == null) return;
        var sorted = new List<float>(frameMs);
        sorted.Sort();
        float avg = 0;
        foreach (var f in sorted) avg += f;
        avg /= sorted.Count;
        float p99 = sorted[Mathf.Min(sorted.Count - 1, (int)(sorted.Count * 0.99f))];
        float p999 = sorted[Mathf.Min(sorted.Count - 1, (int)(sorted.Count * 0.999f))];
        string text =
            $"Pit Stop VR perf log  {System.DateTime.Now:yyyy-MM-dd HH:mm}\n" +
            $"Device: {SystemInfo.graphicsDeviceName}, {SystemInfo.processorType}, {SystemInfo.systemMemorySize} MB RAM\n" +
            $"Headset refresh: {1000f / Budget():0} Hz (budget {Budget():0.00} ms)\n" +
            $"Frames: {sorted.Count} over {Time.unscaledTime - sessionStart:0} s\n" +
            $"Average: {1000f / avg:0.0} fps ({avg:0.00} ms)\n" +
            $"1% low: {1000f / p99:0.0} fps ({p99:0.00} ms), 0.1% low: {1000f / p999:0.0} fps ({p999:0.00} ms)\n" +
            $"Worst frame: {sorted[sorted.Count - 1]:0.00} ms\n" +
            $"Frames over budget: {100f * sessionOver / Mathf.Max(1, sessionFrames):0.00}%\n" +
            $"Peak memory: {peakUsedMb:0} MB used, {peakGfxMb:0} MB graphics\n";
        File.WriteAllText(Path.ChangeExtension(path, null) + "_summary.txt", text);
        Debug.Log("[Perf] " + text);
    }

    void OnGUI()
    {
        if (!overlay) return;
        float ms = Time.unscaledDeltaTime * 1000f;
        GUI.Label(new Rect(10, 10, 420, 24),
            $"{1000f / Mathf.Max(0.01f, ms):0} fps  {ms:0.0} ms  budget {Budget():0.0} ms  {(Logging ? "LOGGING (F9)" : "F9 = log")}");
    }
}
