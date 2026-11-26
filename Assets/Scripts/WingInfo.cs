using UnityEngine;

/// <summary>Data on a wing prefab (front wing, or rear wing for the race setup): which wing it is (High / Low downforce, or Damaged = front only).</summary>
public class WingInfo : MonoBehaviour
{
    public enum Level { High, Low, Damaged }

    public Level level;
}
