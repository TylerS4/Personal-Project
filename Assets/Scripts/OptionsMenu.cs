using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// In-headset Options menu (world-space uGUI canvas built by the scene builder, rows from OptionsLayout).
/// Left controller Menu button (or Esc in the editor) opens/closes it; it appears 0.8 m in front of the head at about
/// eye height, facing the player, and stays put. While open the game is paused (Time.timeScale 0, AudioListener
/// paused, locomotion off) and a dim backdrop sits behind the panel; the menu's own clicks ignore the pause.
/// Every control writes straight into GameSettings, which saves and notifies the systems.
/// </summary>
public class OptionsMenu : MonoBehaviour
{
    [SerializeField] GameObject root;                 // canvas + backdrop (inactive while closed)
    [SerializeField] Transform head;                  // Main Camera
    [SerializeField] RigSettings rig;
    [SerializeField] AudioSource clickSource;         // SFX group, ignores the listener pause
    [SerializeField] AudioSource voiceTestSource;     // Voice group + a sample line, ignores the listener pause (optional)
    [SerializeField] float distance = 0.8f;
    [SerializeField] float belowEyes = 0.1f;
    [SerializeField] float minDistance = 0.45f;       // closest the panel comes when something is in the way

    public bool IsOpen { get; private set; }

    InputAction toggleAction;
    float timeScaleBefore = 1f;
    float resetArmedUntil = -1f;
    readonly Dictionary<string, System.Action> refreshers = new Dictionary<string, System.Action>();
    readonly Dictionary<string, GameObject> tabs = new Dictionary<string, GameObject>();
    readonly Dictionary<string, Image> tabButtons = new Dictionary<string, Image>();
    TextMeshProUGUI resetLabel, calibrateLabel;

    static readonly Color TabOff = new Color(0.17f, 0.19f, 0.24f), TabOn = new Color(0.05f, 0.25f, 0.8f);

    void Awake()
    {
        toggleAction = new InputAction("Options Menu", InputActionType.Button, "<XRController>{LeftHand}/{MenuButton}");
        toggleAction.AddBinding("<Keyboard>/escape");
        toggleAction.performed += _ => Toggle();

        var canvas = root.transform.Find("Canvas");
        foreach (var tab in OptionsLayout.Tabs)
        {
            tabs[tab] = canvas.Find("Tabs/" + tab).gameObject;
            var button = canvas.Find("TabBar/" + tab).GetComponent<Button>();
            tabButtons[tab] = button.GetComponent<Image>();
            string t = tab;
            button.onClick.AddListener(() => { Click(); ShowTab(t); });
        }
        canvas.Find("Close").GetComponent<Button>().onClick.AddListener(() => { Click(); Close(); });
        foreach (var row in OptionsLayout.Rows) Bind(row, canvas.Find($"Tabs/{row.tab}/Row_{row.key}"));
        ShowTab(OptionsLayout.Tabs[0]);
        root.SetActive(false);
    }

    void OnEnable()
    {
        toggleAction.Enable();
        GameSettings.Changed += OnSettingsChanged;
    }

    void OnDisable()
    {
        toggleAction.Disable();
        GameSettings.Changed -= OnSettingsChanged;
        if (IsOpen) Close();
    }

    void Update()
    {
        if (resetArmedUntil > 0 && Time.unscaledTime > resetArmedUntil) DisarmReset();
    }

    public void Toggle() { if (IsOpen) Close(); else Open(); }

    public void Open()
    {
        if (IsOpen) return;
        Vector3 fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.ProjectOnPlane(head.up, Vector3.up);
        fwd.Normalize();
        root.transform.SetPositionAndRotation(head.position + fwd * ClearDistance(fwd) - Vector3.up * belowEyes, Quaternion.LookRotation(fwd));
        root.SetActive(true);
        RefreshAll();

        timeScaleBefore = Time.timeScale > 0 ? Time.timeScale : 1f;
        Time.timeScale = 0f;              // car, stop timer, physics, jack/gun animations freeze
        AudioListener.pause = true;       // engine, ambience, loops pause; clickSource ignores it
        rig.SetLocomotionPaused(true);
        IsOpen = true;
    }

    // The panel would cut through anything solid at 0.8 m (e.g. the wheel gun on its hook for a short or seated player),
    // and things in front of it aren't dimmed. Bring it closer in 5 cm steps until the 0.9 x 0.6 m panel is clear,
    // down to minDistance. Colliders of the rig itself (hands, holster) and triggers don't count.
    float ClearDistance(Vector3 fwd)
    {
        var rot = Quaternion.LookRotation(fwd);
        var half = new Vector3(0.47f, 0.32f, 0.04f);
        int mask = ~(1 << LayerMask.NameToLayer("Ignore Raycast"));
        var rigRoot = head.root;
        for (float d = distance; d >= minDistance - 0.001f; d -= 0.05f)
        {
            var centre = head.position + fwd * d - Vector3.up * belowEyes;
            bool blocked = false;
            foreach (var c in Physics.OverlapBox(centre, half, rot, mask, QueryTriggerInteraction.Ignore))
                if (!c.transform.IsChildOf(rigRoot)) { blocked = true; break; }
            if (!blocked) return d;
        }
        return minDistance;
    }

    public void Close()
    {
        if (!IsOpen) return;
        DisarmReset();
        root.SetActive(false);
        Time.timeScale = timeScaleBefore;
        AudioListener.pause = false;
        rig.SetLocomotionPaused(false);
        IsOpen = false;
    }

    public void ShowTab(string tab)
    {
        foreach (var kv in tabs) kv.Value.SetActive(kv.Key == tab);
        foreach (var kv in tabButtons) kv.Value.color = kv.Key == tab ? TabOn : TabOff;
    }

    void Click() { if (clickSource != null) clickSource.Play(); }

    void VoiceTest() { if (voiceTestSource != null) voiceTestSource.Play(); }

    void OnSettingsChanged(string key)
    {
        if (key == "All") RefreshAll();
        else if (refreshers.TryGetValue(key, out var r)) r();
    }

    void RefreshAll() { foreach (var r in refreshers.Values) r(); }

    // ---------------------------------------------------------------- binding rows to GameSettings

    void Bind(OptionsLayout.Row row, Transform t)
    {
        if (t == null) { Debug.LogWarning("[Options] missing row " + row.key); return; }
        var prop = typeof(GameSettings).GetProperty(row.key, BindingFlags.Public | BindingFlags.Static);
        var value = t.Find("Value")?.GetComponent<TextMeshProUGUI>();
        switch (row.kind)
        {
            case OptionsLayout.Kind.Slider:
            {
                var slider = t.Find("Slider").GetComponent<Slider>();
                slider.minValue = row.min;
                slider.maxValue = row.max;
                slider.onValueChanged.AddListener(v => { prop.SetValue(null, v); value.text = Format(row, v); });
                // Test click when an audio slider is let go (SFX group, so it plays at the new level).
                if (row.tab == "AUDIO" && (row.key == nameof(GameSettings.SfxVolume) || row.key == nameof(GameSettings.MasterVolume)))
                    AddPointerUp(slider.gameObject, Click);
                // The radio slider plays a sample line through the Voice group instead (radio filter + new level).
                if (row.key == nameof(GameSettings.VoiceVolume)) AddPointerUp(slider.gameObject, VoiceTest);
                refreshers[row.key] = () =>
                {
                    float v = (float)prop.GetValue(null);
                    slider.SetValueWithoutNotify(v);
                    value.text = Format(row, v);
                };
                break;
            }
            case OptionsLayout.Kind.Choice:
            {
                int[] values = row.values ?? Indices(row.choices.Length);
                int Current() => System.Array.IndexOf(values, System.Convert.ToInt32(prop.GetValue(null)));
                void Step(int d)
                {
                    int i = Mathf.Clamp(Current() + d, 0, values.Length - 1);
                    object v = prop.PropertyType.IsEnum ? System.Enum.ToObject(prop.PropertyType, values[i]) : (object)values[i];
                    prop.SetValue(null, v);
                    Click();
                }
                t.Find("Prev").GetComponent<Button>().onClick.AddListener(() => Step(-1));
                t.Find("Next").GetComponent<Button>().onClick.AddListener(() => Step(+1));
                refreshers[row.key] = () => value.text = row.choices[Mathf.Max(0, Current())];
                break;
            }
            case OptionsLayout.Kind.Toggle:
            {
                var toggle = t.Find("Toggle").GetComponent<UnityEngine.UI.Toggle>();
                var label = toggle.GetComponentInChildren<TextMeshProUGUI>();
                toggle.onValueChanged.AddListener(on => { prop.SetValue(null, on); label.text = on ? "ON" : "OFF"; Click(); });
                refreshers[row.key] = () =>
                {
                    bool on = (bool)prop.GetValue(null);
                    toggle.SetIsOnWithoutNotify(on);
                    label.text = on ? "ON" : "OFF";
                };
                break;
            }
            case OptionsLayout.Kind.Button:
            {
                var button = t.Find("Button").GetComponent<Button>();
                var label = button.GetComponentInChildren<TextMeshProUGUI>();
                if (row.key == "Reset") { resetLabel = label; button.onClick.AddListener(PressReset); }
                if (row.key == "Calibrate")
                {
                    calibrateLabel = label;
                    button.onClick.AddListener(Calibrate);
                    refreshers[nameof(GameSettings.PlayerHeight)] = () => calibrateLabel.text = GameSettings.PlayerHeight > 0.5f
                        ? $"CALIBRATE  ({GameSettings.PlayerHeight:0.00} m)" : "CALIBRATE  (stand straight)";
                }
                break;
            }
        }
    }

    // Stand straight and press: eye height / 0.93 = body height; the holster follows it (GameSettings.HolsterHeight).
    public void Calibrate()
    {
        Click();
        GameSettings.PlayerHeight = Mathf.Clamp(rig.StandingHeadHeight / 0.93f, 1.2f, 2.2f);
    }

    // Reset needs a second press within 4 s (no pop-up dialogs in VR).
    public void PressReset()
    {
        Click();
        if (resetArmedUntil > 0)
        {
            DisarmReset();
            GameSettings.ResetAll();
            return;
        }
        resetArmedUntil = Time.unscaledTime + 4f;
        resetLabel.text = "PRESS AGAIN TO RESET";
        resetLabel.color = new Color(1f, 0.35f, 0.3f);
    }

    void DisarmReset()
    {
        resetArmedUntil = -1f;
        if (resetLabel == null) return;
        resetLabel.text = "RESET TO DEFAULTS";
        resetLabel.color = Color.white;
    }

    static string Format(OptionsLayout.Row row, float v) => row.unit switch
    {
        "%" => $"{Mathf.RoundToInt(v * 100)}%",
        "cm" => $"{(v >= 0 ? "+" : "")}{Mathf.RoundToInt(v * 100)} cm",
        "m" => $"{v:0.00} m",
        "deg/s" => $"{Mathf.RoundToInt(v)}°/s",
        _ => v.ToString("0.00")
    };

    static int[] Indices(int n) { var a = new int[n]; for (int i = 0; i < n; i++) a[i] = i; return a; }

    static void AddPointerUp(GameObject go, System.Action action)
    {
        var trigger = go.AddComponent<EventTrigger>();
        var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
        entry.callback.AddListener(_ => action());
        trigger.triggers.Add(entry);
    }
}
