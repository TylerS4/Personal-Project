using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Runs physics at the headset's refresh rate: once the XR display reports its rate (Link decides it: usually 72, 80
/// or 90 Hz; the Quest standalone runtime defaults to 72), Time.fixedDeltaTime = 1 / rate, so grabbed props, sockets
/// and jacks move once per displayed frame. Nothing is forced on the headset. Fallback without a headset: 1/90 s.
/// </summary>
public class XRRefreshRate : MonoBehaviour
{
    [SerializeField] float fallbackHz = 90f;
    [SerializeField] float giveUpAfter = 10f;   // s: keep asking while the XR session starts

    public float AppliedHz { get; private set; }

    readonly List<XRDisplaySubsystem> displays = new List<XRDisplaySubsystem>();

    void Start() => Apply(fallbackHz);

    void Update()
    {
        if (Time.unscaledTime > giveUpAfter) { enabled = false; return; }
        SubsystemManager.GetSubsystems(displays);
        foreach (var d in displays)
            if (d.running && d.TryGetDisplayRefreshRate(out float hz) && hz > 30f && hz < 200f)
            {
                Apply(hz);
                enabled = false;
                return;
            }
    }

    void Apply(float hz)
    {
        AppliedHz = hz;
        Time.fixedDeltaTime = 1f / hz;
    }
}
