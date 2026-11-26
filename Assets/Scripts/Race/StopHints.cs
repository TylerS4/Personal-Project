using TMPro;
using UnityEngine;

/// <summary>
/// Easy races only (RaceTuning difficulty stepHints): a line on the pit board telling the player the next step of the
/// stop in progress: jacks in, lift, wing, then per corner loosen / off / fit / tighten, jacks down and out, release.
/// Updated 5 times a second; empty outside an Easy race stop.
/// </summary>
public class StopHints : MonoBehaviour
{
    [SerializeField] RaceDirector director;
    [SerializeField] PitBox box;
    [SerializeField] JackLever frontJack, rearJack;
    [SerializeField] TextMeshPro text;

    float next;
    string shown = "";

    public string Current => shown;

    void Update()
    {
        if (Time.time < next) return;
        next = Time.time + 0.2f;
        string hint = Hint();
        if (hint == shown) return;
        shown = hint;
        text.text = hint;
    }

    string Hint()
    {
        if (director.Sim == null || !director.Tuning.Level(director.Difficulty).stepHints) return "";
        var car = box.Active;
        if (car == null || car.State != PitCarController.CarState.Stopped) return "";
        bool allDone = true;
        for (int i = 0; i < 4; i++) if (!car.CornerChanged(i) || car.Corners[i].State != WheelCorner.CornerState.Tight) allDone = false;
        bool wingDone = !car.FrontWing.HasDamagedWing && car.FrontWing.State == FrontWingMount.MountState.Fitted;

        if (!allDone || !wingDone)
        {
            if (!frontJack.InSocket) return "NEXT: FRONT JACK IN";
            if (!rearJack.InSocket) return "NEXT: REAR JACK IN";
            if (!car.IsLifted) return "NEXT: LIFT BOTH JACKS";
            if (car.FrontWing.HasDamagedWing) return "NEXT: DAMAGED WING OFF";
            if (car.FrontWing.State == FrontWingMount.MountState.Empty) return "NEXT: FIT THE SPARE WING";
            for (int i = 0; i < 4; i++)
            {
                var c = car.Corners[i];
                bool changed = car.CornerChanged(i);
                if (c.State == WheelCorner.CornerState.Empty) return "NEXT: FIT " + c.CornerName;
                if (!changed && c.State == WheelCorner.CornerState.Tight) return "NEXT: LOOSEN " + c.CornerName;
                if (!changed && c.State == WheelCorner.CornerState.Loose) return "NEXT: " + c.CornerName + " OFF";
                if (changed && c.State == WheelCorner.CornerState.Loose) return "NEXT: TIGHTEN " + c.CornerName;
            }
        }
        if (frontJack.IsLifted || rearJack.IsLifted) return "NEXT: JACKS DOWN";
        if (frontJack.InSocket || rearJack.InSocket) return "NEXT: JACKS OUT";
        return "NEXT: RELEASE!";
    }
}
