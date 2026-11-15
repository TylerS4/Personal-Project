using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The release light ahead of the box: off while the car is away or leaving, red while it is arriving or stopped and
/// not safe to release, green while it is stopped and safe (all four corners tight, both jacks lowered and out of
/// their sockets). Swaps the lamp materials between F1_Lamp_Off / F1_Lamp_Red / F1_Lamp_Green.
/// </summary>
public class ReleaseLight : MonoBehaviour
{
    public enum LightState { Off, Red, Green }

    [SerializeField] PitBox box;                       // follows the car that has the box
    PitCarController car => box.Active;
    [SerializeField] Renderer[] redLamps;              // Lamp_Red_L/R
    [SerializeField] Renderer[] greenLamps;            // Lamp_Green_L/R
    [SerializeField] Material lampOff, lampRed, lampGreen;

    public UnityEvent OnGreen;                         // hook for a beep later

    public LightState State { get; private set; }

    /// <summary>Why it is red while the car is stopped ("FR LOOSE", "JACKS"); null otherwise.</summary>
    public string Reason { get; private set; }

    void Start() => Apply(LightState.Off, true);

    void Update()
    {
        string reason = null;
        var next = LightState.Off;
        if (car.State == PitCarController.CarState.Arriving) next = LightState.Red;
        else if (car.State == PitCarController.CarState.Stopped)
            next = car.IsSafeToRelease(out reason) ? LightState.Green : LightState.Red;
        Reason = reason;
        Apply(next, false);
    }

    void Apply(LightState next, bool force)
    {
        if (next == State && !force) return;
        State = next;
        foreach (var r in redLamps) r.sharedMaterial = next == LightState.Red ? lampRed : lampOff;
        foreach (var r in greenLamps) r.sharedMaterial = next == LightState.Green ? lampGreen : lampOff;
        if (next == LightState.Green && !force) OnGreen?.Invoke();
    }
}
