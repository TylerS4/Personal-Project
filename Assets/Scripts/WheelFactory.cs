using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// The one place wheels are made: Create(size, compound, pose). Keeps the number of loose wheels in the world
/// (not in a socket or hand) at or below maxLooseWheels by destroying the oldest loose one.
/// </summary>
public class WheelFactory : MonoBehaviour
{
    public static WheelFactory Instance { get; private set; }

    [SerializeField] GameObject frontPrefab;           // Assets/Prefabs/Wheel_Front.prefab
    [SerializeField] GameObject rearPrefab;            // Assets/Prefabs/Wheel_Rear.prefab
    [SerializeField] Transform wheelParent;            // --- INTERACTABLES ---
    [SerializeField] int maxLooseWheels = 16;

    readonly List<WheelInfo> created = new List<WheelInfo>();   // oldest first

    void Awake() => Instance = this;

    public WheelInfo Create(WheelInfo.WheelSize size, TyreCompound compound, Vector3 position, Quaternion rotation)
    {
        var prefab = size == WheelInfo.WheelSize.Front ? frontPrefab : rearPrefab;
        var wheel = Instantiate(prefab, position, rotation, wheelParent).GetComponent<WheelInfo>();
        wheel.SetCompound(compound);
        wheel.name = $"Wheel_{size}_{compound}";
        created.Add(wheel);
        TrimLooseWheels(wheel);
        return wheel;
    }

    // The new wheel counts as loose (it will be once it's put down) but is never the one destroyed.
    void TrimLooseWheels(WheelInfo newWheel)
    {
        created.RemoveAll(w => w == null);
        int loose = 0;
        foreach (var w in created) if (w == newWheel || IsLoose(w)) loose++;
        for (int i = 0; i < created.Count && loose > maxLooseWheels; i++)
        {
            var w = created[i];
            if (w == newWheel || !IsLoose(w)) continue;
            Destroy(w.gameObject);
            loose--;
        }
    }

    /// <summary>Race housekeeping: take away the used wheels (ones that came in on a car) that nobody is holding.</summary>
    public void ClearUsedLoose()
    {
        created.RemoveAll(w => w == null);
        foreach (var w in created)
            if (w.used && IsLoose(w)) Destroy(w.gameObject);
    }

    /// <summary>Remove every wheel that isn't in a socket or a hand (mode change).</summary>
    public void ClearLoose()
    {
        created.RemoveAll(w => w == null);
        foreach (var w in created)
            if (IsLoose(w)) Destroy(w.gameObject);
    }

    static bool IsLoose(WheelInfo w) => !w.GetComponent<XRGrabInteractable>().isSelected;
}
