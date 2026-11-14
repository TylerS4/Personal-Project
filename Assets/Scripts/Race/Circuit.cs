using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The fictional circuit ("Harrowgate Ring") as a closed 2D polyline in map units (x -1..1, y -0.5..0.5), smoothed
/// with a Catmull-Rom spline and sampled by arc length. Lap fraction 0 = the start/finish line in the middle of the
/// bottom straight; the cars run left to right along it. The pit lane leaves the straight before the line, runs
/// parallel to it on the inside, passes our box at x 0 and rejoins after the line.
/// Plain C#: used by the sim (pit entry/exit fractions) and by the TV map (points).
/// </summary>
public class Circuit
{
    // Control points, anticlockwise from the start/finish line. Original layout, not a copy of a real track.
    static readonly Vector2[] Control =
    {
        new Vector2( 0.00f, -0.42f), new Vector2( 0.55f, -0.42f), new Vector2( 0.78f, -0.36f), new Vector2( 0.86f, -0.18f),
        new Vector2( 0.74f, -0.02f), new Vector2( 0.52f,  0.04f), new Vector2( 0.46f,  0.20f), new Vector2( 0.60f,  0.34f),
        new Vector2( 0.50f,  0.44f), new Vector2( 0.22f,  0.42f), new Vector2( 0.08f,  0.26f), new Vector2(-0.10f,  0.20f),
        new Vector2(-0.22f,  0.34f), new Vector2(-0.44f,  0.42f), new Vector2(-0.70f,  0.36f), new Vector2(-0.86f,  0.16f),
        new Vector2(-0.82f, -0.06f), new Vector2(-0.62f, -0.10f), new Vector2(-0.58f, -0.24f), new Vector2(-0.74f, -0.34f),
        new Vector2(-0.66f, -0.42f), new Vector2(-0.35f, -0.42f),
    };

    const int SamplesPerSegment = 10;
    const float PitLaneOffset = 0.075f;     // pit lane sits this far inside the main straight
    const float PitRamp = 0.10f;            // x length of the diagonal in and out

    readonly List<Vector2> points = new List<Vector2>();
    readonly List<float> lengths = new List<float>();   // arc length at each point, last = total
    readonly List<Vector2> pit = new List<Vector2>();
    readonly List<float> pitLengths = new List<float>();

    public IReadOnlyList<Vector2> Points => points;
    public IReadOnlyList<Vector2> PitPoints => pit;

    /// <summary>Lap fraction where a pitting car leaves the track, and where it rejoins (on the next lap).</summary>
    public float PitEntryFraction { get; }
    public float PitExitFraction { get; }

    public Circuit(float pitEntryX = -0.40f)
    {
        int n = Control.Length;
        for (int i = 0; i < n; i++)
        {
            Vector2 p0 = Control[(i + n - 1) % n], p1 = Control[i], p2 = Control[(i + 1) % n], p3 = Control[(i + 2) % n];
            for (int k = 0; k < SamplesPerSegment; k++)
            {
                float t = (float)k / SamplesPerSegment, t2 = t * t, t3 = t2 * t;
                points.Add(0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3));
            }
        }
        float total = 0f;
        for (int i = 0; i < points.Count; i++)
        {
            lengths.Add(total);
            total += Vector2.Distance(points[i], points[(i + 1) % points.Count]);
        }
        lengths.Add(total);

        // Both pit points are on the bottom straight (y -0.42), mirrored around the line at x 0.
        float half = Mathf.Abs(pitEntryX) / total;
        PitEntryFraction = 1f - half;
        PitExitFraction = half;

        float y = Control[0].y, x = Mathf.Abs(pitEntryX);
        pit.Add(new Vector2(-x, y));
        pit.Add(new Vector2(-x + PitRamp, y + PitLaneOffset));
        pit.Add(new Vector2(0f, y + PitLaneOffset));                 // our box
        pit.Add(new Vector2(x - PitRamp, y + PitLaneOffset));
        pit.Add(new Vector2(x, y));
        float pl = 0f;
        for (int i = 0; i < pit.Count; i++)
        {
            pitLengths.Add(pl);
            if (i + 1 < pit.Count) pl += Vector2.Distance(pit[i], pit[i + 1]);
        }
    }

    /// <summary>Point on the track at a lap fraction (any value; wraps).</summary>
    public Vector2 Point(float fraction)
    {
        fraction -= Mathf.Floor(fraction);
        float d = fraction * lengths[lengths.Count - 1];
        int lo = 0, hi = points.Count;             // lengths has Count + 1 entries
        while (hi - lo > 1)
        {
            int mid = (lo + hi) >> 1;
            if (lengths[mid] <= d) lo = mid; else hi = mid;
        }
        float t = Mathf.InverseLerp(lengths[lo], lengths[lo + 1], d);
        return Vector2.Lerp(points[lo], points[(lo + 1) % points.Count], t);
    }

    /// <summary>Point in the pit lane: u 0 = entry, 0.5 = our box, 1 = exit.</summary>
    public Vector2 PitPoint(float u)
    {
        float d = Mathf.Clamp01(u) * pitLengths[pitLengths.Count - 1];
        for (int i = 0; i + 1 < pit.Count; i++)
            if (d <= pitLengths[i + 1])
                return Vector2.Lerp(pit[i], pit[i + 1], Mathf.InverseLerp(pitLengths[i], pitLengths[i + 1], d));
        return pit[pit.Count - 1];
    }
}
