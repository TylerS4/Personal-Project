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
    public static RaceSim Simulate(RaceTuning tuning, int laps, int seed, float step = 0.25f, bool slicksInRain = false)
    {
        var sim = new RaceSim(tuning, laps, seed) { autoCrew = true, autoCrewSlicksInRain = slicksInRain };
        var engineer = new EngineerBrain(sim);
        sim.Start();
        int guard = 0;
        while (!sim.finished && guard++ < 200000) { sim.Tick(step); engineer.Tick(); }
        if (!sim.finished) Debug.LogError($"[RaceSim] seed {seed} did not finish");
        return sim;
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
