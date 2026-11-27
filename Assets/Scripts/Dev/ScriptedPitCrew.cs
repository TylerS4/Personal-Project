#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Editor-only test tool: a scripted pit crew that does our stops through the existing mechanics (jack sockets and
/// levers, wheel corners, hub / rack / cart sockets, front wing mount and stand, the release button), one action
/// every `actionTime` seconds. Used for automated full races (balance tests), not part of the game.
/// Profiles: Fast (clean, tyres ready), Typical, Sloppy (slow, tyres not ready, sometimes a wrong tyre or an early
/// release press), WrongInRain (like Typical but fits slicks when rain tyres are called).
/// Safety car offers: answered on the pit console by ScPolicy (Recommend = what the engineer would do, BoxBoth, BoxOne
/// = car 1 only, StayOut, Late = presses both just after the window closed).
/// </summary>
public class ScriptedPitCrew : MonoBehaviour
{
    public enum Profile { Fast, Typical, Sloppy, WrongInRain }
    public enum ScPolicy { Recommend, BoxBoth, BoxOne, StayOut, Late }

    /// <summary>Safety car policy for crews made by Run / Attach.</summary>
    public static ScPolicy DefaultScPolicy = ScPolicy.Recommend;
    public ScPolicy scPolicy = ScPolicy.Recommend;
    public float scPressDelay = 2f;            // s (game time) after the offer opens before the button press
    public int ScPresses { get; private set; }
    public int ScBoxed { get; private set; }

    public Profile profile = Profile.Typical;
    public float actionTime = 1.5f;            // s per action (about 25 actions in a four-tyre stop)
    public float fetchTime = 0f;               // extra s per wheel that wasn't ready on the rack
    public float wrongTyreChance = 0f;         // per stop: one corner gets the wrong compound
    public float earlyReleaseChance = 0f;      // per stop: release pressed before the jacks are out
    public bool slicksInRain;                  // fits Mediums when Inters / Wets are called
    public int seed = 1;

    public int StopsDone { get; private set; }
    public string Phase { get; private set; } = "idle";   // what the crew is doing (for debugging a stuck stop)
    public static bool LogPhases;
    void Say(string phase) { Phase = phase; if (LogPhases) Debug.Log($"[Crew] {phase} t={Time.time:0.0}"); }

    PitBox box;
    Engineer engineer;
    RaceDirector director;
    ReleaseButton releaseButton;
    UsedTireCart cart;
    WingStand wingStand;
    XRInteractionManager manager;
    JackLever frontJack, rearJack;
    XRSocketInteractor frontSocket, rearSocket;
    Vector3 frontHome, rearHome;
    Quaternion frontHomeRot, rearHomeRot;
    System.Random rng;
    bool working;

    /// <summary>Start a full race with a scripted crew (Play mode). Logs "[CrewTest] RESULT ..." at the finish.</summary>
    public static ScriptedPitCrew Run(Profile p, bool shortRace, int raceSeed, float timeScale, int scenario = -1)
    {
        var director = FindFirstObjectByType<RaceDirector>();
        var box = FindFirstObjectByType<PitBox>();
        var timer = FindFirstObjectByType<PitStopTimer>();
        var engineer = FindFirstObjectByType<Engineer>();
        foreach (var old in FindObjectsByType<ScriptedPitCrew>(FindObjectsSortMode.None)) Destroy(old.gameObject);
        director.EndRace();
        foreach (var car in box.Cars) car.SendAway();
        timer.ClearResults();
        foreach (var socket in GameObject.Find("TireRack").GetComponentsInChildren<XRSocketInteractor>())
            if (socket.hasSelection)
            {
                var w = socket.interactablesSelected[0];
                socket.interactionManager.SelectExit(socket, w);
                Destroy(w.transform.gameObject);
            }
        FindFirstObjectByType<UsedTireCart>().EmptyCart();
        WheelFactory.Instance.ClearLoose();

        var crew = new GameObject("ScriptedPitCrew").AddComponent<ScriptedPitCrew>();
        crew.Configure(p, raceSeed * 31 + 7);
        crew.scPolicy = DefaultScPolicy;
        director.AutoCrew = false;
        director.ForceScenario = scenario;
        director.PrepareRace(shortRace, raceSeed);
        engineer.Called += crew.Prepare;
        float started = Time.time;
        System.Action done = null;
        done = () =>
        {
            director.RaceFinished -= done;
            engineer.Called -= crew.Prepare;
            var sim = director.Sim;
            var a = sim.cars[0]; var b = sim.cars[1];
            Debug.Log($"[CrewTest] RESULT {p} {(shortRace ? "short" : "normal")} seed {raceSeed} weather {sim.weather.Scenario}: " +
                      $"car1 P{a.position} ({a.stops} stops) car2 P{b.position} ({b.stops} stops) points {sim.Points(a) + sim.Points(b)} " +
                      $"| real stops {director.StopCount}, in the box {director.TotalStopTime:0} s, best {director.BestStop:0.0} s, " +
                      $"mistakes {director.MistakeCount} | pit visits {a.pitTime + b.pitTime:0} race-s (last {a.lastPitTime:0}/{b.lastPitTime:0}) | session {Time.time - started:0} s" +
                      (crew.MinCarGap < 1000f ? $" | both cars on the lane: min gap {crew.MinCarGap:0.0} m, queued {crew.SawQueue}" : ""));
            Time.timeScale = 1f;
        };
        director.RaceFinished += done;
        director.StartRace();
        Time.timeScale = timeScale;
        return crew;
    }

    /// <summary>Several races one after the other. spec = "Fast,short,1,0;Sloppy,normal,2,-1" (profile, length, seed,
    /// weather scenario). Each logs its own "[CrewTest] RESULT"; "[CrewTest] BATCH DONE" at the end.</summary>
    public static void RunBatch(string spec, float timeScale)
    {
        var runs = new Queue<string>(spec.Split(';'));
        var director = FindFirstObjectByType<RaceDirector>();
        System.Action next = null;
        next = () =>
        {
            director.RaceFinished -= next;
            if (runs.Count == 0) { Debug.Log("[CrewTest] BATCH DONE"); Time.timeScale = 1f; return; }
            var f = runs.Dequeue().Split(',');
            director.RaceFinished += next;     // added before Run's own handler is, so it runs first: start the next one a frame later
            director.StartCoroutine(StartNext((Profile)System.Enum.Parse(typeof(Profile), f[0].Trim()), f[1].Trim() == "short",
                                              int.Parse(f[2]), timeScale, int.Parse(f[3])));
        };
        next();
    }

    static IEnumerator StartNext(Profile p, bool shortRace, int seed, float timeScale, int scenario)
    {
        yield return new WaitForSecondsRealtime(1.5f);
        Run(p, shortRace, seed, timeScale, scenario);
    }

    /// <summary>Add a crew to whatever race the game flow runs next (it prepares tyres on each call and does the stops).</summary>
    public static ScriptedPitCrew Attach(Profile p, int crewSeed)
    {
        foreach (var old in FindObjectsByType<ScriptedPitCrew>(FindObjectsSortMode.None)) Destroy(old.gameObject);
        var crew = new GameObject("ScriptedPitCrew").AddComponent<ScriptedPitCrew>();
        crew.Configure(p, crewSeed);
        crew.scPolicy = DefaultScPolicy;
        FindFirstObjectByType<Engineer>().Called += crew.Prepare;
        return crew;
    }

    public void Configure(Profile p, int crewSeed)
    {
        profile = p;
        seed = crewSeed;
        switch (p)
        {
            case Profile.Fast:        actionTime = 1.0f; fetchTime = 0f; wrongTyreChance = 0f; earlyReleaseChance = 0f; break;
            case Profile.Typical:     actionTime = 1.5f; fetchTime = 0f; wrongTyreChance = 0f; earlyReleaseChance = 0f; break;
            case Profile.Sloppy:      actionTime = 2.1f; fetchTime = 2.5f; wrongTyreChance = 0.5f; earlyReleaseChance = 0.4f; break;
            case Profile.WrongInRain: actionTime = 1.5f; fetchTime = 0f; wrongTyreChance = 0f; earlyReleaseChance = 0f; slicksInRain = true; break;
        }
    }

    void Start()
    {
        rng = new System.Random(seed);
        box = FindFirstObjectByType<PitBox>();
        engineer = FindFirstObjectByType<Engineer>();
        director = FindFirstObjectByType<RaceDirector>();
        releaseButton = FindFirstObjectByType<ReleaseButton>();
        cart = FindFirstObjectByType<UsedTireCart>();
        wingStand = FindFirstObjectByType<WingStand>();
        manager = FindFirstObjectByType<XRInteractionManager>();
        frontJack = GameObject.Find("FrontJack").GetComponent<JackLever>();
        rearJack = GameObject.Find("RearJack").GetComponent<JackLever>();
        frontSocket = GameObject.Find("JackSocket_Front").GetComponent<XRSocketInteractor>();
        rearSocket = GameObject.Find("JackSocket_Rear").GetComponent<XRSocketInteractor>();
        frontHome = frontJack.transform.position; frontHomeRot = frontJack.transform.rotation;
        rearHome = rearJack.transform.position; rearHomeRot = rearJack.transform.rotation;
        box.Arrived += OnArrived;
        engineer.OfferOpened += OnOffer;
    }

    void OnOffer(int car) => StartCoroutine(AnswerOffer(car));

    // The pit console by policy, scPressDelay (game time) after the offer opens.
    IEnumerator AnswerOffer(int car)
    {
        bool want = scPolicy == ScPolicy.BoxBoth || scPolicy == ScPolicy.Late || (scPolicy == ScPolicy.BoxOne && car == 0) ||
                    (scPolicy == ScPolicy.Recommend && engineer.Brain != null && engineer.Brain.Recommend(car));
        Say($"safety car offer car {car + 1}: {(want ? "box" : "stay out")} ({scPolicy})");
        if (!want) yield break;
        if (scPolicy == ScPolicy.Late)
        {
            yield return new WaitUntil(() => engineer.Offer(car) == null || !engineer.Offer(car).Open);
            yield return new WaitForSecondsRealtime(0.5f);
        }
        else yield return new WaitForSeconds(scPressDelay);
        var console = FindFirstObjectByType<PitConsole>();
        ScPresses++;
        if (console != null && console.Press(car)) ScBoxed++;
    }

    /// <summary>Closest the two cars' centres came to each other while both were on the lane (double-stack check).</summary>
    public float MinCarGap { get; private set; } = float.MaxValue;
    public bool SawQueue { get; private set; }

    void Update()
    {
        if (box == null || box.Cars.Count < 2) return;
        var a = box.Cars[0]; var b = box.Cars[1];
        if (a.State == PitCarController.CarState.Away || b.State == PitCarController.CarState.Away) return;
        MinCarGap = Mathf.Min(MinCarGap, Vector3.Distance(a.transform.position, b.transform.position));
        if ((a.IsQueued || b.IsQueued) && !SawQueue) { SawQueue = true; Debug.Log($"[Crew] QUEUE: car {(a.IsQueued ? 1 : 2)} is waiting behind the other t={Time.time:0.0}"); }
    }

    void OnDestroy()
    {
        if (box != null) box.Arrived -= OnArrived;
        if (engineer != null) { engineer.Called -= Prepare; engineer.OfferOpened -= OnOffer; }
    }

    void OnArrived(PitCarController car)
    {
        if (!working) StartCoroutine(DoStop(car));
    }

    WaitForSeconds Step() => new WaitForSeconds(actionTime);

    IEnumerator DoStop(PitCarController car)
    {
        working = true;
        yield return null;                                   // let the director set the call for this car
        int index = 0;
        for (int i = 0; i < box.Cars.Count; i++) if (box.Cars[i] == car) index = i;
        var call = engineer != null ? engineer.Call(index) : null;
        TyreCompound target = call != null ? call.compound : FindFirstObjectByType<PitStrategy>().CalledCompound;
        if (slicksInRain && target.IsGrooved()) target = TyreCompound.Medium;
        int wrongCorner = rng.NextDouble() < wrongTyreChance ? rng.Next(0, 4) : -1;
        bool early = rng.NextDouble() < earlyReleaseChance;

        Say($"car {car.CarNumber}: jacks in, target {target}");
        // Jacks in and up.
        yield return Step(); Seat(frontSocket, frontJack);
        yield return Step(); Seat(rearSocket, rearJack);
        yield return Step(); frontJack.Lift();
        yield return Step(); rearJack.Lift();
        Say("waiting for the car to be lifted");
        yield return new WaitUntil(() => car.IsLifted);
        Say("lifted");

        // Front wing first while the nose is up.
        var mount = car.FrontWing;
        if (mount.HasDamagedWing)
        {
            var mountSocket = mount.GetComponent<XRSocketInteractor>();
            yield return Step();
            var old = mountSocket.interactablesSelected[0];
            manager.SelectExit(mountSocket, old);
            Park(old.transform, wingStand.BottomSocket);
            yield return Step();
            if (!wingStand.TopSocket.hasSelection) wingStand.FillSpare();
            var spare = wingStand.TopSocket.interactablesSelected[0];
            manager.SelectExit(wingStand.TopSocket, spare);
            spare.transform.SetPositionAndRotation(mountSocket.attachTransform.position, mountSocket.attachTransform.rotation);
            manager.SelectEnter((IXRSelectInteractor)mountSocket, spare);
        }

        // Four corners: loosen, off, new one on, tighten.
        for (int k = 0; k < car.Corners.Count; k++)
        {
            var corner = car.Corners[k];
            var hub = corner.GetComponent<XRSocketInteractor>();
            var size = k < 2 ? WheelInfo.WheelSize.Front : WheelInfo.WheelSize.Rear;
            var compound = k == wrongCorner ? (target == TyreCompound.Soft ? TyreCompound.Medium : TyreCompound.Soft) : target;

            Say($"corner {corner.CornerName}");
            yield return Step(); corner.GunToggle();
            yield return Step();
            var oldWheel = hub.interactablesSelected[0];
            manager.SelectExit(hub, oldWheel);
            Park(oldWheel.transform, FreeCartSlot());

            // The hub socket needs its recycle delay (1 s) after the old wheel before it holds a new one.
            yield return new WaitForSeconds(Mathf.Max(actionTime, 1.1f));
            var wheel = TakeFromRack(size, compound);       // taken and fitted in the same frame (the rack would take it back)
            if (wheel == null)
            {
                if (fetchTime > 0f) yield return new WaitForSeconds(fetchTime);
                wheel = WheelFactory.Instance.Create(size, compound, hub.attachTransform.position, hub.attachTransform.rotation);
            }
            wheel.transform.SetPositionAndRotation(hub.attachTransform.position, hub.attachTransform.rotation);
            manager.SelectEnter((IXRSelectInteractor)hub, (IXRSelectInteractable)wheel.GetComponent<XRGrabInteractable>());
            yield return Step(); corner.GunToggle();
            if (corner.State != WheelCorner.CornerState.Tight) Debug.LogWarning($"[Crew] {corner.CornerName} is {corner.State} after fitting");
        }

        if (early) { yield return Step(); releaseButton.Press(); }      // jacks still in: UNSAFE

        Say("jacks down");
        // Jacks down and out, back to where they were parked.
        yield return Step(); frontJack.Lower();
        yield return Step(); rearJack.Lower();
        yield return new WaitUntil(() => !frontJack.IsLifted && !rearJack.IsLifted && frontJack.Fraction < 0.05f && rearJack.Fraction < 0.05f);
        Say("jacks out");
        yield return Step(); Unseat(frontSocket, frontJack, frontHome, frontHomeRot);
        yield return Step(); Unseat(rearSocket, rearJack, rearHome, rearHomeRot);
        Say("waiting for the jacks to be out");
        yield return new WaitUntil(() => !frontJack.InSocket && !rearJack.InSocket);
        yield return new WaitForSeconds(0.5f);
        // The sockets were switched off to let go (see Unseat); the car is still parked, so they go back on.
        frontSocket.socketActive = rearSocket.socketActive = car.State == PitCarController.CarState.Stopped;
        Say($"release (jacks at {frontJack.transform.position:F2} / {rearJack.transform.position:F2})");

        yield return Step();
        releaseButton.Press();
        if (car.State == PitCarController.CarState.Stopped)
        {
            car.IsSafeToRelease(out var why);
            Debug.LogWarning($"[Crew] Release refused: {why}");
        }
        StopsDone++;
        working = false;
        Say("idle");

        // The other car may have arrived in the meantime (double-stack: it pulls in as soon as this one is 9 m out,
        // often while the jacks are still being put away): its OnArrived was ignored while working, so start it now.
        foreach (var other in box.Cars)
            if (other != car && other.State == PitCarController.CarState.Stopped) { StartCoroutine(DoStop(other)); break; }
    }

    // A rack wheel of the right size and compound, taken out of its socket; null if there is none.
    WheelInfo TakeFromRack(WheelInfo.WheelSize size, TyreCompound compound)
    {
        var rack = GameObject.Find("TireRack");
        foreach (var socket in rack.GetComponentsInChildren<XRSocketInteractor>())
        {
            if (!socket.hasSelection) continue;
            var info = socket.interactablesSelected[0].transform.GetComponent<WheelInfo>();
            if (info == null || info.size != size || info.compound != compound) continue;
            manager.SelectExit(socket, socket.interactablesSelected[0]);
            return info;
        }
        return null;
    }

    XRSocketInteractor FreeCartSlot()
    {
        foreach (var socket in cart.GetComponentsInChildren<XRSocketInteractor>())
            if (!socket.hasSelection) return socket;
        return null;
    }

    // Put something into a socket, or on the floor beside the cart when there is no free one.
    void Park(Transform item, XRSocketInteractor socket)
    {
        if (socket != null && !socket.hasSelection)
        {
            item.SetPositionAndRotation(socket.attachTransform.position, socket.attachTransform.rotation);
            manager.SelectEnter((IXRSelectInteractor)socket, item.GetComponent<IXRSelectInteractable>());
        }
        else item.position = new Vector3(-5f + (float)rng.NextDouble(), 0.5f, -2.2f - (float)rng.NextDouble());
    }

    void Seat(XRSocketInteractor socket, JackLever jack)
    {
        var grab = jack.GetComponent<XRGrabInteractable>();
        manager.SelectEnter((IXRSelectInteractor)socket, (IXRSelectInteractable)grab);
    }

    void Unseat(XRSocketInteractor socket, JackLever jack, Vector3 home, Quaternion homeRot)
    {
        // Switching the socket off makes it let go and stops it from taking the jack straight back while it is
        // still inside the trigger (a hand pulling the jack out doesn't have that problem: it keeps holding it).
        var grab = jack.GetComponent<XRGrabInteractable>();
        socket.socketActive = false;
        if (socket.hasSelection) manager.SelectExit(socket, (IXRSelectInteractable)grab);
        var rb = jack.GetComponent<Rigidbody>();
        jack.transform.SetPositionAndRotation(home, homeRot);
        rb.position = home; rb.rotation = homeRot;
    }

    /// <summary>Tyres ready before the car comes (a crew that prepares): the called compound goes on free rack slots.</summary>
    public void Prepare(EngineerCall call)
    {
        if (fetchTime > 0f) return;                          // the sloppy crew doesn't prepare
        var compound = call.compound;
        if (slicksInRain && compound.IsGrooved()) compound = TyreCompound.Medium;
        var rack = GameObject.Find("TireRack");
        int fronts = 2, rears = 2;
        foreach (var socket in rack.GetComponentsInChildren<XRSocketInteractor>())
        {
            if (socket.hasSelection) continue;
            var filter = socket.GetComponent<WheelSocketFilter>();
            bool front = socket.name.EndsWith("_0") || socket.name.EndsWith("_1");
            if (front ? fronts-- <= 0 : rears-- <= 0) continue;
            var size = front ? WheelInfo.WheelSize.Front : WheelInfo.WheelSize.Rear;
            var wheel = WheelFactory.Instance.Create(size, compound, socket.attachTransform.position, socket.attachTransform.rotation);
            manager.SelectEnter((IXRSelectInteractor)socket, (IXRSelectInteractable)wheel.GetComponent<XRGrabInteractable>());
        }
    }
}
#endif
