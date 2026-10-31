using UnityEngine;

/// <summary>
/// Data on a wheel prefab: front or rear size, and the nut point on its outer face
/// (forward = outward along the axle, i.e. the direction the wheel gun must come from, reversed).
/// </summary>
public class WheelInfo : MonoBehaviour
{
    public enum WheelSize { Front, Rear }

    public WheelSize size;
    public Transform nutPoint;
}
