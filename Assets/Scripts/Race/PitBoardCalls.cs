using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// The pit board (timing stand screen) during a race: one block per car with the engineer's call: car number, the
/// compound in its colour (or YOUR CALL), how many laps until it boxes, and FRONT WING when the wing has to come off.
/// A car without a call shows its position. The practice board ("BOX: MEDIUM") is hidden while a race runs.
/// </summary>
public class PitBoardCalls : MonoBehaviour
{
    [SerializeField] RaceDirector director;
    [SerializeField] Engineer engineer;
    [SerializeField] PitStrategy strategy;             // owns the practice board
    [SerializeField] TextMeshPro text;

    readonly StringBuilder sb = new StringBuilder(256);
    bool shown;
    float nextRefresh;
    static readonly string[] CompoundHex =
    {
        RaceText.Hex(TyreCompound.Soft.Colour()), RaceText.Hex(TyreCompound.Medium.Colour()), RaceText.Hex(TyreCompound.Hard.Colour()),
        RaceText.Hex(TyreCompound.Inter.Colour()), RaceText.Hex(TyreCompound.Wet.Colour()),
    };
    static readonly string[] CompoundName = { "SOFT", "MEDIUM", "HARD", "INTER", "WET" };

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
            if (i > 0) sb.Append('\n');
            if (call == null)
            {
                sb.Append("<size=55%><color=#8E8E93>CAR ").Int(c.entry.number).Append("   P").Int(c.position);
                if (c.finished) sb.Append("  FINISHED");
                sb.Append("</color></size>\n<size=30%> </size>");
                continue;
            }
            sb.Append("<size=70%>CAR ").Int(c.entry.number).Append("</size>  ");
            if (call.yourCall) sb.Append("YOUR CALL");
            else sb.Append("<color=").Append(CompoundHex[(int)call.compound]).Append('>').Append(CompoundName[(int)call.compound]).Append("</color>");
            sb.Append("\n<size=48%>");
            float laps = call.LapsToBox;
            if (c.InPit) sb.Append("IN THE PIT LANE");
            else if (laps <= 1f) sb.Append(blink ? "<color=#FF3B30>BOX THIS LAP</color>" : "BOX THIS LAP");
            else sb.Append("BOX IN ").Int(Mathf.CeilToInt(laps)).Append(" LAPS");
            if (call.wing) sb.Append("  <color=#FF8A1A>+ WING</color>");
            if (call.doubleStack && !c.InPit) sb.Append("  <color=#8E8E93>STACK</color>");
            sb.Append("</size>");
        }
        text.SetText(sb);
    }
}
