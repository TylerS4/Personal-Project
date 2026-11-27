using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Slick strategy with a limited allocation (plain C#): the cheapest way to run the rest of a race on new slick sets
/// (soft / medium / hard left), one stint per set with a stop between stints (dynamic programming over laps and sets;
/// counts capped at 3, so at most ~13 x 64 states). Used by the engineer to pick the next set and by the sim to pick
/// our starting tyres.
/// </summary>
public class TyrePlanner
{
    public const float Big = 1e6f;

    readonly RaceTuning t;
    readonly Dictionary<int, float> memo = new Dictionary<int, float>();
    float wet, ww, pitCost;

    public TyrePlanner(RaceTuning tuning) => t = tuning;

    /// <summary>Cheapest race-s for `laps` laps starting on a fresh set of `first` (then the sets in `have`); Big when
    /// it can't be done.</summary>
    public float WithFirst(TyreCompound first, float firstWear, int laps, int[] have, float wetness, float wingWear, float pit)
    {
        Setup(wetness, wingWear, pit);
        float best = t.StintCost(first, firstWear, laps, wet, ww);                 // run it to the end
        for (int n1 = 1; n1 < laps; n1++)
        {
            float rest = Rest(laps - n1, Cap(have[0]), Cap(have[1]), Cap(have[2]));
            if (rest >= Big) continue;
            best = Mathf.Min(best, t.StintCost(first, firstWear, n1, wet, ww) + pitCost + rest);
        }
        return best;
    }

    /// <summary>The best slick to start on for a race of `laps` laps with these sets (the start set included).</summary>
    public TyreCompound BestStart(int laps, int[] have, float wetness, float wingWear, float pit, TyreCompound fallback)
    {
        float best = Big;
        var pick = fallback;
        for (int k = 0; k < 3; k++)
        {
            if (have[k] < 1) continue;
            var h = (int[])have.Clone();
            h[k]--;
            float cost = WithFirst((TyreCompound)k, 0f, laps, h, wetness, wingWear, pit);
            if (cost < best) { best = cost; pick = (TyreCompound)k; }
        }
        return pick;
    }

    static int Cap(int n) => Mathf.Clamp(n, 0, 3);

    void Setup(float wetness, float wingWear, float pit)
    {
        if (!Mathf.Approximately(wetness, wet) || !Mathf.Approximately(wingWear, ww) || !Mathf.Approximately(pit, pitCost)) memo.Clear();
        wet = wetness; ww = wingWear; pitCost = pit;
    }

    float Rest(int laps, int s, int m, int h)
    {
        if (laps <= 0) return 0f;
        int key = laps * 1000 + s * 100 + m * 10 + h;
        if (memo.TryGetValue(key, out var v)) return v;
        float best = Big;
        int[] left = { s, m, h };
        for (int k = 0; k < 3; k++)
        {
            if (left[k] <= 0) continue;
            left[k]--;
            for (int n = 1; n <= laps; n++)
            {
                float more = n < laps ? Rest(laps - n, left[0], left[1], left[2]) : 0f;
                if (more >= Big) continue;
                float cost = t.StintCost((TyreCompound)k, 0f, n, wet, ww) + (n < laps ? pitCost : 0f) + more;
                if (cost < best) best = cost;
            }
            left[k]++;
        }
        memo[key] = best;
        return best;
    }
}
