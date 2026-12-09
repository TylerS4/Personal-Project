using System;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// The pit console at the garage opening (PitConsole model): two big BOX buttons, CAR 1 and CAR 2
/// (XRSimpleInteractable: select = press, the cap dips 12 mm, haptic pulse). Dark outside safety car offers; while
/// the engineer offers "box this lap?" for a car its button blinks amber, pressing it boxes that car at the offer's pit
/// entry (Engineer.PressBox; the other car's offer then moves a lap back) and it turns green until the car is in the pit lane. A press after the
/// window closed is ignored (the radio says it's too late). The small ASK button stays dark (later: Pit Wall mode).
/// </summary>
public class PitConsole : MonoBehaviour
{
    public enum ButtonState { Dark, Offer, Boxing }

    [SerializeField] Engineer engineer;
    [SerializeField] XRSimpleInteractable[] buttons;   // car 1, car 2 (hit volumes over the caps)
    [SerializeField] Transform[] caps;                 // Button_Car1, Button_Car2 (dip on press)
    [SerializeField] Renderer[] lamps;                 // the caps' renderers (lamp material swapped)
    [SerializeField] TextMeshPro[] labels;             // "BOX CAR 1" / "BOX CAR 2" on the front strip
    [SerializeField] Material lampOff, lampOffer, lampBoxing;
    [SerializeField] float pressDepth = 0.012f;
    [SerializeField, Range(0, 1)] float hapticAmplitude = 0.7f;
    [SerializeField] float hapticDuration = 0.1f;

    static readonly Color LabelDark = new Color(0.45f, 0.45f, 0.48f), LabelOffer = new Color(1f, 0.78f, 0.1f),
                          LabelBoxing = new Color(0.25f, 0.9f, 0.35f);

    /// <summary>A button was pressed: car index and whether it boxed the car.</summary>
    public event Action<int, bool> Pressed;

    readonly ButtonState[] states = new ButtonState[2];
    readonly bool[] lit = new bool[2];
    Vector3[] capRest;
    Action<SelectEnterEventArgs>[] onPress;
    Action<SelectExitEventArgs>[] onRelease;

    public ButtonState State(int car) => states[car];

    void Awake()
    {
        capRest = new Vector3[caps.Length];
        for (int i = 0; i < caps.Length; i++) capRest[i] = caps[i].localPosition;
        onPress = new Action<SelectEnterEventArgs>[buttons.Length];
        onRelease = new Action<SelectExitEventArgs>[buttons.Length];
        for (int i = 0; i < buttons.Length; i++)
        {
            int k = i;
            onPress[i] = a => OnPress(k, a);
            onRelease[i] = _ => caps[k].localPosition = capRest[k];
        }
        for (int i = 0; i < 2; i++) Apply(i, ButtonState.Dark, false, true);
    }

    void OnEnable()
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            buttons[i].selectEntered.AddListener(onPress[i].Invoke);
            buttons[i].selectExited.AddListener(onRelease[i].Invoke);
        }
    }

    void OnDisable()
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            buttons[i].selectEntered.RemoveListener(onPress[i].Invoke);
            buttons[i].selectExited.RemoveListener(onRelease[i].Invoke);
        }
    }

    void OnPress(int i, SelectEnterEventArgs args)
    {
        // Dip along the console's down axis (the caps' own axes come from the FBX).
        caps[i].position = caps[i].parent.TransformPoint(capRest[i]) - transform.up * pressDepth;
        if (args.interactorObject is Component c)
        {
            var haptics = c.GetComponentInParent<HapticImpulsePlayer>();
            if (haptics != null) haptics.SendHapticImpulse(hapticAmplitude, hapticDuration);
        }
        Press(i);
    }

    /// <summary>What a press does (also used by tests and the scripted crew): box car i if its offer is open.</summary>
    public bool Press(int i)
    {
        bool boxed = engineer.PressBox(i);
        Debug.Log($"[PitConsole] BOX CAR {i + 1} pressed: {(boxed ? "boxing this lap" : "no open offer")}");
        Pressed?.Invoke(i, boxed);
        return boxed;
    }

    void Update()
    {
        bool blink = Time.unscaledTime % 0.8f < 0.55f;
        for (int i = 0; i < 2; i++)
        {
            var offer = engineer.Offer(i);
            var call = engineer.Call(i);
            var next = ButtonState.Dark;
            if (offer != null && offer.Open) next = ButtonState.Offer;
            else if (offer != null && offer.state == SafetyCarOffer.OfferState.Accepted && call != null && call.safetyCar && !call.car.InPit)
                next = ButtonState.Boxing;
            Apply(i, next, next == ButtonState.Offer ? blink : next == ButtonState.Boxing, false);
        }
    }

    void Apply(int i, ButtonState state, bool on, bool force)
    {
        if (!force && states[i] == state && lit[i] == on) return;
        states[i] = state;
        lit[i] = on;
        var mat = !on ? lampOff : state == ButtonState.Boxing ? lampBoxing : lampOffer;
        if (lamps[i] != null)
        {
            var mats = lamps[i].sharedMaterials;
            for (int k = 0; k < mats.Length; k++) mats[k] = mat;
            lamps[i].sharedMaterials = mats;
        }
        if (labels != null && i < labels.Length && labels[i] != null)
            labels[i].color = state == ButtonState.Offer ? LabelOffer : state == ButtonState.Boxing ? LabelBoxing : LabelDark;
    }
}
