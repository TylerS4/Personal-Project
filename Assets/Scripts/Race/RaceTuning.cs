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
    public float boxWarningLaps = 1.5f;        // the engineer calls the stop this many laps before pit entry (1.3 before the crew tasks)
    public float engineerWearTarget = 0.95f;   // plan the stop for the lap where wear reaches this
    public float stackWindow = 55f;            // race-s: our two cars' stops are called at least this far apart (no double-stacks)
    public float yourCallChance = 0.6f;        // a rain stop becomes "your call" this often (never the first stop)
    public float finishTimeout = 1.5f;         // laps after the winner before unfinished cars are classified as they are

    [Header("Rear wing setup (chosen before the race; High = the baseline)")]
    public float lowWingDryPace = -1.0f;       // s per lap with the Low wing (less drag on the straights)
    public float lowWingWetLoss = 3.2f;        // extra s per lap at wetness 1 (linear): Low is slower above ~0.31
    public float lowWingWear = 1.02f;          // tyre wear multiplier with Low (the rears slide more; tyres run past their life, so small)
    public float highWingWear = 1.0f;          // High = the tuned baseline (kinder on the tyres than Low)
    public float aiLowWingChance = 0.6f;       // an AI team's chance of Low with a 0% rain forecast ...
    public float aiLowWingRainWeight = 1.1f;   // ... minus this x the rain chance
    // Pre-race forecast: "chance of rain" (%) shown on the setup board, drawn from this range per scenario
    // (dry, late rain, passing shower, wet start); it overlaps on purpose, so the forecast is a hint, not the answer.
    public Vector2[] forecastRainChance = { new Vector2(10, 45), new Vector2(45, 80), new Vector2(30, 65), new Vector2(40, 70) };

    /// <summary>s per lap the rear wing adds at this wetness (Low: faster dry, slower wet; High: 0).</summary>
    public float WingPace(bool low, float wetness) => low ? lowWingDryPace + lowWingWetLoss * wetness : 0f;
    /// <summary>Tyre wear multiplier of the rear wing.</summary>
    public float WingWear(bool low) => low ? lowWingWear : highWingWear;

    [Header("Safety car (once per race at most)")]
    [Range(0, 1)] public float scChance = 0.4f;            // chance a race has one
    public int forceSafetyCar = -1;                        // -1 roll scChance, 0 never, 1 always (tests, balance tables)
    public int scEarliestLap = 3;                          // not in the first 2 laps ...
    public int scLastLapsFree = 2;                         // ... nor the last 2
    public int scRacingLapsAfter = 2;                      // green flag with at least this many laps still to race
    public Vector2Int scLaps = new Vector2Int(2, 3);       // laps of the leader with "SAFETY CAR" (min, max incl.)
    public Vector2 scDeployFraction = new Vector2(0.05f, 0.45f);   // where in the leader's lap it comes out
    public float scLapFactor = 1.6f;                       // lap time behind the safety car = baseLap x this (stop ~half price)
    public float scCatchUpFactor = 1.25f;                  // cars closing up on the train lap at baseLap x this at most
    public float scGap = 1.0f;                             // s (tower gap) the train bunches to
    public float scWear = 0.3f;                            // tyre wear multiplier under the safety car
    public float scPitCost = 0.5f;                         // strategy: a stop costs this x pitCostEstimate under it
    public Vector2 scAiPitWear = new Vector2(0.30f, 0.60f);// AI cars on tyres past this (per stint) consider the cheap stop
    [Range(0, 1)] public float scAiPitChance = 0.85f;      // ... and take it this often (when it pays)
    public float scTimeBoost = 1.5f;                       // sim runs this much faster under it while no stop of ours runs
    public float scOfferMinLaps = 0.5f;                    // the offer is for a pit entry at least this far ahead (~12 s real at least)

    [Header("Crew tasks (flap adjust, sidepod debris, used tyres)")]
    [Range(0, 1)] public float flapCallChance = 0.35f;     // a stop call asks for a front wing flap change this often
    public Vector2Int flapClicks = new Vector2Int(1, 2);   // clicks asked for (either direction)
    public float flapBonus = 0.25f;                        // s per lap faster for the stint when the change was made
    public float flapPenalty = 0.5f;                       // s per lap slower for the stint when skipped / wrong
    [Range(0, 1)] public float debrisChance = 0.2f;        // one of our cars arrives with sidepod debris (per stop)
    public Vector2Int debrisPieces = new Vector2Int(1, 3);
    public float debrisLossPerLap = 0.4f;                  // s per lap per piece left in, growing each lap of the stint
    public float debrisLossMax = 3f;                       // s per lap at most
    public float tyreInBoxPenalty = 3f;                    // headless model of PitStopTimer's TYRE IN BOX (per wheel ...
    public int tyreInBoxMax = 2;                           // ... at most this many)
    public bool autoCrewTasks = true;                      // headless: the automatic crew does the tasks
    public float autoCrewTaskTime = 2f;                    // race-s the automatic crew spends per flap change / debris piece

    /// <summary>s per lap a car loses to debris left in its sidepod (grows with the laps since its stop).</summary>
    public float DebrisLoss(int pieces, float lapsIntoStint) =>
        pieces <= 0 ? 0f : Mathf.Min(debrisLossMax, debrisLossPerLap * pieces * Mathf.Max(0f, lapsIntoStint));

    [Header("Tyre allocation (sets per team per race: Soft, Medium, Hard, Inter, Wet; a set = 2 front + 2 rear)")]
    public int[] allocationShort = { 2, 2, 1, 2, 1 };
    public int[] allocationNormal = { 2, 2, 2, 2, 2 };
    public bool unlimitedTyres;                            // Easy (and practice): no allocation
    public float aiUsedSetWear = 0.45f;                    // an AI team out of a compound fits a used set this worn

    public int[] Allocation(bool shortRace) => shortRace ? allocationShort : allocationNormal;

    [Header("Points")]
    public int[] points = { 25, 18, 15, 12, 10, 8, 6, 4, 2, 1 };

    /// <summary>Easy / Hard change these values for a race (Normal = the values above, untouched). See ForDifficulty.</summary>
    [System.Serializable]
    public class Difficulty
    {
        public string name;
        [TextArea] public string description;
        public float boxWarningLaps;           // prep time: the engineer calls this many laps before pit entry
        public Vector2 aiStationary;           // how long the AI stands still (slow AI = easier)
        public float pitCostEstimate;          // = aiPitLane + the middle of aiStationary
        public float aiWrongRainTyre;          // AI strategy mistakes
        public int aiWeatherDelayMax;
        public float penaltyScale;             // stop penalties (wrong / mixed compound, unsafe, damaged wing)
        public GameSettings.Assist gunAssist;  // default wheel gun assist (unless the player set it in Options)
        public bool stepHints;                 // pit board shows the next step during a stop
        public bool rackPrefilled;             // the rack starts each race with the called compound
        public float wingDamageChance;
        public float yourCallChance;
        public float pitSlowFactor;            // sim speed while our car is in the box
        public bool autoClearUsed;             // used wheels and the cart are cleared after each stop (no TYRE IN BOX)
        public bool unlimitedTyres;            // no tyre allocation
        public int softMediumSets;             // added to the Soft and Medium allocation (Hard: -1)
    }

    [Header("Difficulty (0 Easy, 1 Normal, 2 Hard; Normal = the values above)")]
    public Difficulty[] difficulties =
    {
        new Difficulty { name = "EASY", description = "More warning, slower rivals, half penalties, step hints, rack ready",
            boxWarningLaps = 1.8f, aiStationary = new Vector2(34f, 46f), pitCostEstimate = 73.5f, aiWrongRainTyre = 0.2f,
            aiWeatherDelayMax = 3, penaltyScale = 0.5f, gunAssist = GameSettings.Assist.Easy, stepHints = true,
            rackPrefilled = true, wingDamageChance = 0.02f, yourCallChance = 0.6f, pitSlowFactor = 0.15f, autoClearUsed = true, unlimitedTyres = true },
        new Difficulty { name = "NORMAL", description = "The standard race", penaltyScale = 1f, gunAssist = GameSettings.Assist.Normal },
        new Difficulty { name = "HARD", description = "Late calls, quick rivals, 1.5x penalties, no gun assist",
            // pitSlowFactor stays 0.2: at 0.3 a fast crew's 27 s stop cost 33 race-s, more than the quick AI's, and it
            // couldn't win any more (balance runs 2026-11-26).
            boxWarningLaps = 0.9f, aiStationary = new Vector2(24f, 32f), pitCostEstimate = 61.5f, aiWrongRainTyre = 0.05f,
            aiWeatherDelayMax = 1, penaltyScale = 1.5f, gunAssist = GameSettings.Assist.Off, stepHints = false,
            rackPrefilled = false, wingDamageChance = 0.05f, yourCallChance = 0.35f, pitSlowFactor = 0.2f, softMediumSets = -1 },
    };

    public Difficulty Level(int level) => difficulties[Mathf.Clamp(level, 0, difficulties.Length - 1)];

    /// <summary>The tuning a race at this level runs on: this asset for Normal, a runtime copy with the level's values
    /// for Easy / Hard (the asset itself never changes).</summary>
    public RaceTuning ForDifficulty(int level)
    {
        if (level == 1) return this;
        var d = Level(level);
        var t = Instantiate(this);
        t.name = name + " (" + d.name + ")";
        t.boxWarningLaps = d.boxWarningLaps;
        t.aiStationary = d.aiStationary;
        t.pitCostEstimate = d.pitCostEstimate;
        t.aiWrongRainTyre = d.aiWrongRainTyre;
        t.aiWeatherDelayMax = d.aiWeatherDelayMax;
        t.wingDamageChance = d.wingDamageChance;
        t.yourCallChance = d.yourCallChance;
        t.pitSlowFactor = d.pitSlowFactor;
        t.unlimitedTyres = d.unlimitedTyres;
        t.allocationShort = (int[])allocationShort.Clone();
        t.allocationNormal = (int[])allocationNormal.Clone();
        for (int k = 0; k < 2; k++)                    // Soft, Medium
        {
            t.allocationShort[k] = Mathf.Max(1, t.allocationShort[k] + d.softMediumSets);
            t.allocationNormal[k] = Mathf.Max(1, t.allocationNormal[k] + d.softMediumSets);
        }
        return t;
    }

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
    public float StintCost(TyreCompound c, float startWear, int laps, float wetness, float wearScale = 1f)
    {
        float life = compoundLife[(int)c] / (WearMultiplier(c, wetness) * wearScale), cost = 0f;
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
