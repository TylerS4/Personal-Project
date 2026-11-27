using UnityEngine;

/// <summary>
/// The safety car in the pit area: yellow beacons (on the release light and the pit wall) flash while it's out, the
/// marshals' flags wave, and the crowd reacts a little (a murmur, then quieter while the field crawls; a cheer at the
/// green flag). Reads RaceDirector.Sim; nothing here feeds back into the race.
/// </summary>
public class SafetyCarVisuals : MonoBehaviour
{
    [SerializeField] RaceDirector director;
    [SerializeField] Renderer[] beacons;
    [SerializeField] Material lampOff, lampOn;
    [SerializeField] Transform[] marshalFlags;         // MarshalPost "Flag" children (origin = the marshal's hand)
    [SerializeField] AudioSource crowd;

    [SerializeField] float beaconPeriod = 0.7f;        // s per flash
    [SerializeField] float flagAngle = 40f, flagSpeed = 7f;
    [SerializeField] float crowdUnderSc = 0.7f, crowdPeak = 1.6f;   // x the crowd's normal volume

    Quaternion[] flagRest;
    bool wasOut;
    float crowdBase, crowdFrom, crowdTo, crowdT = 1f, crowdAfter, crowdHold;
    bool[] beaconOn;

    /// <summary>True while the beacons flash (tests).</summary>
    public bool Active { get; private set; }

    void Awake()
    {
        flagRest = new Quaternion[marshalFlags.Length];
        for (int i = 0; i < marshalFlags.Length; i++) flagRest[i] = marshalFlags[i].localRotation;
        beaconOn = new bool[beacons.Length];
        if (crowd != null) crowdBase = crowd.volume;
        SetBeacons(false, true);
    }

    void Update()
    {
        var sim = director.Sim;
        bool sc = sim != null && sim.SafetyCarOut;
        if (sc != wasOut)
        {
            // Out: a short murmur, then quieter. Green: a cheer, then back to normal.
            if (sc) Crowd(crowdPeak * 0.8f, 1.2f, crowdUnderSc);
            else Crowd(crowdPeak, 2.5f, 1f);
            wasOut = sc;
        }
        Active = sc;

        float phase = Time.time / beaconPeriod;
        for (int i = 0; i < beacons.Length; i++)
            SetBeacon(i, sc && (phase + i * 0.5f) % 1f < 0.5f, false);

        for (int i = 0; i < marshalFlags.Length; i++)
        {
            if (sc)
            {
                float a = Mathf.Sin(Time.time * flagSpeed + i * 1.7f) * flagAngle;
                marshalFlags[i].localRotation = flagRest[i] * Quaternion.Euler(a, 0f, a * 0.4f);
            }
            else marshalFlags[i].localRotation = flagRest[i];
        }

        TickCrowd();
    }

    // Crowd envelope: up to peak (x base) over 1 s, hold, then to `after` (x base) over 3 s.
    void Crowd(float peak, float hold, float after)
    {
        if (crowd == null) return;
        crowdFrom = crowd.volume;
        crowdTo = crowdBase * peak;
        crowdHold = hold;
        crowdAfter = crowdBase * after;
        crowdT = 0f;
    }

    void TickCrowd()
    {
        if (crowd == null || crowdT >= 5f + crowdHold) return;
        crowdT += Time.deltaTime;
        if (crowdT < 1f) crowd.volume = Mathf.Lerp(crowdFrom, crowdTo, crowdT);
        else if (crowdT < 1f + crowdHold) crowd.volume = crowdTo;
        else crowd.volume = Mathf.Lerp(crowdTo, crowdAfter, Mathf.Clamp01((crowdT - 1f - crowdHold) / 3f));
    }

    void SetBeacons(bool on, bool force)
    {
        for (int i = 0; i < beacons.Length; i++) SetBeacon(i, on, force);
    }

    void SetBeacon(int i, bool on, bool force)
    {
        if (!force && beaconOn[i] == on) return;
        beaconOn[i] = on;
        if (beacons[i] != null) beacons[i].sharedMaterial = on ? lampOn : lampOff;
    }
}
