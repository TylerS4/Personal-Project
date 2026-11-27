using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Times each pit stop: starts when the car is fully stopped (OnArrived, or at the start of play if it starts in the
/// box) and stops when it is released (OnDeparted). Adds penalties from the car's mistakes at that moment
/// (wrong compound per corner, mixed compounds, damaged front wing left on, unsafe release press). Keeps the last 5 results and the best clean
/// total, and drives the screens: TV (running timer, then the result), pit board line (last total), results list.
/// </summary>
public class PitStopTimer : MonoBehaviour
{
    [System.Serializable]
    public class StopResult
    {
        public int number;
        public int carNumber;                          // which of our cars (0 = practice)
        public float time, penalty, total;
        public List<string> mistakes = new List<string>();
        public float[] segments = new float[SegmentCount];   // where the time went (Segment order); sums to time
        public float[] bestBefore;                     // saved best clean stop's segments before this stop (null = none)
        public float bestTotalBefore;
        public bool Clean => mistakes.Count == 0;
    }

    // Per-stop breakdown (roadmap prompt 7): every moment of a stop goes to exactly one segment, so they add up to the
    // stop time. A corner runs from its first touch (gun on it, or no longer tight) to tight with a new wheel.
    public enum Segment { JacksUp, FL, FR, RL, RR, Wing, JacksDown, Reaction, Idle }
    public const int SegmentCount = 9;
    public static readonly string[] SegmentNames = { "JACKS UP", "FL", "FR", "RL", "RR", "WING", "JACKS DOWN", "REACTION", "IDLE" };

    [SerializeField] PitBox box;                       // times whichever of our cars is in the box

    [Header("Breakdown inputs")]
    [SerializeField] ReleaseLight releaseLight;
    [SerializeField] JackLever frontJack, rearJack;
    [SerializeField] WheelGun gun;

    [Header("Penalties (s)")]
    [SerializeField] float wrongCompoundPenalty = 5f;  // per corner
    [SerializeField] float mixedCompoundsPenalty = 10f;
    [SerializeField] float unsafeReleasePenalty = 5f;
    [SerializeField] float damagedWingPenalty = 8f;    // released with the damaged front wing still on
    [SerializeField] float tyreInBoxPenalty = 3f;      // per old wheel on the floor when the car parked ...
    [SerializeField] int tyreInBoxMax = 2;             // ... counted at most this many times

    [Header("Screens")]
    [SerializeField] TextMeshPro tvText;               // TV_RaceMap screen above the garage opening
    [SerializeField] TextMeshPro pitBoardLastText;     // small line under "BOX: <COMPOUND>"
    [SerializeField] TextMeshPro resultsText;          // results panel next to the TV
    [SerializeField] float showResultFor = 6f;         // s the TV shows the last result after a release
    [SerializeField] int keepResults = 5;

    public UnityEvent OnStopFinished;

    /// <summary>Multiplies every penalty: the race difficulty's penaltyScale (Easy 0.5, Hard 1.5), 1 outside a race.</summary>
    public float PenaltyScale { get; set; } = 1f;

    public bool Running { get; private set; }
    public float Elapsed => Running ? Time.time - startTime : 0f;
    public StopResult LastResult => results.Count > 0 ? results[0] : null;
    public StopResult BestClean { get; private set; }
    public IReadOnlyList<StopResult> Results => results;   // newest first
    /// <summary>Every stop since the last ClearResults (a race), oldest first: the end panel's "PIT STOPS" page.</summary>
    public IReadOnlyList<StopResult> AllResults => allResults;
    /// <summary>Best clean stop ever (saved): total and its segments, for the +/- on the stop card. Null if none.</summary>
    public float[] SavedBestSegments { get; private set; }
    public float SavedBestTotal { get; private set; }

    readonly List<StopResult> results = new List<StopResult>();
    readonly List<StopResult> allResults = new List<StopResult>();
    readonly float[] live = new float[SegmentCount];       // the running stop's segments
    readonly bool[] touched = new bool[4];
    float startTime, finishedAt = -999f, lastTick;
    int stopCount, activeCorner = -1;
    bool everLifted, wingTouched;
    const string BestPrefix = "PitStop.BestStop.";

    const string Red = "#FF3B30", Green = "#34C759", Grey = "#8E8E93";

    /// <summary>The car being timed (or the last one that was).</summary>
    public PitCarController Car { get; private set; }

    void OnEnable()
    {
        box.Arrived += StartStop;
        box.Departed += FinishStop;
    }

    void OnDisable()
    {
        box.Arrived -= StartStop;
        box.Departed -= FinishStop;
    }

    // The car can start parked in the box: that stop starts with play.
    void Start()
    {
        if (box.Active.State == PitCarController.CarState.Stopped) StartStop(box.Active);
        RefreshResults();
        RefreshBoard();
    }

    void Awake() => LoadSavedBest();

    void StartStop(PitCarController car)
    {
        Car = car;
        Running = true;
        startTime = lastTick = Time.time;
        System.Array.Clear(live, 0, SegmentCount);
        System.Array.Clear(touched, 0, 4);
        activeCorner = -1;
        everLifted = wingTouched = false;
    }

    // ---------------------------------------------------------------- breakdown

    // Add the time since the last tick to whatever is happening now.
    void Tick(float now)
    {
        live[(int)Classify()] += now - lastTick;
        lastTick = now;
    }

    Segment Classify()
    {
        var car = Car;
        if (!everLifted)
        {
            if (car.IsLifted) everLifted = true;
            else return Segment.JacksUp;               // the light is green on a fresh car too: that's still jacks up
        }
        if (releaseLight != null && releaseLight.State == ReleaseLight.LightState.Green) return Segment.Reaction;
        var corners = car.Corners;
        var gunOn = gun != null ? gun.RunningOn : null;
        for (int i = 0; i < 4; i++)
        {
            if (corners[i] == gunOn || corners[i].State != WheelCorner.CornerState.Tight)
            {
                if (!touched[i] || corners[i] == gunOn) activeCorner = i;   // the latest corner worked on
                touched[i] = true;
            }
        }
        if (activeCorner >= 0 && !CornerDone(car, activeCorner)) return Segment.FL + activeCorner;
        for (int i = 0; i < 4; i++) if (touched[i] && !CornerDone(car, i)) return Segment.FL + i;
        if (car.FrontWing.State == FrontWingMount.MountState.Empty) { wingTouched = true; return Segment.Wing; }
        // Jacks down = jacks still up / in after the work is done (all four, or a wing-only stop). With jacks up
        // between two corners it's Idle (walking, fetching).
        bool jacksBusy = frontJack != null && (frontJack.IsLifted || frontJack.InSocket) || rearJack != null && (rearJack.IsLifted || rearJack.InSocket);
        bool anyTouched = touched[0] || touched[1] || touched[2] || touched[3];
        if (jacksBusy && (AllDone(car) || (!anyTouched && wingTouched))) return Segment.JacksDown;
        return Segment.Idle;
    }

    static bool CornerDone(PitCarController car, int i) => car.CornerChanged(i) && car.Corners[i].State == WheelCorner.CornerState.Tight;

    static bool AllDone(PitCarController car)
    {
        for (int i = 0; i < 4; i++) if (!CornerDone(car, i)) return false;
        return true;
    }

    void LoadSavedBest()
    {
        if (!PlayerPrefs.HasKey(BestPrefix + "Total")) { SavedBestSegments = null; return; }
        SavedBestTotal = PlayerPrefs.GetFloat(BestPrefix + "Total");
        SavedBestSegments = new float[SegmentCount];
        for (int i = 0; i < SegmentCount; i++) SavedBestSegments[i] = PlayerPrefs.GetFloat(BestPrefix + i, 0f);
    }

    void SaveBest(StopResult r)
    {
        if (!r.Clean || (SavedBestSegments != null && r.total >= SavedBestTotal)) return;
        PlayerPrefs.SetFloat(BestPrefix + "Total", r.total);
        for (int i = 0; i < SegmentCount; i++) PlayerPrefs.SetFloat(BestPrefix + i, r.segments[i]);
        PlayerPrefs.Save();
        LoadSavedBest();
    }

    /// <summary>Forget the saved best stop (tests).</summary>
    public void ClearSavedBestStop()
    {
        PlayerPrefs.DeleteKey(BestPrefix + "Total");
        for (int i = 0; i < SegmentCount; i++) PlayerPrefs.DeleteKey(BestPrefix + i);
        SavedBestSegments = null;
    }

    /// <summary>Drop the running stop without a result (the car was taken away by a mode change).</summary>
    public void CancelStop() => Running = false;

    /// <summary>Forget all results (new race / back to the menu).</summary>
    public void ClearResults()
    {
        results.Clear();
        allResults.Clear();
        BestClean = null;
        stopCount = 0;
        finishedAt = -999f;
        Running = false;
        RefreshResults();
        RefreshBoard();
    }

    void FinishStop(PitCarController car)
    {
        if (!Running || car != Car) return;
        Tick(Time.time);                                    // the last bit goes to whatever was happening
        Running = false;
        var r = new StopResult { number = ++stopCount, carNumber = car.CarNumber, time = Time.time - startTime };
        System.Array.Copy(live, r.segments, SegmentCount);
        if (SavedBestSegments != null) { r.bestBefore = (float[])SavedBestSegments.Clone(); r.bestTotalBefore = SavedBestTotal; }
        allResults.Add(r);
        r.mistakes.AddRange(car.Mistakes);
        r.penalty = PenaltyScale * (car.WrongCompoundCount * wrongCompoundPenalty
                  + (car.HasMixedCompounds ? mixedCompoundsPenalty : 0f)
                  + (car.HasUnsafeRelease ? unsafeReleasePenalty : 0f)
                  + (car.HasDamagedWingMistake ? damagedWingPenalty : 0f)
                  + Mathf.Min(car.TyresInBoxCount, tyreInBoxMax) * tyreInBoxPenalty);
        r.total = r.time + r.penalty;
        results.Insert(0, r);
        if (results.Count > keepResults) results.RemoveAt(results.Count - 1);
        if (r.Clean && (BestClean == null || r.total < BestClean.total)) BestClean = r;
        SaveBest(r);
        finishedAt = Time.time;

        Debug.Log($"[PitStop] {Line(r)}" + (r.Clean ? "" : "  (" + string.Join(", ", r.mistakes) + ")"));
        RefreshResults();
        RefreshBoard();
        OnStopFinished?.Invoke();
    }

    void Update()
    {
        if (Running && Car != null) Tick(Time.time);
        if (tvText == null) return;
        string best = BestClean != null ? $"BEST {BestClean.total:0.0}" : "BEST --.-";
        if (Running)
            tvText.text = $"<size=45%>STOP {stopCount + 1}</size>\n{Clock(Elapsed)}\n<size=45%><color={Grey}>{best}</color></size>";
        else if (LastResult != null && Time.time - finishedAt < showResultFor)
        {
            var r = LastResult;
            string pen = r.penalty > 0 ? $"<color={Red}>+{r.penalty:0.0}</color>" : "+0.0";
            tvText.text = $"<size=35%>STOP {r.number}  {r.time:0.0} s  {pen}</size>\n= {r.total:0.0}\n" +
                          $"<size=45%><color={Grey}>{best}</color></size>";
        }
        else
            tvText.text = $"<size=45%>PIT STOP</size>\n<color={Grey}>--:--.-</color>\n<size=45%><color={Grey}>{best}</color></size>";
    }

    static string Clock(float t) => $"{(int)(t / 60f):00}:{t % 60f:00.0}";

    static string Line(StopResult r) => $"STOP {r.number}  {r.time:0.0} s  +{r.penalty:0.0}  = {r.total:0.0}";

    void RefreshBoard()
    {
        if (pitBoardLastText == null) return;
        pitBoardLastText.text = LastResult != null ? $"LAST {LastResult.total:0.0} s" : "";
        pitBoardLastText.color = LastResult != null && !LastResult.Clean ? new Color(1f, 0.23f, 0.19f) : Color.white;
    }

    void RefreshResults()
    {
        if (resultsText == null) return;
        var sb = new System.Text.StringBuilder("<b>LAST STOPS</b>\n");
        if (results.Count == 0) sb.Append($"<color={Grey}>no stops yet</color>");
        foreach (var r in results)
        {
            sb.Append(Line(r));
            if (r == BestClean) sb.Append($"  <color={Green}>BEST</color>");
            if (!r.Clean) sb.Append($"\n<size=70%><color={Red}>   {string.Join("  ", r.mistakes)}</color></size>");
            sb.Append('\n');
        }
        resultsText.text = sb.ToString();
    }
}
