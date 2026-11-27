using System;
using TMPro;
using UnityEngine;

/// <summary>
/// Front wing flap setting (-3..+3 clicks) on a front wing prefab (High / Low; the damaged wing has no adjusters).
/// Both endplate adjusters (FlapAdjuster) change this one value; the small indicators on the endplates show it.
/// The race carries the setting per car (RaceCar.flap): the arriving wing gets it, a spare starts at 0.
/// </summary>
public class WingFlap : MonoBehaviour
{
    public const int Min = -3, Max = 3;

    [SerializeField] TextMeshPro[] indicators;         // one per endplate, next to its adjuster

    public int Setting { get; private set; }

    /// <summary>The setting changed by a click: the wing and the direction (+1 / -1).</summary>
    public event Action<WingFlap, int> Changed;

    static readonly Color Neutral = new Color(0.85f, 0.85f, 0.88f), Plus = new Color(0.3f, 0.9f, 0.4f), MinusCol = new Color(1f, 0.6f, 0.15f);

    void Awake() => Refresh();

    /// <summary>Sets the value directly (arrival from the sim, tests). No event.</summary>
    public void Set(int value)
    {
        Setting = Mathf.Clamp(value, Min, Max);
        Refresh();
    }

    /// <summary>One click (+1 or -1). False when already at the end of the range.</summary>
    public bool Click(int direction)
    {
        int next = Mathf.Clamp(Setting + (direction > 0 ? 1 : -1), Min, Max);
        if (next == Setting) return false;
        Setting = next;
        Refresh();
        Changed?.Invoke(this, direction);
        return true;
    }

    public static string Text(int v) => v > 0 ? "+" + v : v.ToString();

    void Refresh()
    {
        if (indicators == null) return;
        foreach (var t in indicators)
        {
            if (t == null) continue;
            t.text = Text(Setting);
            t.color = Setting > 0 ? Plus : Setting < 0 ? MinusCol : Neutral;
        }
    }
}
