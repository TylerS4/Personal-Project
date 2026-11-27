using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// The garage TV during a race: the circuit map (line mesh) with a dot per car in its team colour (ours bigger,
/// ringed, numbered, pulsing while called in or in the pit lane), the pit lane, the lap counter, a weather icon with
/// the track state and forecast, and a bottom line (stop clock, flags). Start lights are drawn here too.
/// Safety car: a yellow border, "SAFETY CAR" on the bottom line and a yellow SC marker leading the train.
/// One static mesh (track) + one small dynamic mesh (dots, icon), both vertex-coloured; no render texture.
/// With no race running the old practice TV text shows instead.
/// </summary>
public class RaceMapScreen : MonoBehaviour
{
    [SerializeField] RaceDirector director;
    [SerializeField] PitStopTimer timer;               // running stop clock on the bottom line
    [SerializeField] GameObject raceRoot;              // everything below
    [SerializeField] GameObject practiceRoot;          // TV_Text (the practice stop timer)
    [SerializeField] MeshFilter trackFilter, dotsFilter;
    [SerializeField] TextMeshPro lapText, titleText, weatherText, infoText;
    [SerializeField] TextMeshPro[] numberTexts;        // "1", "2" on our dots
    [SerializeField] TextMeshPro scLabel;              // "SC" on the safety car marker
    [SerializeField] Vector2 screenSize = new Vector2(1.6f, 0.9f);

    [Header("Layout (screen-local metres)")]
    [SerializeField] float mapScale = 0.60f;
    [SerializeField] Vector2 mapOffset = new Vector2(-0.24f, -0.04f);
    [SerializeField] Vector2 iconCentre = new Vector2(0.57f, 0.12f);
    [SerializeField] float dotRadius = 0.021f, ourDotRadius = 0.034f;

    /// <summary>Start lights lit (0..5); -1 = not shown. Set by the game flow during the start sequence.</summary>
    public int StartLights { get; set; } = -1;

    /// <summary>Overrides the bottom line (e.g. "LIGHTS OUT"); null = automatic.</summary>
    public string Banner { get; set; }

    ScreenMesh track, dots;
    RaceSim shown;                 // the sim the static parts were built for
    Color32[] teamColours;
    readonly StringBuilder sb = new StringBuilder(96);
    int lastLap = -1, lastWeatherKey = -1;
    float nextInfo;
    string lastBanner;

    static readonly Color32 TrackColour = new Color32(200, 204, 212, 255), PitColour = new Color32(110, 130, 170, 255),
        White = new Color32(255, 255, 255, 255), Sun = new Color32(255, 205, 40, 255), Cloud = new Color32(150, 158, 170, 255),
        DarkCloud = new Color32(95, 102, 115, 255), Drop = new Color32(70, 150, 255, 255), LightOff = new Color32(50, 12, 12, 255),
        LightOn = new Color32(255, 30, 20, 255), ScYellow = new Color32(245, 197, 24, 255), ScDark = new Color32(30, 26, 8, 255);
    float greenUntil;
    bool wasSc;

    void Awake()
    {
        track = new ScreenMesh();
        dots = new ScreenMesh();
        trackFilter.sharedMesh = track.mesh;
        dotsFilter.sharedMesh = dots.mesh;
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
            if (sim != null) BuildStatic(sim);
        }
        if (sim == null) return;

        DrawDots(sim);
        UpdateTexts(sim);
    }

    Vector2 Map(Vector2 p) => p * mapScale + mapOffset;

    void BuildStatic(RaceSim sim)
    {
        var tuning = sim.tuning;
        teamColours = new Color32[tuning.teams.Length];
        for (int i = 0; i < teamColours.Length; i++) teamColours[i] = tuning.teams[i].colour;

        track.Clear();
        track.Strip(sim.circuit.Points, true, 0.016f, TrackColour, 0f, mapScale, mapOffset);
        track.Strip(sim.circuit.PitPoints, false, 0.008f, PitColour, -0.0005f, mapScale, mapOffset);
        // Start/finish line across the track, and our box as a small blue mark in the pit lane.
        Vector2 line = Map(sim.circuit.Point(0f));
        track.Quad(line, new Vector2(0.008f, 0.05f), White, -0.001f);
        track.Quad(Map(sim.circuit.PitPoint(0.5f)) + new Vector2(0f, 0.016f), new Vector2(0.05f, 0.012f), teamColours[0], -0.001f);
        track.Apply();

        titleText.text = tuning.circuitName;
        lastLap = lastWeatherKey = -1;
        lastBanner = "\0";
        nextInfo = 0f;
    }

    void DrawDots(RaceSim sim)
    {
        dots.Clear();
        float pulse = 1f + 0.22f * Mathf.Sin(Time.unscaledTime * 9f);
        // Back markers first so the leaders end up on top; our two cars last.
        for (int pass = 0; pass < 2; pass++)
            for (int i = sim.order.Length - 1; i >= 0; i--)
            {
                var c = sim.cars[sim.order[i]];
                if (c.ours != (pass == 1)) continue;
                Vector2 p = Map(c.InPit ? sim.circuit.PitPoint(c.pitU) : sim.circuit.Point((float)c.progress));
                float z = -0.002f - 0.0002f * (sim.order.Length - i) - (c.ours ? 0.003f : 0f);
                if (c.ours)
                {
                    float r = ourDotRadius * (c.pitRequested || c.InPit ? pulse : 1f);
                    dots.Disc(p, r, White, z, 16);
                    dots.Disc(p, r * 0.8f, teamColours[c.entry.team], z - 0.0001f, 16);
                    numberTexts[c.index].transform.localPosition = new Vector3(p.x, p.y, z - 0.001f);
                }
                else dots.Disc(p, dotRadius, teamColours[c.entry.team], z);
            }

        DrawWeatherIcon(sim.weather);
        DrawSafetyCar(sim);

        if (StartLights >= 0)
            for (int k = 0; k < 5; k++)
                dots.Disc(new Vector2(-0.24f + (k - 2) * 0.13f, 0.07f), 0.05f, k < StartLights ? LightOn : LightOff, -0.008f, 20);
        dots.Apply();
    }

    // Yellow frame round the screen while it's out (blinking in its last lap) and the SC marker ahead of the leader.
    void DrawSafetyCar(RaceSim sim)
    {
        bool sc = sim.SafetyCarOut;
        if (wasSc && !sc) greenUntil = Time.unscaledTime + 6f;
        wasSc = sc;
        bool marker = sc && sim.SafetyCarOnTrack;
        if (scLabel != null && scLabel.enabled != marker) scLabel.enabled = marker;
        if (!sc) return;
        bool frame = sim.SafetyCar == RaceSim.SafetyCarState.Out || (int)(Time.unscaledTime * 3f) % 2 == 0;
        if (frame)
        {
            float w = 0.022f, hx = screenSize.x * 0.5f - w * 0.5f, hy = screenSize.y * 0.5f - w * 0.5f;
            dots.Quad(new Vector2(0f, hy), new Vector2(screenSize.x, w), ScYellow, -0.003f);
            dots.Quad(new Vector2(0f, -hy), new Vector2(screenSize.x, w), ScYellow, -0.003f);
            dots.Quad(new Vector2(hx, 0f), new Vector2(w, screenSize.y), ScYellow, -0.003f);
            dots.Quad(new Vector2(-hx, 0f), new Vector2(w, screenSize.y), ScYellow, -0.003f);
        }
        if (!marker) return;
        Vector2 p = Map(sim.circuit.Point((float)sim.SafetyCarProgress));
        dots.Quad(p, new Vector2(0.066f, 0.05f), ScDark, -0.0062f);
        dots.Quad(p, new Vector2(0.058f, 0.042f), ScYellow, -0.0064f);
        if (scLabel != null) scLabel.transform.localPosition = new Vector3(p.x, p.y, -0.0075f);
    }

    // Sun when nothing falls; a cloud with drops when it rains (more and darker when heavy).
    void DrawWeatherIcon(Weather w)
    {
        Vector2 c = iconCentre;
        if (w.Rain <= 0f)
        {
            dots.Disc(c, 0.05f, Sun, -0.002f, 18);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                dots.Line(c + d * 0.065f, c + d * 0.09f, 0.012f, Sun, -0.002f);
            }
            return;
        }
        bool heavy = w.Rain > 0.72f;
        Color32 cloud = heavy ? DarkCloud : Cloud;
        dots.Disc(c + new Vector2(-0.045f, 0.02f), 0.04f, cloud, -0.002f, 14);
        dots.Disc(c + new Vector2(0.01f, 0.045f), 0.052f, cloud, -0.002f, 14);
        dots.Disc(c + new Vector2(0.06f, 0.02f), 0.036f, cloud, -0.002f, 14);
        dots.Quad(c + new Vector2(0.008f, 0.005f), new Vector2(0.14f, 0.05f), cloud, -0.002f);
        int n = heavy ? 5 : 3;
        for (int k = 0; k < n; k++)
        {
            Vector2 top = c + new Vector2(-0.06f + k * (0.12f / (n - 1)), -0.035f);
            dots.Line(top, top + new Vector2(-0.015f, -0.04f), 0.009f, Drop, -0.002f);
        }
    }

    void UpdateTexts(RaceSim sim)
    {
        int lap = !sim.started ? 0 : sim.finished || sim.leaderFinished ? sim.laps + 1 : sim.CurrentLap;
        if (lap != lastLap)
        {
            lastLap = lap;
            sb.Clear();
            if (lap == 0) sb.Append("GRID");
            else if (lap > sim.laps) sb.Append("FINISH");
            else sb.Append("LAP ").Int(lap).Append('/').Int(sim.laps);
            lapText.SetText(sb);
        }

        // Weather: track state + what the forecast says is coming, in laps.
        var w = sim.weather;
        float toChange = w.SecondsToChange((float)sim.time, out bool rainStarts);
        int lapsToChange = toChange < 0f ? 99 : Mathf.Min(9, Mathf.CeilToInt(toChange / sim.tuning.baseLap));
        int key = (int)w.Now * 1000 + lapsToChange * 10 + (rainStarts ? 1 : 0) + (w.Rain > 0f ? 5 : 0);
        if (key != lastWeatherKey)
        {
            lastWeatherKey = key;
            sb.Clear();
            sb.Append(w.Now == Weather.State.Dry ? "DRY" : w.Now == Weather.State.Damp ? "DAMP" : "WET").Append('\n');
            sb.Append("<size=60%>");
            if (lapsToChange <= 4)
                sb.Append(rainStarts ? "RAIN IN " : "RAIN STOPS IN ").Int(lapsToChange).Append(lapsToChange == 1 ? " LAP" : " LAPS");
            else sb.Append(w.Rain > 0f ? "RAINING" : w.Now == Weather.State.Dry ? "NO RAIN EXPECTED" : "DRYING");
            weatherText.SetText(sb);
        }

        if (Banner != lastBanner || Time.unscaledTime >= nextInfo)
        {
            nextInfo = Time.unscaledTime + 0.1f;
            lastBanner = Banner;
            sb.Clear();
            if (Banner != null) sb.Append(Banner);
            else if (timer != null && timer.Running)
            {
                sb.Append("PIT STOP  ").Clock(timer.Elapsed);
                if (sim.SafetyCarOut) sb.Append("   <color=#F5C518>SC</color>");
            }
            else if (sim.SafetyCar == RaceSim.SafetyCarState.Out) sb.Append("<color=#F5C518>SAFETY CAR</color>");
            else if (sim.SafetyCar == RaceSim.SafetyCarState.InThisLap) sb.Append("<color=#F5C518>SAFETY CAR IN THIS LAP</color>");
            else if (Time.unscaledTime < greenUntil) sb.Append("<color=#34C759>GREEN FLAG</color>");
            else if (sim.finished) sb.Append("CHEQUERED FLAG");
            else if (director.DevSpeed > 1f) sb.Append("<color=#8E8E93>DEV x").Int((int)director.DevSpeed);
            infoText.SetText(sb);
        }
    }
}
