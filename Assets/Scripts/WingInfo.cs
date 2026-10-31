using UnityEngine;

/// <summary>Data on a front wing prefab: which wing it is (High / Low downforce, or Damaged).</summary>
public class WingInfo : MonoBehaviour
{
    public enum Level { High, Low, Damaged }

    public Level level;
}
