using UnityEngine;

/// <summary>
/// Grandstand flag idle motion: turns the whole flag a few degrees back and forth about its pole (local Y), each with
/// its own phase so they don't move in step. Purely cosmetic (scenery, see SceneryBuilder).
/// </summary>
public class FlagSway : MonoBehaviour
{
    [SerializeField] float amplitude = 8f;     // degrees each way
    [SerializeField] float speed = 1.4f;       // radians per second

    Quaternion baseRotation;
    float phase;

    void Start()
    {
        baseRotation = transform.localRotation;
        phase = Random.value * 10f;
    }

    void Update()
    {
        float a = Mathf.Sin(Time.time * speed + phase) * amplitude;
        transform.localRotation = baseRotation * Quaternion.Euler(0, a, 0);
    }
}
