using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// Stop card under the TV: for a few seconds after each release, a bar split into the stop's segments (jacks up,
/// each corner, wing, jacks down, reaction, idle) with the slowest one outlined, the time + penalties and the change
/// per segment against the best clean stop before this one. Practice and race. Drawn once per stop (no per-frame work).
/// </summary>
public class StopCard : MonoBehaviour
{
    [SerializeField] PitStopTimer timer;
    [SerializeField] GameObject root;
    [SerializeField] MeshFilter meshFilter;
    [SerializeField] TextMeshPro titleText, labelsText;
    [SerializeField] float showFor = 8f;

    [Header("Layout (card-local metres)")]
    [SerializeField] Vector2 size = new Vector2(1.4f, 0.5f);
    [SerializeField] float barY = 0.06f, barHeight = 0.1f, barHalfWidth = 0.64f;

    static readonly Color32 Back = new Color32(14, 16, 20, 255), Outline = new Color32(255, 255, 255, 255),
                            Track = new Color32(40, 42, 48, 255);

    ScreenMesh mesh;
    float shownAt = -999f;
    readonly StringBuilder sb = new StringBuilder(512);

    public bool Showing => root.activeSelf;
    public string Title => titleText.text;
    public string Labels => labelsText.text;

    void Awake()
    {
        mesh = new ScreenMesh();
        meshFilter.sharedMesh = mesh.mesh;
        root.SetActive(false);
    }

    void OnEnable() => timer.OnStopFinished.AddListener(Show);
    void OnDisable() => timer.OnStopFinished.RemoveListener(Show);

    void Update()
    {
        if (root.activeSelf && Time.time - shownAt > showFor) root.SetActive(false);
    }

    public void Show()
    {
        var r = timer.LastResult;
        if (r == null) return;
        Draw(r);
        shownAt = Time.time;
        root.SetActive(true);
    }

    void Draw(PitStopTimer.StopResult r)
    {
        int n = PitStopTimer.SegmentCount;
        int slowest = 0;
        for (int i = 1; i < n; i++) if (r.segments[i] > r.segments[slowest]) slowest = i;

        // Bar: one block per segment, width by its share of the stop time.
        mesh.Clear();
        mesh.Quad(Vector2.zero, size, Back, 0f);
        mesh.Quad(new Vector2(0f, barY), new Vector2(barHalfWidth * 2f, barHeight), Track, -0.001f);
        float x = -barHalfWidth, total = Mathf.Max(r.time, 0.01f);
        for (int i = 0; i < n; i++)
        {
            float w = r.segments[i] / total * barHalfWidth * 2f;
            if (w <= 0.0005f) continue;
            var centre = new Vector2(x + w * 0.5f, barY);
            if (i == slowest) mesh.Quad(centre, new Vector2(w + 0.014f, barHeight + 0.03f), Outline, -0.002f);
            mesh.Quad(centre, new Vector2(Mathf.Max(w - 0.004f, 0.002f), barHeight), StopReport.Colours[i], -0.003f);
            x += w;
        }
        mesh.Apply();

        // Title: stop, time, penalty, total, against the best.
        sb.Clear();
        sb.Append("STOP ").Append(r.number);
        if (r.carNumber > 0) sb.Append("  <color=#8E8E93>CAR ").Append(r.carNumber).Append("</color>");
        sb.Append("   ").Append(r.time.ToString("0.0")).Append(" s");
        if (r.penalty > 0f) sb.Append("  <color=#FF3B30>+").Append(r.penalty.ToString("0.0")).Append("</color>");
        sb.Append("  = <b>").Append(r.total.ToString("0.0")).Append("</b>");
        if (r.bestBefore != null)
        {
            sb.Append("   <size=75%><color=#8E8E93>BEST ").Append(r.bestTotalBefore.ToString("0.0")).Append("</color> ");
            StopReport.AppendDelta(sb, r.total, r.bestTotalBefore);
            sb.Append("</size>");
        }
        titleText.text = sb.ToString();

        // Labels: every segment that took time, in its colour, slowest underlined, +/- vs the best.
        sb.Clear();
        for (int i = 0; i < n; i++)
        {
            if (r.segments[i] < 0.05f) continue;
            if (sb.Length > 0) sb.Append("    ");
            sb.Append("<color=").Append(StopReport.Hex(i)).Append('>');
            if (i == slowest) sb.Append("<u>");
            sb.Append(PitStopTimer.SegmentNames[i]);
            if (i == slowest) sb.Append("</u>");
            sb.Append("</color> ").Append(r.segments[i].ToString("0.0"));
            if (r.bestBefore != null) { sb.Append(' '); StopReport.AppendDelta(sb, r.segments[i], r.bestBefore[i]); }
        }
        if (!r.Clean)
        {
            sb.Append("\n<color=#FF3B30>");
            for (int i = 0; i < r.mistakes.Count; i++) sb.Append(i > 0 ? "   " : "").Append(r.mistakes[i]);
            sb.Append("</color>");
        }
        labelsText.text = sb.ToString();
    }
}
