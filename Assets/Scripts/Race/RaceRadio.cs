using UnityEngine;

/// <summary>
/// What the race engineer says on the radio: listens to the engineer, the race and the pit box and queues voice
/// lines (ids from Docs/VoiceLines.md) on RadioVoice. Box calls about a lap ahead ("Car one. Box next lap. Mediums."),
/// a reminder when the car is about to come in, wing damage, rain forecasts, a word after each stop, last lap and
/// the finish. Safety car: out, the "box this lap? your call" offer, boxing / staying out per car, too-late presses,
/// in this lap, green flag. Only speaks during a race.
/// </summary>
public class RaceRadio : MonoBehaviour
{
    [SerializeField] RaceDirector director;
    [SerializeField] Engineer engineer;
    [SerializeField] RadioVoice voice;
    [SerializeField] CrewTasks tasks;

    [SerializeField] float goodStop = 30f;             // s: a stop at or under this gets "Good stop."
    [SerializeField] float slowStop = 50f;             // s: a stop over this gets "Slow stop."
    [SerializeField] float reminderLaps = 0.45f;       // "Box this lap" when the car is this close to the pit entry

    static readonly string[] CompoundLine = { "softs", "mediums", "hards", "inters", "wets" };
    static readonly string[] CarLine = { "car_1", "car_2" };

    RaceSim sim;
    readonly bool[] reminded = new bool[2];
    int rainStage;                 // 0 nothing said, 1 "in two laps", 2 "next lap", 3 "raining"
    bool wasRaining, saidDrying, saidLastLap, saidFinish;
    bool offerPending, offerSaid;
    readonly bool[] saidTooLate = new bool[2];
    readonly int[] hotStint = { -1, -1 };              // stop count when "overheating" was last said
    readonly System.Collections.Generic.List<string> parts = new System.Collections.Generic.List<string>(8);
    static readonly string[] ClickLine = { "clicks_1", "clicks_1", "clicks_2", "clicks_2" };

    void OnEnable()
    {
        director.RacePrepared += OnPrepared;
        director.RaceStarted += OnStarted;
        director.RaceCleared += OnCleared;
        director.StopDone += OnStopDone;
        engineer.Called += OnCalled;
        engineer.OfferOpened += OnOfferOpened;
        engineer.OfferAnswered += OnOfferAnswered;
        engineer.OfferRefused += OnOfferRefused;
        GameFlow.SetupChosen += OnSetup;
        if (tasks != null) tasks.DebrisFound += OnDebris;
    }

    void OnDisable()
    {
        director.RacePrepared -= OnPrepared;
        director.RaceStarted -= OnStarted;
        director.RaceCleared -= OnCleared;
        director.StopDone -= OnStopDone;
        engineer.Called -= OnCalled;
        engineer.OfferOpened -= OnOfferOpened;
        engineer.OfferAnswered -= OnOfferAnswered;
        engineer.OfferRefused -= OnOfferRefused;
        GameFlow.SetupChosen -= OnSetup;
        if (tasks != null) tasks.DebrisFound -= OnDebris;
    }

    // "Car two. Debris in the left sidepod." (race only)
    void OnDebris(PitCarController car, int side, int pieces)
    {
        if (sim == null) return;
        int i = Mathf.Clamp(car.CarNumber - 1, 0, 1);
        voice.Say(CarLine[i], side == 0 ? "debris_left" : "debris_right");
    }

    void OnPrepared()
    {
        sim = director.Sim;
        sim.WingDamaged += OnWingDamaged;
        sim.LapCompleted += OnLap;
        sim.PitEntry += OnPitEntry;
        sim.PitPostponed += OnPostponed;
        sim.SafetyCarDeployed += OnScOut;
        sim.SafetyCarInThisLap += () => voice.Say("sc_in");
        sim.SafetyCarEnded += () => voice.Say("sc_green");
        offerPending = offerSaid = false;
        saidTooLate[0] = saidTooLate[1] = false;
        hotStint[0] = hotStint[1] = -1;
        rainStage = sim.weather.Rain > 0f ? 3 : 0;
        wasRaining = sim.weather.Rain > 0f;
        saidDrying = saidLastLap = saidFinish = false;
        reminded[0] = reminded[1] = false;
        voice.Clear();
        voice.Say("radio_check");
    }

    void OnStarted() => voice.Say("lights_out");

    // Setup phase: the engineer copies the rear wing choice (and what it means for the tyres).
    void OnSetup(bool low) => voice.Say(low ? "wing_low" : "wing_high");

    void OnCleared()
    {
        sim = null;
        voice.Clear();
    }

    // The offer line comes after "safety car" (Update), whichever event arrived first.
    void OnScOut() => voice.Say("sc_out");

    void OnOfferOpened(int i) { if (!offerSaid) offerPending = true; }

    void OnOfferAnswered(int i, bool boxed)
    {
        reminded[i] = true;                    // no extra "box this lap" for it
        voice.Say(CarLine[i], boxed ? "sc_boxing" : "sc_staying");
    }

    void OnOfferRefused(int i)
    {
        if (saidTooLate[i]) return;
        saidTooLate[i] = true;
        voice.Say(CarLine[i], "sc_too_late");
    }

    void OnCalled(EngineerCall call)
    {
        if (call.safetyCar) return;            // said by OnOfferAnswered
        int i = call.car.index;
        reminded[i] = false;
        // "Car one. Box next lap. (Used set.) Mediums. (Last new set.) (And a new front wing.) (Front wing, plus. Two clicks.)"
        parts.Clear();
        parts.Add(CarLine[i]);
        parts.Add("box_next_lap");
        if (call.used && !call.yourCall) parts.Add("used_set");
        parts.Add(call.yourCall ? "your_call" : CompoundLine[(int)call.compound]);
        if (call.lastSet && !call.yourCall) parts.Add("last_set");
        if (call.wing) parts.Add("front_wing");
        if (call.flap != 0)
        {
            parts.Add(call.flap > 0 ? "flap_plus" : "flap_minus");
            parts.Add(ClickLine[Mathf.Clamp(Mathf.Abs(call.flap), 0, 3)]);
        }
        voice.Say(parts.ToArray());
    }

    void OnWingDamaged(RaceCar c) => voice.Say(CarLine[c.index], "wing_damage");

    // The box is still busy with the other car: this one does another lap ("box this lap" is said again for it).
    void OnPostponed(RaceCar c)
    {
        reminded[c.index] = false;
        voice.Say(CarLine[c.index], "stay_out");
    }

    void OnPitEntry(RaceCar c) => voice.Say("box_box", CarLine[c.index], "pit_entry");

    void OnLap(RaceCar c)
    {
        if (!c.ours) return;
        // Debris left in the sidepod: the engineer complains once the stint is a lap old.
        if (c.debris > 0 && hotStint[c.index] != c.stops && c.progress - c.stintStart >= 1.0)
        {
            hotStint[c.index] = c.stops;
            voice.Say(CarLine[c.index], "overheating");
        }
        if (!saidLastLap && !sim.leaderFinished && c.lapsDone == sim.laps - 1)
        {
            saidLastLap = true;
            voice.Say("last_lap");
        }
    }

    void OnStopDone(PitStopTimer.StopResult r)
    {
        if (r.penalty > 0f)
        {
            bool wrong = false, tyreInBox = false;
            foreach (var m in r.mistakes) { if (m.Contains("WRONG")) wrong = true; if (m.Contains("TYRE IN BOX")) tyreInBox = true; }
            voice.Say(wrong ? "wrong_tyres" : tyreInBox ? "tyre_in_box" : "stop_penalty");
        }
        else if (director.StopCount > 1 && r.time <= director.BestStop) voice.Say("best_stop");
        else if (r.time <= goodStop) voice.Say("good_stop");
        else if (r.time > slowStop) voice.Say("slow_stop");
    }

    void Update()
    {
        if (sim == null || !sim.started) return;
        if (offerPending) { offerPending = false; offerSaid = true; voice.Say("sc_offer"); }

        // "Box this lap" shortly before a called car reaches the pit entry.
        for (int i = 0; i < 2; i++)
        {
            var call = engineer.Call(i);
            if (call == null || reminded[i] || call.car.InPit) continue;
            if (call.LapsToBox <= reminderLaps)
            {
                reminded[i] = true;
                voice.Say(CarLine[i], "box_this_lap");
            }
        }

        // Weather: the forecast two laps and one lap ahead, then when it starts, then when the track dries.
        var w = sim.weather;
        bool raining = w.Rain > 0f;
        if (!raining)
        {
            float t = w.SecondsToChange((float)sim.time, out bool rainStarts);
            float laps = t < 0f || !rainStarts ? 99f : t / sim.tuning.baseLap;
            if (rainStage < 1 && laps <= 2f && laps > 1f) { rainStage = 1; voice.Say("rain_in_2"); }
            else if (rainStage < 2 && laps <= 1f) { rainStage = 2; voice.Say("rain_next_lap"); }
            if (wasRaining && !saidDrying) { saidDrying = true; voice.Say("track_drying"); }
        }
        else if (rainStage < 3) { rainStage = 3; saidDrying = false; voice.Say("rain_now"); }
        wasRaining = raining;

        // The finish: flag, both positions, and a word on the result.
        if (sim.finished && !saidFinish)
        {
            saidFinish = true;
            int a = sim.cars[0].position, b = sim.cars[1].position;
            voice.Say("chequered");
            voice.Say("car_1", "p_" + a);
            voice.Say("car_2", "p_" + b);
            int best = Mathf.Min(a, b);
            if (best <= 3) voice.Say("result_podium");
            else if (best <= 6) voice.Say("result_points");
        }
    }
}
