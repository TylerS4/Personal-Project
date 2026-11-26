using UnityEngine;

/// <summary>Small "pop" on a world-space text or panel: scale 1 -> 1.1 -> 1 over `duration` (pit board call, stop result).</summary>
public class ScalePunch : MonoBehaviour
{
    [SerializeField] float amount = 0.1f;
    [SerializeField] float duration = 0.3f;

    Vector3 rest;
    float started = -1f;

    void Awake() => rest = transform.localScale;

    public void Punch()
    {
        started = Time.time;
        enabled = true;
    }

    void Update()
    {
        if (started < 0f) { enabled = false; return; }
        float t = (Time.time - started) / duration;
        if (t >= 1f) { transform.localScale = rest; started = -1f; enabled = false; return; }
        transform.localScale = rest * (1f + amount * Mathf.Sin(t * Mathf.PI));
    }
}
