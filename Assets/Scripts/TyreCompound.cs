using UnityEngine;

/// <summary>F1 tyre compounds: three slicks plus the grooved intermediate and wet.</summary>
public enum TyreCompound { Soft, Medium, Hard, Inter, Wet }

public static class TyreCompounds
{
    /// <summary>Inter and Wet use the grooved tyre meshes.</summary>
    public static bool IsGrooved(this TyreCompound c) => c == TyreCompound.Inter || c == TyreCompound.Wet;

    public static TyreCompound Next(this TyreCompound c) => (TyreCompound)(((int)c + 1) % 5);

    /// <summary>Sidewall colour (same as the F1_Tyre_* materials).</summary>
    public static Color Colour(this TyreCompound c) => c switch
    {
        TyreCompound.Soft   => new Color32(0xE3, 0x26, 0x1C, 0xFF),
        TyreCompound.Medium => new Color32(0xF5, 0xC5, 0x18, 0xFF),
        TyreCompound.Hard   => new Color32(0xF2, 0xF4, 0xF7, 0xFF),
        TyreCompound.Inter  => new Color32(0x2D, 0xB8, 0x4C, 0xFF),
        _                   => new Color32(0x1E, 0x7B, 0xE0, 0xFF),
    };

    public static string Upper(this TyreCompound c) => c.ToString().ToUpperInvariant();
}
