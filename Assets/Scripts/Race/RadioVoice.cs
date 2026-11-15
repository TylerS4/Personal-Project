using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The race engineer on the radio. Say("car_1", "box_next_lap", "mediums") queues one message: a beep, then the
/// clips from the VoiceBank back to back. Messages wait their turn (a short queue; the oldest waiting one is dropped
/// when it overflows). 2D AudioSource on the "Voice" mixer group (radio band-pass, Options slider "Radio voice").
/// Runs on unscaled time, so the race's time scale doesn't matter, but it stops advancing while the game is paused
/// (the Options menu sets AudioListener.pause, which also pauses the source itself).
/// </summary>
public class RadioVoice : MonoBehaviour
{
    [SerializeField] VoiceBank bank;
    [SerializeField] AudioSource source;            // 2D, Voice group, playOnAwake off
    [SerializeField] float gap = 0.05f;             // s between two clips of a message
    [SerializeField] float messageGap = 0.35f;      // s between two messages
    [SerializeField] int maxQueued = 4;             // waiting messages (the one playing is not counted)
    [SerializeField] float beepVolume = 0.6f;

    /// <summary>Log every message as its ids ("[Radio] car_1 box_next_lap mediums"); used by tests.</summary>
    public static bool LogLines;

    /// <summary>Raised when a message starts playing (its ids).</summary>
    public event Action<string[]> MessageStarted;

    /// <summary>True while a message is playing or waiting.</summary>
    public bool Speaking => current != null || queue.Count > 0;

    readonly List<string[]> queue = new List<string[]>(8);
    readonly HashSet<string> warned = new HashSet<string>();
    string[] current;         // message being played (null = idle)
    int next;                 // index of the next id of the current message
    bool clipPlaying;
    float elapsed, clipLength, wait;

    /// <summary>
    /// Queues one message. The ids array is kept until the message has played, so don't reuse it.
    /// Unknown ids are skipped with one warning each.
    /// </summary>
    public void Say(params string[] ids)
    {
        if (ids == null || ids.Length == 0) return;
        while (queue.Count >= Mathf.Max(1, maxQueued))
        {
            if (LogLines) Debug.Log("[Radio] dropped (queue full): " + string.Join(" ", queue[0]));
            queue.RemoveAt(0);                    // oldest waiting message; the playing one is never cut off
        }
        queue.Add(ids);
    }

    /// <summary>Stops the current message and forgets the waiting ones.</summary>
    public void Clear()
    {
        queue.Clear();
        current = null;
        clipPlaying = false;
        wait = 0f;
        if (source != null) source.Stop();
    }

    void OnDisable() => Clear();

    void Update()
    {
        if (current == null && queue.Count == 0) return;      // idle: nothing to do, no allocations
        if (AudioListener.pause) return;                      // game paused: the source is paused too, wait with it

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);   // a hitch must not skip a clip

        if (clipPlaying)
        {
            // Done when its time is up and the source agrees (or, as a safety net, half a second later).
            elapsed += dt;
            if (elapsed < clipLength) return;
            if (source.isPlaying && elapsed < clipLength + 0.5f) return;
            clipPlaying = false;
            wait = next >= current.Length ? messageGap : gap;
            if (next >= current.Length) current = null;       // message finished
            return;
        }

        if (wait > 0f) { wait -= dt; return; }

        if (current == null)
        {
            // Start the next message with the beep.
            current = queue[0];
            queue.RemoveAt(0);
            next = 0;
            if (LogLines) Debug.Log("[Radio] " + string.Join(" ", current));
            MessageStarted?.Invoke(current);
            if (current == null) return;                      // a listener called Clear()
            if (bank == null) Warn("(bank)", "[Radio] RadioVoice has no VoiceBank");
            else if (bank.Beep != null) { Play(bank.Beep, beepVolume); return; }
        }

        // Next clip of the message; ids without a clip are skipped.
        while (next < current.Length)
        {
            string id = current[next++];
            var clip = bank != null ? bank.Get(id) : null;
            if (clip != null) { Play(clip, 1f); return; }
            if (bank != null) Warn(id, "[Radio] no voice clip for line id '" + id + "' (skipped)");
        }
        current = null;                                       // nothing (left) to play
        wait = messageGap;
    }

    void Play(AudioClip clip, float volume)
    {
        source.clip = clip;
        source.volume = volume;
        source.Play();
        clipPlaying = true;
        elapsed = 0f;
        clipLength = clip.length;
    }

    void Warn(string key, string message)
    {
        if (warned.Add(key)) Debug.LogWarning(message, this);
    }
}
