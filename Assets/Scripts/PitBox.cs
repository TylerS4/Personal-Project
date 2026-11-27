using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// Our pit box, shared by our two cars. Says which car has the box right now (Active): the release light, release
/// button, wheel gun, stop timer and sounds all follow it. Also runs the double-stack queue: an arriving car holds
/// at the queue point on the fast lane while the other car is stopped, ahead of it, or still pulling out.
/// Arrived / Departed are raised for whichever car it was.
/// </summary>
// After the jack levers, before the cars move.
[DefaultExecutionOrder(XRInteractionUpdateOrder.k_InteractionManager - 15)]
public class PitBox : MonoBehaviour
{
    [SerializeField] PitCarController[] cars;          // car 1, car 2
    [SerializeField] float clearDistance = 9f;         // m a leaving car must be past the Stop point before the next comes in
    [SerializeField] float followGap = 10f;            // m (centres) a car keeps behind the other one in the pit lane

    public IReadOnlyList<PitCarController> Cars => cars;

    /// <summary>The car that has the box: stopped in it, else driving into it, else the last one that had it.</summary>
    public PitCarController Active { get; private set; }

    public event Action<PitCarController> Arrived;
    public event Action<PitCarController> Departed;

    /// <summary>One of our cars is standing in the box or waiting in the queue (the race slows down for this).</summary>
    public bool CrewBusy
    {
        get
        {
            foreach (var c in cars)
                if (c.State == PitCarController.CarState.Stopped || c.IsQueued) return true;
            return false;
        }
    }

    public PitCarController Car(int number)
    {
        foreach (var c in cars) if (c.CarNumber == number) return c;
        return null;
    }

    void Awake()
    {
        Active = cars[0];
        foreach (var c in cars)
        {
            var car = c;
            c.OnArrived.AddListener(() => { Active = car; Arrived?.Invoke(car); });
            c.OnDeparted.AddListener(() => Departed?.Invoke(car));
            if (c.State == PitCarController.CarState.Stopped) Active = c;
        }
    }

    void Update()
    {
        PitCarController stopped = null, arriving = null;
        foreach (var c in cars)
        {
            if (c.State == PitCarController.CarState.Arriving) { c.HoldAtQueue = Blocked(c); c.FollowLimit = Follow(c); }
            if (c.State == PitCarController.CarState.Stopped) stopped = c;
            else if (c.State == PitCarController.CarState.Arriving && !c.HoldAtQueue &&
                     (arriving == null || c.PathDistance > arriving.PathDistance)) arriving = c;
        }
        if (stopped != null) Active = stopped;
        else if (arriving != null) Active = arriving;
    }

    // Both arriving (they came in together): the one behind stays followGap behind the one ahead (same tie-break).
    float Follow(PitCarController car)
    {
        float limit = float.MaxValue;
        foreach (var o in cars)
        {
            if (o == car || o.State != PitCarController.CarState.Arriving) continue;
            bool ahead = o.PathDistance > car.PathDistance + 0.001f ||
                         (Mathf.Abs(o.PathDistance - car.PathDistance) <= 0.001f && o.CarNumber < car.CarNumber);
            if (ahead) limit = Mathf.Min(limit, o.PathDistance - followGap);
        }
        return limit;
    }

    // Is another car in this one's way into the box?
    bool Blocked(PitCarController car)
    {
        foreach (var o in cars)
        {
            if (o == car) continue;
            switch (o.State)
            {
                case PitCarController.CarState.Stopped: return true;
                // Ahead of it; or level with it (both turned in on the same tick) and the lower car number goes first,
                // otherwise neither would wait and both would drive into the box.
                case PitCarController.CarState.Arriving:
                    if (o.PathDistance > car.PathDistance + 0.001f ||
                        (Mathf.Abs(o.PathDistance - car.PathDistance) <= 0.001f && o.CarNumber < car.CarNumber)) return true;
                    break;
                case PitCarController.CarState.Leaving: if (o.DistancePastStop < clearDistance) return true; break;
            }
        }
        return false;
    }
}
