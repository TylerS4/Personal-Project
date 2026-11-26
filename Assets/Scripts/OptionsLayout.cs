/// <summary>
/// The Options menu's rows, in one table: the scene builder creates a uGUI row per entry (Tabs/&lt;TAB&gt;/Row_&lt;key&gt;)
/// and OptionsMenu binds each row to the GameSettings property with the same name.
/// </summary>
public static class OptionsLayout
{
    public enum Kind { Slider, Choice, Toggle, Button }

    public class Row
    {
        public string tab, key, label, unit;
        public Kind kind;
        public float min, max;
        public string[] choices;   // Choice: labels shown
        public int[] values;       // Choice: stored value per label (default 0, 1, 2...)
    }

    public static readonly string[] Tabs = { "AUDIO", "COMFORT", "BODY", "GAMEPLAY", "DISPLAY" };

    static Row Slider(string tab, string key, string label, float min, float max, string unit) =>
        new Row { tab = tab, key = key, label = label, kind = Kind.Slider, min = min, max = max, unit = unit };
    static Row Choice(string tab, string key, string label, string[] choices, int[] values = null) =>
        new Row { tab = tab, key = key, label = label, kind = Kind.Choice, choices = choices, values = values };
    static Row Toggle(string tab, string key, string label) => new Row { tab = tab, key = key, label = label, kind = Kind.Toggle };
    static Row Button(string tab, string key, string label) => new Row { tab = tab, key = key, label = label, kind = Kind.Button };

    // unit: "%" (0..1 shown as %), "cm" (metres shown as signed cm), "m", "deg/s"
    public static readonly Row[] Rows =
    {
        Slider("AUDIO", nameof(GameSettings.MasterVolume), "Master", 0, 1, "%"),
        Slider("AUDIO", nameof(GameSettings.SfxVolume), "Effects (SFX)", 0, 1, "%"),
        Slider("AUDIO", nameof(GameSettings.CarVolume), "Car engine", 0, 1, "%"),
        Slider("AUDIO", nameof(GameSettings.AmbienceVolume), "Ambience", 0, 1, "%"),
        Slider("AUDIO", nameof(GameSettings.VoiceVolume), "Radio voice", 0, 1, "%"),

        Choice("COMFORT", nameof(GameSettings.Turn), "Turn", new[] { "SNAP", "SMOOTH" }),
        Choice("COMFORT", nameof(GameSettings.SnapAngle), "Snap angle", new[] { "30°", "45°", "90°" }, new[] { 30, 45, 90 }),
        Slider("COMFORT", nameof(GameSettings.SmoothTurnSpeed), "Smooth turn speed", 30, 180, "deg/s"),
        Toggle("COMFORT", nameof(GameSettings.MoveEnabled), "Continuous move"),
        Choice("COMFORT", nameof(GameSettings.MoveSpeed), "Move speed", new[] { "SLOW", "NORMAL", "FAST" }),
        Choice("COMFORT", nameof(GameSettings.Vignette), "Comfort vignette", new[] { "OFF", "LOW", "HIGH" }),

        Choice("BODY", nameof(GameSettings.HolsterSide), "Gun holster side", new[] { "LEFT", "RIGHT" }),
        Slider("BODY", nameof(GameSettings.HolsterHeightOffset), "Holster height", -0.15f, 0.15f, "cm"),
        Button("BODY", "Calibrate", "Calibrate height"),
        Toggle("BODY", nameof(GameSettings.Seated), "Seated mode"),
        Slider("BODY", nameof(GameSettings.SeatedOffset), "Seated lift", 0.2f, 0.6f, "m"),
        Choice("BODY", nameof(GameSettings.DominantHand), "Dominant hand", new[] { "LEFT", "RIGHT" }),

        Toggle("GAMEPLAY", nameof(GameSettings.Haptics), "Haptics"),
        Slider("GAMEPLAY", nameof(GameSettings.HapticStrength), "Haptic strength", 0.2f, 1, "%"),
        Choice("GAMEPLAY", nameof(GameSettings.GunAssist), "Wheel gun assist", new[] { "OFF", "NORMAL", "EASY" }),
        Toggle("GAMEPLAY", nameof(GameSettings.ShowDebugPanel), "Debug panel"),
        Button("GAMEPLAY", "Reset", "Reset all settings"),

        Slider("DISPLAY", nameof(GameSettings.GarageLights), "Garage lights", 0.5f, 1.5f, "%"),
        Slider("DISPLAY", nameof(GameSettings.Brightness), "Brightness (car & props)", 0.8f, 1.2f, "%"),
        Choice("DISPLAY", nameof(GameSettings.Effects), "Effects", new[] { "OFF", "LOW", "HIGH" }),
    };
}
