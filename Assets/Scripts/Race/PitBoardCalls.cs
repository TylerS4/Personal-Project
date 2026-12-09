using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// The pit board (timing stand screen) during a race: one block per car with the engineer's call: car number, the
/// compound in its colour (or YOUR CALL), how many laps until it boxes, and FRONT WING when the wing has to come off.
/// A car without a call shows its position. The practice board ("BOX: MEDIUM") is hidden while a race runs.
/// Safety car: an open offer shows "SAFETY CAR / BOX THIS LAP?" with a bar running down to the pit entry; cars without a
/// call get a yellow SC tag. Crew tasks: FLAP+2 with the call (FLAP OK in green once the wing shows the target), and
/// DEBRIS L / R while the parked car still has debris in a sidepod.
/// </summary>
public class PitBoardCalls : MonoBehaviour
{
    [SerializeField] RaceDirector director;
    [SerializeField] Engineer engineer;
    [SerializeField] PitStrategy strategy;             // owns the practice board
    [SerializeField] TextMeshPro text;
    [SerializeField] PitBox box;
    [SerializeField] CrewTasks tasks;

    readonly StringBuilder sb = new StringBuilder(256);
    bool shown;
    float nextRefresh;
    static readonly string[] CompoundHex =
    {
        RaceText.Hex(TyreCompound.Soft.Colour()), RaceText.Hex(TyreCompound.Medium.Colour()), RaceText.Hex(TyreCompound.Hard.Colour()),
        RaceText.Hex(TyreCompound.Inter.Colour()), RaceText.Hex(TyreCompound.Wet.Colour()),
    };
    static readonly string[] CompoundName = { "SOFT", "MEDIUM", "HARD", "INTER", "WET" };
    const int BarLength = 16;

    void Start() => Show(false);

    void Show(bool race)
    {
        shown = race;
        text.enabled = race;
        strategy.SetBoardVisible(!race);
    }

    void Update()
    {
        var sim = director.Sim;
        if ((sim != null) != shown) Show(sim != null);
        if (sim == null || Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 0.2f;

        sb.Clear();
        bool blink = (int)(Time.unscaledTime * 2.5f) % 2 == 0;
        for (int i = 0; i < 2; i++)
        {
            var c = sim.cars[i];
            var call = engineer.Call(i);
            var offer = engineer.Offer(i);
            if (i > 0) sb.Append('\n');
            if (offer != null && offer.Open)
            {
                // "Box this lap? Your call": the bar runs down to the pit entry (then the window is gone).
                sb.Append("<size=70%>CAR ").Int(c.entry.number).Append("  <color=#F5C518>SAFETY CAR</color></size>\n<size=48%>");
                if (offer.nextLap) sb.Append(blink ? "<color=#F5C518>BOX NEXT LAP?</color>  " : "BOX NEXT LAP?  ");
                else sb.Append(blink ? "<color=#F5C518>BOX THIS LAP?</color>  " : "BOX THIS LAP?  ");
                int filled = Mathf.CeilToInt(offer.Remaining01 * BarLength);
                sb.Append("<color=#F5C518>");
                for (int k = 0; k < filled; k++) sb.Append('|');
                sb.Append("</color><color=#3A3A3C>");
                for (int k = filled; k < BarLength; k++) sb.Append('|');
                sb.Append("</color></size>");
                continue;
            }
            if (call == null)
            {
                sb.Append("<size=55%><color=#8E8E93>CAR ").Int(c.entry.number).Append("   P").Int(c.position);
                if (c.finished) sb.Append("  FINISHED");
                sb.Append("</color>");
                if (sim.SafetyCarOut && !c.finished) sb.Append("  <color=#F5C518>SC</color>");
                sb.Append("</size>\n<size=30%> </size>");
                continue;
            }
            sb.Append("<size=70%>CAR ").Int(c.entry.number).Append("</size>  ");
            if (call.yourCall) sb.Append("YOUR CALL");
            else
            {
                if (call.used) sb.Append("<size=70%>USED</size> ");
                sb.Append("<color=").Append(CompoundHex[(int)call.compound]).Append('>').Append(CompoundName[(int)call.compound]).Append("</color>");
                if (call.lastSet) sb.Append(" <size=55%><color=#FF8A1A>LAST SET</color></size>");
            }
            sb.Append("\n<size=48%>");
            float laps = call.LapsToBox;
            if (c.InPit) sb.Append("IN THE PIT LANE");
            else if (laps <= 1f) sb.Append(blink ? "<color=#FF3B30>BOX THIS LAP</color>" : "BOX THIS LAP");
            else sb.Append("BOX IN ").Int(Mathf.CeilToInt(laps)).Append(" LAPS");
            if (call.wing) sb.Append("  <color=#FF8A1A>+ WING</color>");
            var real = box != null && i < box.Cars.Count ? box.Cars[i] : null;
            if (call.flap != 0)
            {
                bool ok = real != null && tasks != null && tasks.FlapDone(real);
                if (ok) sb.Append("  <color=#34C759>FLAP OK</color>");
                else sb.Append("  <color=#F5C518>FLAP").Append(call.flap > 0 ? "+" : "-").Int(Mathf.Abs(call.flap)).Append("</color>");
            }
            if (real != null && tasks != null && c.InPit && tasks.DebrisCount(real) > 0)
                sb.Append("  <color=#FF8A1A>DEBRIS ").Append(real.Debris.Side == 0 ? 'L' : 'R').Append("</color>");
            sb.Append("</size>");
        }
        text.SetText(sb);
    }
}
