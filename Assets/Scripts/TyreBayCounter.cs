using TMPro;
using UnityEngine;

/// <summary>
/// The count on a TireWall bay's (compound-coloured) sign during a race with a tyre allocation: new sets left ("x2")
/// in white, the front / rear wheel counts underneath when they differ, dark grey when that compound is used up.
/// Empty with no allocation (practice, Easy).
/// </summary>
public class TyreBayCounter : MonoBehaviour
{
    [SerializeField] TyreCompound compound;
    [SerializeField] TextMeshPro setsText, wheelsText;

    static readonly Color Dim = new Color(0.12f, 0.12f, 0.13f);
    float next;
    int lastKey = int.MinValue;

    void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 0.25f;
        var alloc = TyreAllocation.Instance;
        bool show = alloc != null && alloc.Limited;
        int f = show ? alloc.Left(compound, WheelInfo.WheelSize.Front) : -1;
        int r = show ? alloc.Left(compound, WheelInfo.WheelSize.Rear) : -1;
        int key = show ? f * 100 + r : -1;
        if (key == lastKey) return;
        lastKey = key;
        if (!show) { setsText.text = ""; wheelsText.text = ""; return; }
        int sets = alloc.Sets(compound);
        bool empty = f == 0 && r == 0;
        setsText.text = "x" + sets;
        setsText.color = empty ? Dim : Color.white;
        wheelsText.text = f != r ? $"F {f}   R {r}" : "";
        wheelsText.color = sets == 0 ? new Color(0.5f, 0.5f, 0.52f) : Color.white;
    }
}
