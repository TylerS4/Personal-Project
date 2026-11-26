using UnityEngine;

/// <summary>
/// Every tuning number of the race in one asset (Assets/Settings/RaceTuning.asset, made by the scene builder).
/// The field defaults below are the tuned values, so a fresh CreateInstance (headless tests) plays the same race.
/// "race-s" = seconds of race time; real seconds = race-s / compression.
/// </summary>
[CreateAssetMenu(menuName = "Pit Stop/Race Tuning")]
public class RaceTuning : ScriptableObject
{
    [System.Serializable]
    public class Entry
    {
        public int number;
        public string code;        // three letters on the tower
        public string driver;
        public int team;           // index into teams
        public float pace;         // s per lap vs the base (negative = faster)
        public int grid;           // start position 1..10
    }

    [System.Serializable]
    public class Team
    {
        public string name;
        public Color colour;
    }

    [Header("Field")]
    public string circuitName = "HARROWGATE RING";
    public Team[] teams =
    {
        new Team { name = "Kestrel GP",    colour = new Color(0.16f, 0.45f, 1.00f) },   // ours (blue)
        new Team { name = "Verdant",       colour = new Color(0.10f, 0.70f, 0.45f) },
        new Team { name = "Scarlet Forge", colour = new Color(0.90f, 0.12f, 0.12f) },
        new Team { name = "Ember Racing",  colour = new Color(1.00f, 0.50f, 0.05f) },
        new Team { name = "Solaris GP",    colour = new Color(0.95f, 0.80f, 0.10f) },
    };
    // Entries 0 and 1 are our two cars.
    public Entry[] entries =
    {
        new Entry { number = 1,  code = "VEG", driver = "Ines Vega",    team = 0, pace =  0.00f, grid = 5 },
        new Entry { number = 2,  code = "HOL", driver = "Danny Holt",   team = 0, pace =  0.10f, grid = 8 },
        new Entry { number = 14, code = "BRA", driver = "Lena Brandt",  team = 1, pace =  0.25f, grid = 6 },
        new Entry { number = 15, code = "OYE", driver = "Tobi Oyelaran", team = 1, pace = 0.45f, grid = 9 },
        new Entry { number = 21, code = "MOR", driver = "Luca Moretti", team = 2, pace = -0.50f, grid = 1 },
        new Entry { number = 22, code = "KAL", driver = "Janis Kalnins", team = 2, pace = -0.30f, grid = 3 },
        new Entry { number = 33, code = "DUB", driver = "Remy Dubois",  team = 3, pace = -0.35f, grid = 2 },
        new Entry { number = 34, code = "NAK", driver = "Kenji Nakada", team = 3, pace = -0.10f, grid = 4 },
        new Entry { number = 41, code = "REY", driver = "Mateo Reyes",  team = 4, pace =  0.30f, grid = 7 },
        new Entry { number = 42, code = "LIN", driver = "Elsa Lindholm", team = 4, pace = 0.60f, grid = 10 },
    };

    [Header("Race length and time")]
    public int lapsShort = 8;
    public int lapsNormal = 12;
    public float compressionShort = 4.1f;      // race-s per real second (90 s lap = 22 s real)
    public float compressionNormal = 3.6f;     // 90 s lap = 25 s real
    [Range(0.05f, 1f)] public float pitSlowFactor = 0.2f;   // sim speed while one of our cars is stopped / queued
    public float pitLaneLossExtra = 0f;        // extra race-s added to each of our stops (on top of the real drive in/out)
    public float devFastFactor = 4f;           // Editor key T

    [Header("Lap time (race-s)")]
    public float baseLap = 90f;
    public float lapNoise = 0.25f;             // sigma, new value every lap
    public float gridGap = 0.0030f;            // lap fraction between grid slots
    public float[] compoundPace = { -1.6f, 0f, 0.9f, 0f, 0f };   // Soft, Medium, Hard, Inter, Wet (rain tyres: see wet tables)
    public float[] compoundLife = { 2.0f, 3.0f, 4.2f, 4.5f, 5.5f };      // laps until worn out (at wear multiplier 1)
    public float wearPenalty = 6.0f;           // s per lap at the end of the life (grows with the square)
    public float wearCliff = 6.0f;             // extra s per lap for each lap-of-life past the end
    public float damagedWingPace = 1.5f;       // s per lap with a damaged front wing
    public float mixedCompoundPace = 0.8f;     // s per lap on mixed compounds

    [Header("Wet track (wetness 0..1)")]
    public float slickWetStart = 0.15f;        // slicks lose time above this
    public float slickWetMax = 25f;            // s per lap on slicks at wetness 1
    public float slickWetPower = 1.2f;
    public float interDry = 5f, interWet = 6f; // Inter: penalty on a dry track / at wetness 1
    public float interLow = 0.35f, interHigh = 0.65f;   // its happy window
    public float interDryWear = 3f;            // wear multiplier on a dry track (fades to 1 inside the window)
    public float wetDry = 8f, wetMid = 3f;     // Wet: penalty on a dry track / at wetness 0.5
    public float wetHappy = 0.8f;              // no penalty above this
    public float wetDryWear = 4f;
    public float crossoverInter = 0.30f;       // above this an Inter beats a slick
    public float crossoverWet = 0.72f;         // above this a Wet beats an Inter

    [Header("Weather")]
    public bool weatherEnabled = true;
    public int forceScenario = -1;             // -1 random; 0 dry, 1 late rain, 2 passing shower, 3 wet start drying
    public float[] scenarioWeights = { 0.30f, 0.35f, 0.20f, 0.15f };
    public float wetRate = 0.008f;             // wetness per race-s while it rains (toward the rain's intensity)
    public float dryRate = 0.004f;             // wetness per race-s lost when it's dry
    public float forecastError = 0.5f;         // laps the forecast can be off by

    [Header("Pit stops")]
    public float pitEntryX = -0.40f;           // circuit x where the pit lane leaves the main straight (box at x 0)
    // 2026-11-26: CarPath Entry/Exit moved from x +-60 to +-76 (beyond the footbridges): +32 m at 22 m/s = +1.45 s real
    // = +5.2 race-s (Normal) / +6.0 (Short) for our real cars, so the AI lane time and the stop cost moved up by 5.5.
    public float aiPitLane = 33.5f;            // race-s driving in + out (our real cars take about the same)
    public float pitCostEstimate = 63.5f;      // race-s a stop costs in all: strategy only stops when it saves more
    public Vector2 aiStationary = new Vector2(27f, 37f);   // race-s standing still (same scale as the player's stop)
    public Vector2 aiWearThreshold = new Vector2(0.85f, 1.15f);
    public float aiWrongRainTyre = 0.12f;      // chance an AI picks the neighbouring rain compound
    public int aiWeatherDelayMax = 2;          // laps an AI may wait on the wrong tyre class
    public float aiIncidentChance = 0.02f;     // per lap: loses a few seconds
    public Vector2 aiIncidentLoss = new Vector2(3f, 8f);
    public float autoCrewStationary = 32f;     // headless tests: our cars' stationary time when no real crew exists

    [Header("Our cars")]
    public TyreCompound startCompoundCar1 = TyreCompound.Medium;
    public TyreCompound startCompoundCar2 = TyreCompound.Soft;
    public float wingDamageChance = 0.03f;     // per lap, per car
    public float boxWarningLaps = 1.3f;        // the engineer calls the stop this many laps before pit entry
    public float engineerWearTarget = 0.95f;   // plan the stop for the lap where wear reaches this
    public float stackWindow = 55f;            // race-s: two of our stops closer than this are a double-stack
    public float yourCallChance = 0.6f;        // a rain stop becomes "your call" this often (never the first stop)
    public float finishTimeout = 1.5f;         // laps after the winner before unfinished cars are classified as they are

    [Header("Points")]
    public int[] points = { 25, 18, 15, 12, 10, 8, 6, 4, 2, 1 };

    public float Compression(bool shortRace) => shortRace ? compressionShort : compressionNormal;
    public int Laps(bool shortRace) => shortRace ? lapsShort : lapsNormal;

    /// <summary>Slick / Inter / Wet as 0 / 1 / 2.</summary>
    public static int TyreClass(TyreCompound c) => c == TyreCompound.Inter ? 1 : c == TyreCompound.Wet ? 2 : 0;

    /// <summary>The tyre class that is fastest at this wetness.</summary>
    public int BestClass(float wetness) => wetness < crossoverInter ? 0 : wetness < crossoverWet ? 1 : 2;

    /// <summary>Seconds per lap a compound loses because of the track's wetness.</summary>
    public float WetPenalty(TyreCompound c, float w)
    {
        switch (TyreClass(c))
        {
            case 0:
                return w <= slickWetStart ? 0f
                     : slickWetMax * Mathf.Pow((w - slickWetStart) / (1f - slickWetStart), slickWetPower);
            case 1:
                if (w < interLow) return interDry * (1f - w / interLow);
                if (w > interHigh) return interWet * (w - interHigh) / (1f - interHigh);
                return 0f;
            default:
                if (w >= wetHappy) return 0f;
                return w < 0.5f ? Mathf.Lerp(wetDry, wetMid, w / 0.5f) : Mathf.Lerp(wetMid, 0f, (w - 0.5f) / (wetHappy - 0.5f));
        }
    }

    /// <summary>Wear multiplier: rain tyres overheat on a dry track.</summary>
    public float WearMultiplier(TyreCompound c, float w)
    {
        switch (TyreClass(c))
        {
            case 1: return Mathf.Lerp(interDryWear, 1f, Mathf.Clamp01(w / interLow));
            case 2: return Mathf.Lerp(wetDryWear, 1f, Mathf.Clamp01(w / 0.5f));
            default: return 1f;
        }
    }

    /// <summary>Race-s a tyre set costs over the next `laps` laps: compound pace + wear, starting at startWear.</summary>
    public float StintCost(TyreCompound c, float startWear, int laps, float wetness)
    {
        float life = compoundLife[(int)c] / WearMultiplier(c, wetness), cost = 0f;
        for (int k = 0; k < laps; k++)
            cost += compoundPace[(int)c] + WearPenalty(c, startWear + (k + 0.5f) / life) + WetPenalty(c, wetness);
        return cost;
    }

    /// <summary>The slick that is cheapest over the laps left.</summary>
    public TyreCompound BestSlick(int laps)
    {
        var best = TyreCompound.Soft;
        float bestCost = float.MaxValue;
        for (int i = 0; i < 3; i++)
        {
            float cost = StintCost((TyreCompound)i, 0f, laps, 0f);
            if (cost < bestCost) { bestCost = cost; best = (TyreCompound)i; }
        }
        return best;
    }

    /// <summary>Seconds per lap lost to tyre wear (wear = fraction of the life used; past 1 the cliff adds up).</summary>
    public float WearPenalty(TyreCompound c, float wear)
    {
        float p = wearPenalty * wear * wear;
        if (wear > 1f) p += wearCliff * (wear - 1f) * compoundLife[(int)c];
        return p;
    }
}
