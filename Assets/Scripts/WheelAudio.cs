using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// On each wheel prefab: a thud when a socket (hub, rack or cart slot) takes the wheel after a hand had it, and a rubber
/// bump on hard collisions of a loose wheel (volume by impact speed, rate-limited). Wheels spawned straight into a socket (car arrival,
/// rack fill) stay silent.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class WheelAudio : MonoBehaviour
{
    [SerializeField] AudioClip snapThud;
    [SerializeField] AudioClip bump;
    [SerializeField] float minBumpSpeed = 1.2f;        // m/s relative impact speed for the quietest bump
    [SerializeField] float fullBumpSpeed = 5f;
    [SerializeField] float minInterval = 0.15f;        // s between sounds from this wheel

    AudioSource source;
    XRGrabInteractable grab;
    bool handledSinceSocket;   // a hand had it since the last socket
    float lastSound = -1f;

    void Awake()
    {
        source = GetComponent<AudioSource>();
        grab = GetComponent<XRGrabInteractable>();
    }

    void OnEnable() => grab.selectEntered.AddListener(OnSelected);
    void OnDisable() => grab.selectEntered.RemoveListener(OnSelected);

    void OnSelected(SelectEnterEventArgs args)
    {
        if (!(args.interactorObject is XRSocketInteractor)) { handledSinceSocket = true; return; }
        if (!handledSinceSocket) return;
        handledSinceSocket = false;
        lastSound = Time.time;
        PitAudio.Play(source, snapThud, 0.9f, Random.Range(0.95f, 1.05f));
    }

    // Only loose wheels bump: a wheel held by a socket or hand jitters against the floor/car (e.g. when the car drops off
    // the jacks) and would fire again and again.
    /// <summary>A loose wheel hit something hard (contact point, impact speed m/s): effects puff a little dust.</summary>
    public static event System.Action<Vector3, float> HardHit;

    void OnCollisionEnter(Collision collision)
    {
        if (grab.isSelected) return;
        float speed = collision.relativeVelocity.magnitude;
        if (speed < minBumpSpeed || Time.time - lastSound < minInterval) return;
        lastSound = Time.time;
        HardHit?.Invoke(collision.contactCount > 0 ? collision.GetContact(0).point : transform.position, speed);
        PitAudio.Play(source, bump, Mathf.InverseLerp(minBumpSpeed, fullBumpSpeed, speed) * 0.8f + 0.2f, Random.Range(0.9f, 1.1f));
    }
}
