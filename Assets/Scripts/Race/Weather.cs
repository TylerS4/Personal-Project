using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Race weather: a seeded list of showers (start, end, intensity in race seconds) and a track wetness 0..1 that
/// follows the rain gradually (wets toward the shower's intensity, dries slowly afterwards).
/// Dry &lt; 0.15, Damp up to 0.5, Wet above. The forecast simulates forward from now with a small timing error.
/// Plain C#, part of the sim.
/// </summary>
public class Weather
{
    public enum State { Dry, Damp, Wet }

    public struct Shower { public float start, end, intensity; }

    readonly RaceTuning tuning;
    readonly List<Shower> showers = new List<Shower>();
    readonly float forecastShift;          // race-s the forecast is off by (fixed for the race)

    public float Wetness { get; private set; }
    public float Rain { get; private set; }             // intensity falling right now (0 = none)
    public int Scenario { get; }
    public IReadOnlyList<Shower> Showers => showers;

    public State Now => StateOf(Wetness);
    public static State StateOf(float w) => w < 0.15f ? State.Dry : w < 0.5f ? State.Damp : State.Wet;

    /// <summary>raceLength in race-s (laps x base lap).</summary>
    public Weather(RaceTuning tuning, System.Random rng, float raceLength, int scenarioOverride = -1)
    {
        this.tuning = tuning;
        forecastShift = ((float)rng.NextDouble() * 2f - 1f) * tuning.forecastError * tuning.baseLap;
        float R() => (float)rng.NextDouble();

        Scenario = 0;
        if (tuning.weatherEnabled)
        {
            if (scenarioOverride >= 0) Scenario = scenarioOverride;
            else if (tuning.forceScenario >= 0) Scenario = tuning.forceScenario;
            else
            {
                float total = 0f, pick;
                foreach (float w in tuning.scenarioWeights) total += w;
                pick = R() * total;
                for (int i = 0; i < tuning.scenarioWeights.Length; i++)
                {
                    pick -= tuning.scenarioWeights[i];
                    if (pick <= 0f) { Scenario = i; break; }
                }
            }
        }
        switch (Scenario)
        {
            case 1:   // rain arrives in the second half and stays
                showers.Add(new Shower { start = raceLength * Mathf.Lerp(0.40f, 0.62f, R()), end = raceLength * 2f,
                                         intensity = Mathf.Lerp(0.55f, 1f, R()) });
                break;
            case 2:   // a shower passes, then it dries
            {
                float start = raceLength * Mathf.Lerp(0.22f, 0.40f, R());
                showers.Add(new Shower { start = start, end = start + tuning.baseLap * Mathf.Lerp(2f, 3f, R()),
                                         intensity = Mathf.Lerp(0.5f, 0.9f, R()) });
                break;
            }
            case 3:   // wet start, the rain stops early and the track dries
                Wetness = Mathf.Lerp(0.6f, 0.9f, R());
                showers.Add(new Shower { start = -1f, end = raceLength * Mathf.Lerp(0.04f, 0.12f, R()), intensity = Wetness });
                break;
        }
        Rain = RainAt(0f);
    }

    public float RainAt(float t)
    {
        foreach (var s in showers) if (t >= s.start && t < s.end) return s.intensity;
        return 0f;
    }

    public void Tick(float raceTime, float dt)
    {
        Rain = RainAt(raceTime);
        Wetness = Step(Wetness, Rain, dt);
    }

    float Step(float w, float rain, float dt) =>
        rain > 0f ? Mathf.MoveTowards(w, rain, tuning.wetRate * dt)
                  : Mathf.Max(0f, w - tuning.dryRate * dt);

    /// <summary>Wetness expected `ahead` race-s from now (what the engineer believes: the rain's timing can be off).</summary>
    public float Forecast(float raceTime, float ahead)
    {
        float w = Wetness;
        const float step = 5f;
        for (float t = 0f; t < ahead; t += step)
            w = Step(w, RainAt(raceTime + t - forecastShift), Mathf.Min(step, ahead - t));
        return w;
    }

    /// <summary>Race-s until the forecast says rain starts (or stops, when it is raining); -1 = no change coming.</summary>
    public float SecondsToChange(float raceTime, out bool rainStarts)
    {
        float now = raceTime - forecastShift;
        bool raining = RainAt(now) > 0f;
        rainStarts = !raining;
        float best = -1f;
        foreach (var s in showers)
        {
            float edge = raining ? s.end : s.start;
            if (edge > now && (best < 0f || edge - now < best)) best = edge - now;
        }
        return best;
    }
}
