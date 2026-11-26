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
        public bool Clean => mistakes.Count == 0;
    }

    [SerializeField] PitBox box;                       // times whichever of our cars is in the box

    [Header("Penalties (s)")]
    [SerializeField] float wrongCompoundPenalty = 5f;  // per corner
    [SerializeField] float mixedCompoundsPenalty = 10f;
    [SerializeField] float unsafeReleasePenalty = 5f;
    [SerializeField] float damagedWingPenalty = 8f;    // released with the damaged front wing still on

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

    readonly List<StopResult> results = new List<StopResult>();
    float startTime, finishedAt = -999f;
    int stopCount;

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

    void StartStop(PitCarController car)
    {
        Car = car;
        Running = true;
        startTime = Time.time;
    }

    /// <summary>Drop the running stop without a result (the car was taken away by a mode change).</summary>
    public void CancelStop() => Running = false;

    /// <summary>Forget all results (new race / back to the menu).</summary>
    public void ClearResults()
    {
        results.Clear();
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
        Running = false;
        var r = new StopResult { number = ++stopCount, carNumber = car.CarNumber, time = Time.time - startTime };
        r.mistakes.AddRange(car.Mistakes);
        r.penalty = PenaltyScale * (car.WrongCompoundCount * wrongCompoundPenalty
                  + (car.HasMixedCompounds ? mixedCompoundsPenalty : 0f)
                  + (car.HasUnsafeRelease ? unsafeReleasePenalty : 0f)
                  + (car.HasDamagedWingMistake ? damagedWingPenalty : 0f));
        r.total = r.time + r.penalty;
        results.Insert(0, r);
        if (results.Count > keepResults) results.RemoveAt(results.Count - 1);
        if (r.Clean && (BestClean == null || r.total < BestClean.total)) BestClean = r;
        finishedAt = Time.time;

        Debug.Log($"[PitStop] {Line(r)}" + (r.Clean ? "" : "  (" + string.Join(", ", r.mistakes) + ")"));
        RefreshResults();
        RefreshBoard();
        OnStopFinished?.Invoke();
    }

    void Update()
    {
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
