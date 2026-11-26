using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Shared bits of the per-stop breakdown: one colour per segment, averages over a list of stops and the one plain
/// tip for the end panel ("PIT STOPS" page). Used by StopCard and GameFlow.
/// </summary>
public static class StopReport
{
    // Segment order = PitStopTimer.Segment: jacks up, FL, FR, RL, RR, wing, jacks down, reaction, idle.
    public static readonly Color32[] Colours =
    {
        new Color32( 90, 160, 255, 255),   // jacks up: blue
        new Color32( 52, 199,  89, 255),   // FL green
        new Color32( 48, 176, 199, 255),   // FR teal
        new Color32(175, 120, 255, 255),   // RL purple
        new Color32(255, 105, 180, 255),   // RR pink
        new Color32(255, 138,  26, 255),   // wing orange
        new Color32(100, 130, 200, 255),   // jacks down: grey blue
        new Color32(245, 197,  24, 255),   // reaction yellow
        new Color32( 99,  99, 102, 255),   // idle grey
    };

    /// <summary>Short column names for the end panel table.</summary>
    public static readonly string[] Short = { "UP", "FL", "FR", "RL", "RR", "WING", "DOWN", "REACT", "IDLE" };

    static string[] hex;
    public static string Hex(int segment)
    {
        if (hex == null)
        {
            hex = new string[Colours.Length];
            for (int i = 0; i < hex.Length; i++) hex[i] = "#" + ColorUtility.ToHtmlStringRGB(Colours[i]);
        }
        return hex[segment];
    }

    // What a good stop spends on each segment (s): the tip goes to the segment furthest over this.
    static readonly float[] Good = { 3f, 4f, 4f, 4f, 4f, 6f, 2f, 0.8f, 2f };

    /// <summary>Average of each segment over the stops (zeros when empty).</summary>
    public static float[] Averages(IReadOnlyList<PitStopTimer.StopResult> stops)
    {
        var avg = new float[PitStopTimer.SegmentCount];
        if (stops.Count == 0) return avg;
        foreach (var r in stops) for (int i = 0; i < avg.Length; i++) avg[i] += r.segments[i];
        for (int i = 0; i < avg.Length; i++) avg[i] /= stops.Count;
        return avg;
    }

    /// <summary>One plain-language tip from the averages (and the penalties, if they cost more).</summary>
    public static string Tip(IReadOnlyList<PitStopTimer.StopResult> stops)
    {
        if (stops.Count == 0) return "No stops this race.";
        var avg = Averages(stops);
        int worst = 0;
        float worstOver = float.MinValue;
        for (int i = 0; i < avg.Length; i++)
        {
            float over = avg[i] - Good[i];
            if (i >= 1 && i <= 5 && avg[i] < 0.05f) continue;          // corner / wing not worked on
            if (over > worstOver) { worstOver = over; worst = i; }
        }
        float penalties = 0f;
        foreach (var r in stops) penalties += r.penalty;
        penalties /= stops.Count;
        if (penalties > worstOver && penalties > 0.5f)
            return $"Penalties cost {penalties:0.0} s a stop: check the board's call before you fit the tyres, and only press RELEASE on green.";
        if (worstOver <= 0.3f) return "Clean, quick stops: keep it up.";
        string name = PitStopTimer.SegmentNames[worst];
        switch ((PitStopTimer.Segment)worst)
        {
            case PitStopTimer.Segment.JacksUp:
                return $"Jacks up takes {avg[worst]:0.0} s: have both jacks by the jack points while the car is still coming in.";
            case PitStopTimer.Segment.Wing:
                return $"The wing change takes {avg[worst]:0.0} s: drop the damaged wing in the low stand slot, then take the spare with both hands.";
            case PitStopTimer.Segment.JacksDown:
                return $"Jacks down takes {avg[worst]:0.0} s: lower and pull both jacks out as soon as the last nut is tight.";
            case PitStopTimer.Segment.Reaction:
                return $"You wait {avg[worst]:0.0} s on the green light: be at the RELEASE button before the last job ends.";
            case PitStopTimer.Segment.Idle:
                return $"{avg[worst]:0.0} s a stop goes between jobs: fill the rack before the car comes in and work corner by corner.";
            default:
                return $"{name} is your slowest corner ({avg[worst]:0.0} s): put its new wheel on the rack nearest to it before the stop.";
        }
    }

    /// <summary>"+0.4" (red, slower) / "-0.3" (green, faster) / "" (within 0.05 s) for a segment vs the best stop.</summary>
    public static void AppendDelta(StringBuilder sb, float now, float best)
    {
        float d = now - best;
        if (Mathf.Abs(d) < 0.05f) return;
        sb.Append(d > 0 ? "<color=#FF3B30>+" : "<color=#34C759>").Append(d.ToString("0.0")).Append("</color>");
    }
}
