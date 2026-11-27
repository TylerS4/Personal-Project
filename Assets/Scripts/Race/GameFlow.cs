using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The game's flow: Menu (start panel in the garage) -> lights-out sequence -> Race -> Finish (end panel with the
/// classification, team result, points, pit time, best stop, mistakes; best result saved) -> Menu. Practice is the
/// old sandbox: car 1 parked in the box, rack filled, debug panel, endless stops.
/// In a race the debug panel is hidden, the rack starts empty and both cars are out on track.
/// A small corner panel (above the garage cabinets) goes back to the menu from Practice or abandons a race.
/// </summary>
public class GameFlow : MonoBehaviour
{
    public enum Mode { Menu, Practice, Countdown, Race, Finished, Setup }

    [Header("Systems")]
    [SerializeField] RaceDirector director;
    [SerializeField] PitBox box;
    [SerializeField] PitStopTimer timer;
    [SerializeField] TireRackFiller rack;
    [SerializeField] UsedTireCart cart;
    [SerializeField] WingStand wingStand;
    [SerializeField] RaceMapScreen map;
    [SerializeField] OptionsMenu options;
    [SerializeField] AudioSource crowd;                // grandstand ambience: swells at the start and the finish
    [SerializeField] AudioSource clickSource;

    [Header("Panels")]
    [SerializeField] GameObject startPanel, endPanel, cornerPanel;
    [SerializeField] Button shortButton, normalButton, practiceButton, optionsButton, againButton, menuButton, cornerButton;
    [SerializeField] TextMeshProUGUI bestText, endTitle, endLeft, endRight, endSummary, cornerLabel;
    [SerializeField] Button difficultyDownButton, difficultyUpButton;
    [SerializeField] TextMeshProUGUI difficultyText, difficultyInfo;
    [Header("Race setup (rear wing) before the start")]
    [SerializeField] RearWingStand rearStand;          // setup stand in the garage (High + Low)
    [SerializeField] GameObject setupPanel;            // on the briefing board
    [SerializeField] TextMeshProUGUI setupForecast, setupStatus;
    [SerializeField] TextMeshProUGUI setupTyres;        // starting tyres + tyre sets (title bar, right)
    [SerializeField] Button goButton, skipButton;      // GO TO GRID (a wing fitted) / USE HIGH (skip)
    [SerializeField] Button pitStopsButton;            // end panel: PIT STOPS page <-> classification
    [SerializeField] TextMeshProUGUI pitStopsPage;

    [Header("Scenery")]
    [SerializeField] Renderer[] gantryLights;          // StartLight_1..5 on the start gantry (follow the TV's lights)
    [SerializeField] Material gantryLampOff, gantryLampRed;
    [SerializeField] GameObject podium;                // podium + trophy, shown with the end panel

    [Header("Start sequence")]
    [SerializeField] float lightInterval = 0.9f;       // s between the five red lights
    [SerializeField] Vector2 lightsHold = new Vector2(0.6f, 1.6f);   // s all five stay on (random)
    [SerializeField] float crowdSwell = 0.75f;         // crowd volume at the peak
    [SerializeField] float abandonConfirm = 4f;        // s to press ABANDON a second time

    public Mode Current { get; private set; } = Mode.Menu;
    public bool LastRaceShort { get; private set; }

    /// <summary>Fixed seed / weather for the next race (tests); -1 = random.</summary>
    public int NextSeed { get; set; } = -1;

    const string BestKey = "PitStop.Best.";
    float crowdBase, abandonArmedAt = -99f;
    Coroutine sequence, swell;
    readonly StringBuilder sb = new StringBuilder(512);

    void Awake() => crowdBase = crowd != null ? crowd.volume : 0f;

    void OnEnable()
    {
        shortButton.onClick.AddListener(StartShort);
        normalButton.onClick.AddListener(StartNormal);
        practiceButton.onClick.AddListener(StartPractice);
        optionsButton.onClick.AddListener(OpenOptions);
        againButton.onClick.AddListener(PlayAgain);
        menuButton.onClick.AddListener(ToMenu);
        cornerButton.onClick.AddListener(CornerPressed);
        if (difficultyDownButton != null) difficultyDownButton.onClick.AddListener(DifficultyDown);
        if (difficultyUpButton != null) difficultyUpButton.onClick.AddListener(DifficultyUp);
        if (pitStopsButton != null) pitStopsButton.onClick.AddListener(TogglePitStops);
        if (goButton != null) goButton.onClick.AddListener(GoToGrid);
        if (skipButton != null) skipButton.onClick.AddListener(SkipSetup);
        foreach (var car in box.Cars) if (car.RearWing != null) car.RearWing.Changed += RefreshSetup;
        director.RacePrepared += OnRacePrepared;
        director.RaceFinished += OnRaceFinished;
    }

    void OnDisable()
    {
        shortButton.onClick.RemoveListener(StartShort);
        normalButton.onClick.RemoveListener(StartNormal);
        practiceButton.onClick.RemoveListener(StartPractice);
        optionsButton.onClick.RemoveListener(OpenOptions);
        againButton.onClick.RemoveListener(PlayAgain);
        menuButton.onClick.RemoveListener(ToMenu);
        cornerButton.onClick.RemoveListener(CornerPressed);
        if (difficultyDownButton != null) difficultyDownButton.onClick.RemoveListener(DifficultyDown);
        if (difficultyUpButton != null) difficultyUpButton.onClick.RemoveListener(DifficultyUp);
        if (pitStopsButton != null) pitStopsButton.onClick.RemoveListener(TogglePitStops);
        if (goButton != null) goButton.onClick.RemoveListener(GoToGrid);
        if (skipButton != null) skipButton.onClick.RemoveListener(SkipSetup);
        foreach (var car in box.Cars) if (car.RearWing != null) car.RearWing.Changed -= RefreshSetup;
        director.RacePrepared -= OnRacePrepared;
        director.RaceFinished -= OnRaceFinished;
    }

    void Start() => EnterMenu();

    void StartShort() => StartRace(true);
    void StartNormal() => StartRace(false);
    void PlayAgain() => StartRace(LastRaceShort);
    void OpenOptions() { Click(); options.Open(); }
    void Click() { if (clickSource != null) clickSource.Play(); }

    // ---------------------------------------------------------------- modes

    /// <summary>Back to the start panel: no race, no cars, everything tidied.</summary>
    public void ToMenu()
    {
        Click();
        EnterMenu();
    }

    void EnterMenu()
    {
        setupPending = false;
        StopSequence();
        director.EndRace();
        ClearBox();
        SetMode(Mode.Menu);
        RefreshBest();
    }

    /// <summary>The sandbox: car 1 parked in the box, rack filled with the called compound, debug panel.</summary>
    public void StartPractice()
    {
        Click();
        StopSequence();
        director.EndRace();
        ClearBox();
        SetMode(Mode.Practice);
        box.Cars[0].ParkInBox();
        rack.FillRack();
        if (rearStand != null) rearStand.Fill();
    }

    /// <summary>Race setup (rear wing), then the grid, five red lights, lights out.</summary>
    public void StartRace(bool shortRace)
    {
        Click();
        StopSequence();
        director.EndRace();
        ClearBox();
        LastRaceShort = shortRace;
        int seed = NextSeed >= 0 ? NextSeed : (System.Environment.TickCount & 0x7FFFFF);
        setupPending = rearStand != null;
        director.PrepareRace(shortRace, seed);          // -> OnRacePrepared: setup (or straight to the lights)
    }

    // A race was put on the grid. From the panel: the setup phase first. From a test (director called directly):
    // race mode at once, High wings.
    void OnRacePrepared()
    {
        if (setupPending) { setupPending = false; EnterSetup(); return; }
        SetMode(Mode.Countdown);
    }

    // ---------------------------------------------------------------- race setup (rear wing)

    bool setupPending;

    /// <summary>The rear wing chosen for the current / last race (true = Low downforce).</summary>
    public bool LastSetupLow { get; private set; }

    /// <summary>The team picked its rear wing (true = Low): the engineer acknowledges it.</summary>
    public static event System.Action<bool> SetupChosen;

    // Car 1 parked in the box without its rear wing, both wings on the setup stand, the forecast on the board.
    void EnterSetup()
    {
        SetMode(Mode.Setup);
        var car = box.Cars[0];
        car.ParkInBox();
        car.RearWing.DestroyWing();
        rearStand.Fill();
        setupForecast.text = director.Sim.ForecastText;
        if (setupTyres != null) setupTyres.text = TyreText(director.Sim);
        map.Banner = "SETUP";
        RefreshSetup();
    }

    void RefreshSetup()
    {
        if (Current != Mode.Setup || setupStatus == null) return;
        var mount = box.Cars[0].RearWing;
        bool fitted = mount.State == RearWingMount.MountState.Fitted;
        setupStatus.text = !fitted ? "<color=#F5C518>FIT A REAR WING ON CAR 1</color>"
            : mount.IsLow ? "<color=#34C759>LOW DOWNFORCE FITTED</color>" : "<color=#34C759>HIGH DOWNFORCE FITTED</color>";
        goButton.interactable = fitted;
    }

    void GoToGrid()
    {
        var mount = box.Cars[0].RearWing;
        if (mount.State != RearWingMount.MountState.Fitted) return;
        Click();
        ChooseSetup(mount.IsLow);
    }

    void SkipSetup() { Click(); ChooseSetup(false); }

    /// <summary>End the setup: both our cars run this rear wing (true = Low), car 1 leaves the box, the lights start.</summary>
    public void ChooseSetup(bool low)
    {
        if (Current != Mode.Setup || director.Sim == null) return;
        LastSetupLow = low;
        director.Sim.SetOurWing(low);
        foreach (var car in box.Cars)
            if (car.RearWing.State == RearWingMount.MountState.Empty || car.RearWing.IsLow != low) car.RearWing.FitWing(low);
        box.Cars[0].SendAway();
        timer.ClearResults();
        WheelFactory.Instance.ClearLoose();
        rearStand.Fill();
        map.Banner = null;
        Debug.Log($"[Flow] Setup: {(low ? "LOW" : "HIGH")} downforce rear wing on both cars");
        SetupChosen?.Invoke(low);
        SetMode(Mode.Countdown);
        sequence = StartCoroutine(LightsSequence());
    }

    IEnumerator LightsSequence()
    {
        map.Banner = "GET READY";
        yield return new WaitForSeconds(2.0f);
        for (int i = 1; i <= 5; i++)
        {
            SetStartLights(i);
            Click();
            yield return new WaitForSeconds(lightInterval);
        }
        yield return new WaitForSeconds(Random.Range(lightsHold.x, lightsHold.y));
        SetStartLights(0);
        map.Banner = "LIGHTS OUT";
        director.StartRace();
        SetMode(Mode.Race);
        Swell();
        yield return new WaitForSeconds(2.5f);
        SetStartLights(-1);
        map.Banner = null;
        sequence = null;
    }

    void StopSequence()
    {
        if (sequence != null) StopCoroutine(sequence);
        sequence = null;
        SetStartLights(-1);
        map.Banner = null;
    }

    // TV map lights (-1 none, 0 out, 1..5 lit) and the gantry over the track: the first n lamps red, the rest off.
    void SetStartLights(int n)
    {
        map.StartLights = n;
        if (gantryLights == null || gantryLampOff == null) return;
        for (int i = 0; i < gantryLights.Length; i++)
            if (gantryLights[i] != null) gantryLights[i].sharedMaterial = i < n ? gantryLampRed : gantryLampOff;
    }

    /// <summary>How many gantry lamps are red now (tests).</summary>
    public int GantryLightsOn
    {
        get
        {
            int n = 0;
            if (gantryLights != null) foreach (var r in gantryLights) if (r != null && r.sharedMaterial == gantryLampRed) n++;
            return n;
        }
    }

    void OnRaceFinished()
    {
        StopSequence();
        SetMode(Mode.Finished);
        Swell();
        ShowResult();
    }

    void Update()
    {
        // A race started without the lights (tests call the director directly): follow it.
        if (Current == Mode.Countdown && sequence == null && director.Racing) SetMode(Mode.Race);
        if (Current == Mode.Race && abandonArmedAt > 0f && Time.unscaledTime - abandonArmedAt > abandonConfirm)
        {
            abandonArmedAt = -99f;
            cornerLabel.text = "ABANDON RACE";
        }
    }

    void SetMode(Mode mode)
    {
        Current = mode;
        startPanel.SetActive(mode == Mode.Menu);
        endPanel.SetActive(mode == Mode.Finished);
        if (podium != null) podium.SetActive(mode == Mode.Finished);
        cornerPanel.SetActive(mode == Mode.Practice || mode == Mode.Race || mode == Mode.Countdown || mode == Mode.Setup);
        cornerLabel.text = mode == Mode.Practice || mode == Mode.Setup ? "BACK TO MENU" : "ABANDON RACE";
        if (setupPanel != null) setupPanel.SetActive(mode == Mode.Setup);
        RearWingMount.SetupOpen = mode == Mode.Setup || mode == Mode.Practice;
        abandonArmedAt = -99f;
        WorldSettings.DebugPanelAllowed = mode == Mode.Practice;
    }

    // Corner panel: Practice -> menu at once; in a race it has to be pressed twice.
    void CornerPressed()
    {
        if (Current == Mode.Practice || Current == Mode.Setup) { ToMenu(); return; }
        if (abandonArmedAt > 0f) { ToMenu(); return; }
        Click();
        abandonArmedAt = Time.unscaledTime;
        cornerLabel.text = "PRESS AGAIN TO ABANDON";
    }

    // Cars away, stop timer reset, loose wheels / rack / cart / damaged wing cleared, spare wing back.
    void ClearBox()
    {
        foreach (var car in box.Cars) car.SendAway();
        timer.ClearResults();
        cart.EmptyCart();
        rack.EmptyRack();
        WheelFactory.Instance.ClearLoose();
        wingStand.ClearDamaged();
        wingStand.FillSpare();
    }

    void Swell()
    {
        if (crowd == null) return;
        if (swell != null) StopCoroutine(swell);
        swell = StartCoroutine(SwellRoutine());
    }

    IEnumerator SwellRoutine()
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime) { crowd.volume = Mathf.Lerp(crowdBase, crowdSwell, t); yield return null; }
        yield return new WaitForSeconds(3f);
        for (float t = 0f; t < 3f; t += Time.deltaTime) { crowd.volume = Mathf.Lerp(crowdSwell, crowdBase, t / 3f); yield return null; }
        crowd.volume = crowdBase;
        swell = null;
    }

    // ---------------------------------------------------------------- result + saved best

    void ShowResult()
    {
        var sim = director.Sim;
        var a = sim.cars[0]; var b = sim.cars[1];
        int points = sim.Points(a) + sim.Points(b);

        endTitle.text = "CHEQUERED FLAG  <size=55%><color=#B3BDCC>" + sim.tuning.circuitName + "  " + sim.laps + " LAPS  "
                      + director.Tuning.Level(director.Difficulty).name + "</color></size>";
        for (int half = 0; half < 2; half++)
        {
            sb.Clear();
            for (int i = half * 5; i < half * 5 + 5 && i < sim.order.Length; i++)
            {
                var c = sim.cars[sim.order[i]];
                string colour = c.ours ? "#5AA0FF" : "#FFFFFF";
                sb.Append("<color=").Append(colour).Append('>');
                if (c.ours) sb.Append("<b>");
                sb.Append('P').Append(i + 1).Append("  ").Append(c.entry.number).Append(' ').Append(c.entry.driver);
                if (c.ours) sb.Append("</b>");
                sb.Append("</color>  <color=#8E8E93>");
                if (i == 0) sb.Append("WINNER");
                else if (c.lapsDown > 0) sb.Append('+').Append(c.lapsDown).Append(c.lapsDown == 1 ? " LAP" : " LAPS");
                else sb.Append('+').Append(c.gap.ToString("0.0")).Append(" s");
                sb.Append("  ").Append(sim.Points(c)).Append(" pts</color>\n");
            }
            (half == 0 ? endLeft : endRight).text = sb.ToString();
        }

        bool newBest = SaveBest(points, a.position, b.position, director.ShortRace);
        sb.Clear();
        sb.Append("<b>TEAM RESULT</b>   CAR 1  P").Append(a.position).Append("   CAR 2  P").Append(b.position)
          .Append("   <color=#F5C518><b>").Append(points).Append(" POINTS</b></color>");
        if (newBest) sb.Append("   <color=#34C759><b>NEW BEST!</b></color>");
        sb.Append("\n<size=85%>PIT STOPS  ").Append(director.StopCount)
          .Append("   TIME IN THE BOX  ").Append(director.TotalStopTime.ToString("0")).Append(" s")
          .Append("   BEST STOP  ").Append(director.StopCount > 0 ? director.BestStop.ToString("0.0") + " s" : "--")
          .Append("   SETUP  ").Append(LastSetupLow ? "LOW DF" : "HIGH DF")
          .Append("\nTYRE SETS USED  ").Append(SetsUsedText(sim))
          .Append("   MISTAKES  ");
        if (director.MistakeCount > 0) sb.Append("<color=#FF3B30>").Append(director.MistakeCount).Append("</color>");
        else sb.Append('0');
        sb.Append("</size>");
        endSummary.text = sb.ToString();
        againButton.GetComponentInChildren<TextMeshProUGUI>().text = director.ShortRace ? "PLAY AGAIN (SHORT)" : "PLAY AGAIN (NORMAL)";
        BuildPitStopsPage();
        ShowPitStops(false);
        Debug.Log($"[Flow] Result: car 1 P{a.position}, car 2 P{b.position}, {points} points, {director.StopCount} stops, " +
                  $"{director.TotalStopTime:0} s in the box, best {director.BestStop:0.0} s, {director.MistakeCount} mistakes" +
                  (newBest ? " (new best)" : ""));
    }

    static readonly char[] TyreLetter = { 'S', 'M', 'H', 'I', 'W' };

    // Setup board: the engineer's starting tyres and the team's allocation.
    static string TyreText(RaceSim sim)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append("<color=#F5C518>START</color>  CAR 1 ").Append(sim.StartCompound(0).Upper())
          .Append("   CAR 2 ").Append(sim.StartCompound(1).Upper());
        var tt = sim.OurTyres;
        if (tt.unlimited) sb.Append("\n<color=#F5C518>TYRE SETS</color>  UNLIMITED");
        else
        {
            sb.Append("\n<color=#F5C518>TYRE SETS</color> ");
            for (int k = 0; k < 5; k++) sb.Append("  ").Append(TyreLetter[k]).Append(' ').Append(tt.allocated[k]);
        }
        return sb.ToString();
    }

    // End panel: sets used per compound (of the allocation).
    static string SetsUsedText(RaceSim sim)
    {
        var sb = new System.Text.StringBuilder();
        var tt = sim.OurTyres;
        for (int k = 0; k < 5; k++)
        {
            float used = tt.SetsUsed((TyreCompound)k);
            sb.Append(k > 0 ? "   " : "").Append(TyreLetter[k]).Append(' ').Append(Mathf.CeilToInt(used - 0.01f));
            if (!tt.unlimited) sb.Append('/').Append(tt.allocated[k]);
        }
        return sb.ToString();
    }

    // ---------------------------------------------------------------- PIT STOPS page

    /// <summary>The end panel shows the PIT STOPS page (true) or the classification (tests).</summary>
    public bool PitStopsShown => pitStopsPage != null && pitStopsPage.gameObject.activeSelf;
    public string PitStopsText => pitStopsPage != null ? pitStopsPage.text : "";

    void TogglePitStops() { Click(); ShowPitStops(!PitStopsShown); }

    public void ShowPitStops(bool on)
    {
        if (pitStopsPage == null) return;
        pitStopsPage.gameObject.SetActive(on);
        endLeft.gameObject.SetActive(!on);
        endRight.gameObject.SetActive(!on);
        endSummary.gameObject.SetActive(!on);
        endSummary.transform.parent.Find("SummaryStripe")?.gameObject.SetActive(!on);
        pitStopsButton.GetComponentInChildren<TextMeshProUGUI>().text = on ? "RESULT" : "PIT STOPS";
    }

    // Every stop of the race: car, time, penalty, then each segment; the average row; one tip.
    void BuildPitStopsPage()
    {
        if (pitStopsPage == null) return;
        var stops = timer.AllResults;
        const int segX = SegX, segStep = SegStep;                  // columns (canvas units = mm)
        sb.Clear();
        sb.Append("<b>STOP<pos=95>CAR<pos=165>TIME<pos=255>PEN</b>");
        for (int i = 0; i < PitStopTimer.SegmentCount; i++)
            sb.Append("<pos=").Append(segX + i * segStep).Append("><color=").Append(StopReport.Hex(i)).Append("><size=85%><b>")
              .Append(StopReport.Short[i]).Append("</b></size></color>");
        sb.Append('\n');
        if (stops.Count == 0) sb.Append("<color=#8E8E93>no stops this race</color>\n");
        foreach (var r in stops)
        {
            sb.Append(r.number).Append("<pos=95>").Append(r.carNumber).Append("<pos=165>").Append(r.time.ToString("0.0"))
              .Append("<pos=255>");
            if (r.penalty > 0f) sb.Append("<color=#FF3B30>+").Append(r.penalty.ToString("0.0")).Append("</color>");
            else sb.Append("<color=#8E8E93>-</color>");
            AppendSegments(r.segments);
            sb.Append('\n');
        }
        if (stops.Count > 1)
        {
            float time = 0f, pen = 0f;
            foreach (var r in stops) { time += r.time; pen += r.penalty; }
            sb.Append("<color=#F5C518><b>AVG</b><pos=165>").Append((time / stops.Count).ToString("0.0")).Append("<pos=255>+")
              .Append((pen / stops.Count).ToString("0.0"));
            AppendSegments(StopReport.Averages(stops));
            sb.Append("</color>\n");
        }
        sb.Append("\n<color=#5AA0FF><b>TIP</b></color>  ").Append(StopReport.Tip(stops));
        pitStopsPage.text = sb.ToString();
    }

    const int SegX = 335, SegStep = 102;               // segment columns on the PIT STOPS page (canvas mm)

    void AppendSegments(float[] seg)
    {
        for (int i = 0; i < seg.Length; i++)
        {
            sb.Append("<pos=").Append(SegX + i * SegStep).Append('>');
            if (seg[i] < 0.05f) sb.Append("<color=#8E8E93>-</color>");
            else sb.Append(seg[i].ToString("0.0"));
        }
    }

    // Best = most team points (then the better pair of positions).
    // Saved per difficulty: Normal keeps the original keys ("PitStop.Best.*"), Easy / Hard add "Easy." / "Hard.".
    static string Key(int difficulty, string field) => BestKey + (difficulty == 0 ? "Easy." : difficulty == 2 ? "Hard." : "") + field;

    bool SaveBest(int points, int p1, int p2, bool shortRace)
    {
        int d = director.Difficulty;
        int best = PlayerPrefs.GetInt(Key(d, "Points"), -1);
        int bestSum = PlayerPrefs.GetInt(Key(d, "Pos1"), 99) + PlayerPrefs.GetInt(Key(d, "Pos2"), 99);
        if (points < best || (points == best && p1 + p2 >= bestSum)) return false;
        PlayerPrefs.SetInt(Key(d, "Points"), points);
        PlayerPrefs.SetInt(Key(d, "Pos1"), p1);
        PlayerPrefs.SetInt(Key(d, "Pos2"), p2);
        PlayerPrefs.SetInt(Key(d, "Short"), shortRace ? 1 : 0);
        PlayerPrefs.Save();
        return true;
    }

    // The start panel shows the selected difficulty and that level's best result.
    void RefreshBest()
    {
        int d = GameSettings.Difficulty;
        var level = director.Tuning.Level(d);
        if (difficultyText != null) difficultyText.text = "DIFFICULTY   <color=#F5C518>" + level.name + "</color>";
        if (difficultyInfo != null) difficultyInfo.text = level.description;
        int best = PlayerPrefs.GetInt(Key(d, "Points"), -1);
        bestText.text = best < 0 ? $"<color=#8E8E93>NO {level.name} RESULT YET</color>"
            : $"BEST {level.name}   P{PlayerPrefs.GetInt(Key(d, "Pos1"))} + P{PlayerPrefs.GetInt(Key(d, "Pos2"))}   " +
              $"<color=#F5C518>{best} POINTS</color>   <color=#8E8E93>{(PlayerPrefs.GetInt(Key(d, "Short")) == 1 ? "SHORT" : "NORMAL")} RACE</color>";
    }

    void DifficultyDown() { Click(); GameSettings.Difficulty = Mathf.Max(0, GameSettings.Difficulty - 1); RefreshBest(); }
    void DifficultyUp() { Click(); GameSettings.Difficulty = Mathf.Min(2, GameSettings.Difficulty + 1); RefreshBest(); }

    /// <summary>Forget the saved best result (tests / a fresh start).</summary>
    [ContextMenu("Clear Saved Best")]
    public void ClearSavedBest()
    {
        for (int d = 0; d < 3; d++) foreach (var k in new[] { "Points", "Pos1", "Pos2", "Short" }) PlayerPrefs.DeleteKey(Key(d, k));
        PlayerPrefs.Save();
        RefreshBest();
    }
}
