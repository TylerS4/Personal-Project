using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Headless race sim runs (no scene, no Play mode): Tools > Pit Stop > Race Sim Report runs a batch of seeds with
/// the automatic crew and logs the result of each race, so strategy and balance can be checked quickly.
/// Run(...) is also called from tests with other settings.
/// </summary>
public static class RaceSimReport
{
    [MenuItem("Tools/Pit Stop/Race Sim Report")]
    public static void Menu() => Debug.Log(Run(12, 1, 10, -1, 24f));

    /// <summary>Runs `count` races from `firstSeed`. scenario -1 = random weather. crewStationary = our cars' stop
    /// time in race-s. Returns the report text.</summary>
    public static string Run(int laps, int firstSeed, int count, int scenario, float crewStationary, RaceTuning tuning = null,
                             bool slicksInRain = false)
    {
        var sb = new StringBuilder();
        float ourPoints = 0f, ourPos = 0f;
        for (int seed = firstSeed; seed < firstSeed + count; seed++)
        {
            var t = tuning != null ? Object.Instantiate(tuning) : ScriptableObject.CreateInstance<RaceTuning>();
            t.forceScenario = scenario;
            t.autoCrewStationary = crewStationary;
            var sim = Simulate(t, laps, seed, 0.25f, slicksInRain);
            sb.AppendLine(Describe(sim));
            ourPoints += sim.Points(sim.cars[0]) + sim.Points(sim.cars[1]);
            ourPos += sim.cars[0].position + sim.cars[1].position;
            Object.DestroyImmediate(t);
        }
        sb.AppendLine($"OUR AVERAGE: position {ourPos / (2 * count):0.0}, team points {ourPoints / count:0.0} per race " +
                      $"(crew {crewStationary:0} race-s, scenario {scenario})");
        return sb.ToString();
    }

    /// <summary>One whole race with the automatic crew; the engineer runs our two cars like in the game.</summary>
    public static RaceSim Simulate(RaceTuning tuning, int laps, int seed, float step = 0.25f, bool slicksInRain = false, bool ourLowWing = false)
    {
        var sim = new RaceSim(tuning, laps, seed) { autoCrew = true, autoCrewSlicksInRain = slicksInRain };
        sim.SetOurWing(ourLowWing);
        var engineer = new EngineerBrain(sim);
        sim.Start();
        int guard = 0;
        while (!sim.finished && guard++ < 200000) { sim.Tick(step); engineer.Tick(); }
        if (!sim.finished) Debug.LogError($"[RaceSim] seed {seed} did not finish");
        return sim;
    }

    [MenuItem("Tools/Pit Stop/Race Sim Wing Table")]
    public static void WingMenu() => Debug.Log(WingTable(8, 1, 40, 32f) + "\n" + WingTable(12, 1, 40, 32f));

    /// <summary>Rear wing balance: every weather scenario x both of our wings over the same seeds (same AI setups and
    /// weather per seed). Per cell: our average team points, average finish position, average stops.</summary>
    public static string WingTable(int laps, int firstSeed, int count, float crewStationary, RaceTuning tuning = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"REAR WING TABLE  {laps} laps, seeds {firstSeed}..{firstSeed + count - 1}, crew {crewStationary:0} race-s");
        sb.AppendLine("scenario         | HIGH pts  pos  stops | LOW pts  pos  stops | LOW better in | AI low share | forecast % (avg)");
        string[] names = { "0 dry", "1 late rain", "2 passing shower", "3 wet start" };
        for (int sc = 0; sc < 4; sc++)
        {
            float[] pts = new float[2], pos = new float[2], stops = new float[2];
            int lowWins = 0, aiLow = 0, aiCars = 0, forecast = 0;
            for (int seed = firstSeed; seed < firstSeed + count; seed++)
            {
                float[] seedPts = new float[2];
                for (int w = 0; w < 2; w++)
                {
                    var t = tuning != null ? Object.Instantiate(tuning) : ScriptableObject.CreateInstance<RaceTuning>();
                    t.forceScenario = sc;
                    t.autoCrewStationary = crewStationary;
                    var sim = Simulate(t, laps, seed, 0.25f, false, w == 1);
                    var a = sim.cars[0]; var b = sim.cars[1];
                    seedPts[w] = sim.Points(a) + sim.Points(b) - (a.position + b.position) * 0.01f;   // ties: positions
                    pts[w] += sim.Points(a) + sim.Points(b);
                    pos[w] += (a.position + b.position) * 0.5f;
                    stops[w] += (a.stops + b.stops) * 0.5f;
                    if (w == 0)
                    {
                        forecast += sim.ForecastRainChance;
                        for (int i = 2; i < sim.cars.Length; i++) { aiCars++; if (sim.cars[i].lowWing) aiLow++; }
                    }
                    Object.DestroyImmediate(t);
                }
                if (seedPts[1] > seedPts[0]) lowWins++;
            }
            sb.AppendLine($"{names[sc],-16} | {pts[0] / count,7:0.0} {pos[0] / count,4:0.0} {stops[0] / count,5:0.0}  | " +
                          $"{pts[1] / count,6:0.0} {pos[1] / count,4:0.0} {stops[1] / count,5:0.0}  | {lowWins,3}/{count} races  | " +
                          $"{100f * aiLow / aiCars,5:0}%      | {forecast / (float)count:0}");
        }
        return sb.ToString();
    }

    public static string Describe(RaceSim sim)
    {
        var sb = new StringBuilder();
        sb.Append($"seed {sim.seed} weather {sim.weather.Scenario} time {sim.time:0}s | ");
        foreach (int i in sim.order)
        {
            var c = sim.cars[i];
            string gap = c.position == 1 ? "" : c.lapsDown > 0 ? $"+{c.lapsDown}L" : $"+{c.gap:0.0}";
            sb.Append($"{c.position}.{(c.ours ? "*" : "")}{c.entry.code}{gap} {c.stops}st {c.compound.ToString()[0]}  ");
        }
        return sb.ToString();
    }
}
