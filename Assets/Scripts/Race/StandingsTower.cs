using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// The standings tower on the garage results panel during a race: P1-P10 with a team colour bar, car number + driver
/// code, gap to the leader, tyre compound dot + letter + age in laps and a tag (PIT / BOX / WING / FIN). Our two cars
/// get a highlighted row. The footer keeps the last pit-stop result (time + penalties). The header shows SAFETY CAR
/// (SC IN THIS LAP) while it's out.
/// Five column texts (one line per car) + one vertex-colour mesh for the bars, dots and highlights; refreshed four
/// times a second without allocating. With no race running the practice "LAST STOPS" list shows instead.
/// </summary>
public class StandingsTower : MonoBehaviour
{
    [SerializeField] RaceDirector director;
    [SerializeField] PitStopTimer timer;
    [SerializeField] GameObject raceRoot;
    [SerializeField] GameObject practiceRoot;          // Results_Text
    [SerializeField] MeshFilter meshFilter;
    [SerializeField] TextMeshPro headerText, footerText;
    [SerializeField] TextMeshPro posColumn, nameColumn, gapColumn, tyreColumn, tagColumn;

    [Header("Layout (panel-local metres)")]
    [SerializeField] float barX = -0.88f, dotX = 0.42f, rowLeft = -1.12f, rowRight = 1.12f;
    [SerializeField] float refreshInterval = 0.25f;

    ScreenMesh mesh;
    RaceSim shown;
    Color32[] teamColours;
    Color32[] compoundColours;
    float[] rowY;                  // row centres in panel space
    float rowHeight;
    float nextRefresh;
    int lastLap = -1, lastSc = -1;
    PitStopTimer.StopResult lastFooter;
    bool footerDrawn;
    readonly StringBuilder pos = new StringBuilder(48), names = new StringBuilder(256), gaps = new StringBuilder(128),
                           tyres = new StringBuilder(96), tags = new StringBuilder(256), head = new StringBuilder(64);

    static readonly char[] Letters = { 'S', 'M', 'H', 'I', 'W' };
    static readonly Color32 Highlight = new Color32(24, 52, 110, 255);
    const string Yellow = "<color=#F5C518>", Orange = "<color=#FF8A1A>", Grey = "<color=#8E8E93>", Green = "<color=#34C759>",
                 Red = "<color=#FF3B30>", End = "</color>";

    void Awake()
    {
        mesh = new ScreenMesh();
        meshFilter.sharedMesh = mesh.mesh;
        compoundColours = new Color32[5];
        for (int i = 0; i < 5; i++) compoundColours[i] = ((TyreCompound)i).Colour();
        Show(false);
    }

    void Show(bool race)
    {
        raceRoot.SetActive(race);
        if (practiceRoot != null) practiceRoot.SetActive(!race);
    }

    void Update()
    {
        var sim = director.Sim;
        if (sim != shown)
        {
            shown = sim;
            Show(sim != null);
            if (sim != null) Setup(sim);
        }
        if (sim == null || Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + refreshInterval;
        Refresh(sim);
    }

    // Team colours and where the text lines are (measured from the laid-out text, so the bars and dots line up).
    void Setup(RaceSim sim)
    {
        teamColours = new Color32[sim.tuning.teams.Length];
        for (int i = 0; i < teamColours.Length; i++) teamColours[i] = sim.tuning.teams[i].colour;

        int n = sim.cars.Length;
        names.Clear();
        for (int i = 0; i < n; i++) names.Append("Xg\n");
        nameColumn.SetText(names);
        nameColumn.ForceMeshUpdate();
        rowY = new float[n];
        var info = nameColumn.textInfo;
        float top = nameColumn.transform.localPosition.y;
        for (int i = 0; i < n; i++)
        {
            var line = info.lineInfo[i];
            rowY[i] = top + (line.ascender + line.descender) * 0.5f;
        }
        rowHeight = n > 1 ? Mathf.Abs(rowY[0] - rowY[1]) : 0.09f;
        lastLap = -1;
        lastFooter = null;
        footerDrawn = false;
        nextRefresh = 0f;
    }

    void Refresh(RaceSim sim)
    {
        int lap = !sim.started ? 0 : sim.leaderFinished ? sim.laps + 1 : sim.CurrentLap;
        int scState = (int)sim.SafetyCar;
        if (lap != lastLap || scState != lastSc)
        {
            lastLap = lap;
            lastSc = scState;
            head.Clear().Append("STANDINGS   ");
            if (lap == 0) head.Append(Grey).Append("GRID");
            else if (lap > sim.laps) head.Append(Green).Append("FINISH");
            else head.Append(Grey).Append("LAP ").Int(lap).Append('/').Int(sim.laps);
            head.Append(End);
            if (sim.SafetyCar == RaceSim.SafetyCarState.Out) head.Append("   ").Append(Yellow).Append("SAFETY CAR").Append(End);
            else if (sim.SafetyCar == RaceSim.SafetyCarState.InThisLap) head.Append("   ").Append(Yellow).Append("SC IN THIS LAP").Append(End);
            headerText.SetText(head);
        }

        pos.Clear(); names.Clear(); gaps.Clear(); tyres.Clear(); tags.Clear();
        mesh.Clear();
        float dotR = rowHeight * 0.30f;
        for (int i = 0; i < sim.order.Length; i++)
        {
            var c = sim.cars[sim.order[i]];
            float y = rowY[i];
            if (c.ours) mesh.Quad(new Vector2((rowLeft + rowRight) * 0.5f, y), new Vector2(rowRight - rowLeft, rowHeight * 0.94f), Highlight, 0f);
            mesh.Quad(new Vector2(barX, y), new Vector2(0.035f, rowHeight * 0.72f), teamColours[c.entry.team], -0.001f);
            mesh.Disc(new Vector2(dotX, y), dotR, compoundColours[(int)c.compound], -0.001f, 14);

            pos.Int(i + 1).Append('\n');

            if (c.ours) names.Append("<b>").Int(c.entry.number).Append(' ').Append(c.entry.code).Append("</b>\n");
            else names.Append(Grey).Int(c.entry.number).Append(End).Append(' ').Append(c.entry.code).Append('\n');

            if (i == 0) gaps.Append(Grey).Append(sim.started ? "LEADER" : "POLE").Append(End);
            else if (c.lapsDown > 0) gaps.Append('+').Int(c.lapsDown).Append(c.lapsDown == 1 ? " LAP" : " LAPS");
            else gaps.Append('+').Fixed1(c.gap);
            gaps.Append('\n');

            tyres.Append(c.mixed ? 'X' : Letters[(int)c.compound]).Append(' ').Int(Mathf.FloorToInt(c.tyreLaps));
            if (c.ours) tyres.Append(' ').Append(Grey).Append(c.stintUsed ? 'U' : 'N').Append(End);   // new / used set
            tyres.Append('\n');

            if (c.finished) tags.Append(Green).Append("FIN").Append(End);
            else if (c.InPit) tags.Append(Yellow).Append("PIT").Append(End);
            else if (c.ours && c.pitRequested) tags.Append(Yellow).Append("BOX").Append(End);
            else if (c.ours && c.wingDamaged) tags.Append(Orange).Append("WING").Append(End);
            tags.Append('\n');
        }
        mesh.Apply();
        posColumn.SetText(pos);
        nameColumn.SetText(names);
        gapColumn.SetText(gaps);
        tyreColumn.SetText(tyres);
        tagColumn.SetText(tags);

        // Footer: the last pit stop (rare change, so a normal string is fine).
        var last = timer != null ? timer.LastResult : null;
        if (last != lastFooter || !footerDrawn)
        {
            lastFooter = last;
            footerDrawn = true;
            if (last == null) footerText.text = Grey + "LAST STOP  --";
            else
            {
                string car = last.carNumber > 0 ? $"CAR {last.carNumber}  " : "";
                string pen = last.penalty > 0 ? $"{Red}+{last.penalty:0.0}{End}" : "+0.0";
                string line = $"LAST STOP  {car}{last.time:0.0} s  {pen}";
                if (!last.Clean) line += $"\n<size=70%>{Red}{string.Join("  ", last.mistakes)}{End}</size>";
                footerText.text = line;
            }
        }
    }
}
