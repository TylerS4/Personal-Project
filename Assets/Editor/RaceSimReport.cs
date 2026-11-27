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
    public static RaceSim Simulate(RaceTuning tuning, int laps, int seed, float step = 0.25f, bool slicksInRain = false, bool ourLowWing = false,
                                   System.Func<EngineerBrain, int, bool> scPolicy = null, System.Action<EngineerBrain> onBrain = null)
    {
        var sim = new RaceSim(tuning, laps, seed) { autoCrew = true, autoCrewSlicksInRain = slicksInRain };
        sim.SetOurWing(ourLowWing);
        var engineer = new EngineerBrain(sim);
        // Safety car offers: the given policy, or what the engineer recommends.
        engineer.AutoAnswer = scPolicy ?? ((b, i) => b.Recommend(i));
        onBrain?.Invoke(engineer);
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

    [MenuItem("Tools/Pit Stop/Race Sim Crew Tasks Table")]
    public static void TasksMenu() => Debug.Log(TasksTable(8, 1, 60, 32f) + "\n" + TasksTable(12, 1, 60, 32f));

    /// <summary>Crew tasks balance: the same seeds with the automatic crew doing the tasks (flap changes made, debris
    /// pulled, box kept clear) vs ignoring them (flap missed, debris left in, TYRE IN BOX from the 2nd stop).</summary>
    public static string TasksTable(int laps, int firstSeed, int count, float crewStationary, RaceTuning tuning = null)
    {
        float[] pts = new float[2], pos = new float[2], time = new float[2];
        int better = 0, worse = 0, flapCalls = 0, debrisStops = 0, stops = 0;
        for (int seed = firstSeed; seed < firstSeed + count; seed++)
        {
            float[] seedPts = new float[2];
            for (int k = 0; k < 2; k++)
            {
                var t = tuning != null ? Object.Instantiate(tuning) : ScriptableObject.CreateInstance<RaceTuning>();
                t.autoCrewStationary = crewStationary;
                t.autoCrewTasks = k == 0;
                int calls = 0;
                var sim = Simulate(t, laps, seed, 0.25f, false, false, null,
                                   b => b.Called += c => { if (c.flap != 0) calls++; });
                var a = sim.cars[0]; var bcar = sim.cars[1];
                seedPts[k] = sim.Points(a) + sim.Points(bcar) - (a.position + bcar.position) * 0.01f;
                pts[k] += sim.Points(a) + sim.Points(bcar);
                pos[k] += (a.position + bcar.position) * 0.5f;
                time[k] += (float)((a.finishTime + bcar.finishTime) * 0.5);
                if (k == 1) { flapCalls += calls; debrisStops += a.debrisLeftTotal > 0 ? 1 : 0; debrisStops += bcar.debrisLeftTotal > 0 ? 1 : 0; stops += a.stops + bcar.stops; }
                Object.DestroyImmediate(t);
            }
            if (seedPts[0] > seedPts[1]) better++; else if (seedPts[0] < seedPts[1]) worse++;
        }
        return $"CREW TASKS TABLE  {laps} laps, seeds {firstSeed}..{firstSeed + count - 1}, crew {crewStationary:0} race-s, random weather\n" +
               $"tasks done:    {pts[0] / count:0.0} pts, avg pos {pos[0] / count:0.0}, finish {time[0] / count:0} race-s\n" +
               $"tasks ignored: {pts[1] / count:0.0} pts, avg pos {pos[1] / count:0.0}, finish {time[1] / count:0} race-s\n" +
               $"doing them better in {better}/{count} races, worse in {worse}; per race: {(float)flapCalls / count:0.0} flap calls, " +
               $"{(float)stops / count:0.0} stops, cars with debris left {(float)debrisStops / count:0.0}";
    }

    [MenuItem("Tools/Pit Stop/Race Sim Safety Car Table")]
    public static void SafetyCarMenu() => Debug.Log(SafetyCarTable(8, 1, 60, 0, 32f) + "\n" + SafetyCarTable(12, 1, 60, 0, 32f) +
                                                    "\n" + SafetyCarTable(12, 1, 60, -1, 32f));

    /// <summary>Safety car balance: every race has one (forced). Per seed three races in lockstep: both cars stay out,
    /// box car 1 only, box car 2 only. For the boxed car: positions / points won vs staying out on the same seed,
    /// binned by how worn its tyres were when the offer opened; plus what the stop cost in race-s vs staying out
    /// (measured right after it rejoined).</summary>
    public static string SafetyCarTable(int laps, int firstSeed, int count, int scenario, float crewStationary, RaceTuning tuning = null)
    {
        float[] edges = { 0.2f, 0.4f, 0.6f, 0.8f, 99f };
        string[] binNames = { "0-20 %", "20-40 %", "40-60 %", "60-80 %", "80 %+" };
        int nb = edges.Length;
        var n = new int[nb]; var better = new int[nb]; var worse = new int[nb];
        var dPos = new float[nb]; var dPts = new float[nb]; var recBox = new int[nb];
        float costSum = 0f; int costN = 0, noOffer = 0, aiStops = 0, scRaces = 0;
        float windowLaps = 0f; int windows = 0;

        for (int seed = firstSeed; seed < firstSeed + count; seed++)
        {
            var sims = new RaceSim[3];
            var brains = new EngineerBrain[3];
            var ts = new RaceTuning[3];
            bool[] recommend = new bool[2];
            for (int k = 0; k < 3; k++)
            {
                var t = tuning != null ? Object.Instantiate(tuning) : ScriptableObject.CreateInstance<RaceTuning>();
                t.forceScenario = scenario;
                t.forceSafetyCar = 1;
                t.autoCrewStationary = crewStationary;
                ts[k] = t;
                var sim = new RaceSim(t, laps, seed) { autoCrew = true };
                var brain = new EngineerBrain(sim);
                int boxCar = k - 1;                                       // -1 none, 0 car 1, 1 car 2
                if (k == 0) brain.AutoAnswer = (b, i) => { recommend[i] = b.Recommend(i); return false; };
                else brain.AutoAnswer = (b, i) => i == boxCar;
                sim.Start();
                sims[k] = sim; brains[k] = brain;
            }
            if (!sims[0].SafetyCarPlanned) { for (int k = 0; k < 3; k++) Object.DestroyImmediate(ts[k]); continue; }
            scRaces++;
            int[] stopsBefore = { -1, -1 };
            bool[] measured = new bool[2];
            int guard = 0;
            while (!(sims[0].finished && sims[1].finished && sims[2].finished) && guard++ < 400000)
            {
                for (int k = 0; k < 3; k++) if (!sims[k].finished) { sims[k].Tick(0.25f); brains[k].Tick(); }
                for (int car = 0; car < 2; car++)
                {
                    var boxed = sims[car + 1].cars[car];
                    var stay = sims[0].cars[car];
                    if (stopsBefore[car] < 0 && sims[car + 1].SafetyCarOut) stopsBefore[car] = boxed.stops;
                    if (!measured[car] && stopsBefore[car] >= 0 && boxed.stops > stopsBefore[car] && brains[car + 1].offers[car].state == SafetyCarOffer.OfferState.Accepted)
                    {
                        measured[car] = true;
                        costSum += (float)(stay.progress - boxed.progress) * sims[0].tuning.baseLap;
                        costN++;
                    }
                }
            }
            aiStops += CountAiScStops(sims[0]);
            for (int car = 0; car < 2; car++)
            {
                var o = brains[0].offers[car];
                if (o.state == SafetyCarOffer.OfferState.None) { noOffer++; continue; }
                windowLaps += o.lapsAtOpen; windows++;
                int b = 0; while (o.wearAtOpen >= edges[b]) b++;
                var stay = sims[0].cars[car];
                var boxed = sims[car + 1].cars[car];
                n[b]++;
                dPos[b] += stay.position - boxed.position;            // + = boxing gained places
                float p = sims[car + 1].Points(boxed) - sims[0].Points(stay);
                dPts[b] += p;
                if (boxed.position < stay.position) better[b]++;
                else if (boxed.position > stay.position) worse[b]++;
                if (recommend[car]) recBox[b]++;
            }
            for (int k = 0; k < 3; k++) Object.DestroyImmediate(ts[k]);
        }

        var sb = new StringBuilder();
        sb.AppendLine($"SAFETY CAR TABLE  {laps} laps, scenario {scenario}, seeds {firstSeed}..{firstSeed + count - 1} ({scRaces} races), crew {crewStationary:0} race-s");
        sb.AppendLine($"stop cost under SC vs staying out: {(costN > 0 ? costSum / costN : 0):0.0} race-s (normal stop ~{(tuning != null ? tuning.pitCostEstimate : 63.5f):0}); " +
                      $"AI cars pitting under it per race: {(scRaces > 0 ? (float)aiStops / scRaces : 0):0.0}; offer window avg {(windows > 0 ? windowLaps / windows : 0):0.00} laps; no offer (already called / in pit) {noOffer}");
        sb.AppendLine("tyre wear at the offer | cars | box better / worse / same | avg places won by boxing | avg points | engineer says box");
        for (int b = 0; b < nb; b++)
        {
            if (n[b] == 0) { sb.AppendLine($"{binNames[b],-8} | 0"); continue; }
            sb.AppendLine($"{binNames[b],-8} | {n[b],4} | {better[b],3} / {worse[b],3} / {n[b] - better[b] - worse[b],3} | {dPos[b] / n[b],6:+0.00;-0.00} | " +
                          $"{dPts[b] / n[b],6:+0.0;-0.0} | {100f * recBox[b] / n[b]:0} %");
        }
        return sb.ToString();
    }

    // AI cars whose stop started while the safety car was out.
    static int CountAiScStops(RaceSim sim) => sim.AiScStops;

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
