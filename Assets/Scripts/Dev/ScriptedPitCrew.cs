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
/// Crew tasks (doTasks): pulls sidepod debris into the bin and sets the called flap change during the stop; between
/// stops carries old wheels from the floor to the return bay and pushes the full cart there and back, with a scripted
/// hand (XRDirectInteractor) through the real grab / socket / floor-constraint path. doTasks false = ignores them.
/// Tyre allocation: the wheels it prepares come out of the allocation (TyreAllocation); a "used set" call is fitted
/// from the cart; while we're down to our last new slick set the cart (one used set) isn't emptied.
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

    /// <summary>Crew tasks on / off for crews made by Run / Attach.</summary>
    public static bool DefaultDoTasks = true;
    public bool doTasks = true;
    public int FlapsDone { get; private set; }
    public int DebrisPulled { get; private set; }
    public int WheelsCarried { get; private set; }
    public int CartTrips { get; private set; }
    CrewTasks tasks;
    UsedTyreBay bay;
    DebrisBin bin;
    UnityEngine.XR.Interaction.Toolkit.Interactors.XRDirectInteractor hand;
    bool clearing;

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
        crew.doTasks = DefaultDoTasks;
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
        crew.doTasks = DefaultDoTasks;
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
        tasks = FindFirstObjectByType<CrewTasks>();
        bay = FindFirstObjectByType<UsedTyreBay>();
        bin = FindFirstObjectByType<DebrisBin>();
        var handGo = new GameObject("CrewHand");
        handGo.transform.SetParent(transform, false);
        var sphere = handGo.AddComponent<SphereCollider>();
        sphere.isTrigger = true;
        sphere.radius = 0.03f;
        handGo.AddComponent<Rigidbody>().isKinematic = true;
        hand = handGo.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.XRDirectInteractor>();
    }

    // ---------------------------------------------------------------- crew tasks

    IEnumerator PullDebris(PitCarController car)
    {
        while (car.Debris != null && car.Debris.Count > 0)
        {
            yield return Step();
            var piece = car.Debris.Pieces[0];
            var g = piece.GetComponent<XRGrabInteractable>();
            hand.transform.position = piece.transform.position;
            manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)g);
            yield return null;
            hand.transform.position = bin.transform.position + Vector3.up * 0.18f;      // above the bin opening
            yield return null;
            yield return null;
            manager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)g);
            DebrisPulled++;
        }
    }

    IEnumerator SetFlap(PitCarController car)
    {
        var target = tasks.FlapTarget(car);
        var flap = CrewTasks.Flap(car);
        if (!target.HasValue || flap == null) yield break;
        var adjuster = flap.GetComponentInChildren<FlapAdjuster>();
        yield return Step();                                 // fetch the wrench, put it on
        int guard = 0;
        while (flap.Setting != target.Value && guard++ < 10)
        {
            yield return new WaitForSeconds(actionTime * 0.4f);
            adjuster.Twist(flap.Setting < target.Value ? -46f : 46f);   // clockwise from outside = plus
        }
        FlapsDone++;
    }

    // Between stops: old wheels on the floor go to the return bay by hand; a cart with wheels is pushed there and back.
    IEnumerator ClearBox()
    {
        if (clearing || bay == null) yield break;
        clearing = true;
        Say("clearing the box");
        yield return new WaitForSeconds(1f);
        foreach (var w in FindObjectsByType<WheelInfo>(FindObjectsSortMode.None))
        {
            if (w == null) continue;                         // taken away (bay, factory) while we carried another
            var g = w.GetComponent<XRGrabInteractable>();
            var p = w.transform.position;
            if (!w.used || g.isSelected || p.x < -7f || p.x > 7f || p.z < -4f || p.z > 3.2f) continue;
            hand.transform.position = p;
            manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)g);
            yield return Step();                             // carrying it over
            if (w == null) continue;
            hand.transform.position = bay.transform.position + Vector3.up * 0.3f;
            yield return null;
            yield return null;
            if (w != null && g.isSelected) manager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)g);
            WheelsCarried++;
            yield return new WaitForSeconds(0.5f);
        }
        if (cart.Count > 0 && !KeepUsedSet()) yield return PushCart();
        clearing = false;
        Say("idle");
    }

    IEnumerator PushCart()
    {
        var g = cart.GetComponent<XRGrabInteractable>();
        var attach = g.attachTransform;
        Vector3 offset = attach.position - cart.transform.position;
        Quaternion rot = attach.rotation;
        Vector3 c0 = cart.transform.position;
        // Out to the -X side first (clear of the debug panel), then into the garage in front of the bay.
        Vector3 c1 = c0 + new Vector3(-0.7f, 0f, 0f);
        Vector3 c2 = new Vector3(c1.x, c0.y, bay.transform.position.z);
        hand.transform.SetPositionAndRotation(attach.position, rot);
        manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)g);
        foreach (var c in new[] { c1, c2 }) yield return MoveHand(c + offset, rot, 1.5f);
        float until = Time.time + 6f;
        yield return new WaitUntil(() => cart.Count == 0 || Time.time > until);
        Debug.Log($"[Crew] cart at the bay: {(bay.CartAtBay ? "in reach" : "NOT in reach")}, left on it {cart.Count}, at {cart.transform.position:F2}");
        foreach (var c in new[] { c1, c0 }) yield return MoveHand(c + offset, rot, 1.5f);
        manager.SelectExit((IXRSelectInteractor)hand, (IXRSelectInteractable)g);
        CartTrips++;
    }

    IEnumerator MoveHand(Vector3 to, Quaternion rot, float seconds)
    {
        Vector3 from = hand.transform.position;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            hand.transform.SetPositionAndRotation(Vector3.Lerp(from, to, t / seconds), rot);
            yield return null;
        }
        hand.transform.SetPositionAndRotation(to, rot);
        yield return new WaitForSeconds(0.3f);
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
        float gap = Vector3.Distance(a.transform.position, b.transform.position);
        if (gap < MinCarGap && gap < 8f)
            Debug.Log($"[Crew] close cars: {gap:0.0} m, car 1 {a.State} at {a.transform.position:F1}, car 2 {b.State} at {b.transform.position:F1} t={Time.time:0.0}");
        MinCarGap = Mathf.Min(MinCarGap, gap);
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
        yield return new WaitUntil(() => !clearing);         // one crew: finish clearing the box first
        yield return null;                                   // let the director set the call for this car
        int index = 0;
        for (int i = 0; i < box.Cars.Count; i++) if (box.Cars[i] == car) index = i;
        var call = engineer != null ? engineer.Call(index) : null;
        TyreCompound target = call != null ? call.compound : FindFirstObjectByType<PitStrategy>().CalledCompound;
        bool fromCart = call != null && call.used;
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

        if (doTasks)
        {
            yield return PullDebris(car);
            yield return SetFlap(car);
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
            // Taken and fitted in the same frame (the rack would take it back). Used set: from the cart.
            var wheel = fromCart ? TakeFromCart(size, compound) : TakeFromRack(size, compound);
            if (wheel == null)
            {
                if (fetchTime > 0f) yield return new WaitForSeconds(fetchTime);
                var alloc = TyreAllocation.Instance;
                if (alloc == null || alloc.TryTake(compound, size))
                    wheel = WheelFactory.Instance.Create(size, compound, hub.attachTransform.position, hub.attachTransform.rotation);
                else
                {
                    wheel = TakeFromCart(size, null);               // out of new ones: any used wheel of that size
                    if (wheel == null)
                    {
                        Debug.LogWarning($"[Crew] no {compound} {size} wheel left anywhere: fitting one anyway");
                        wheel = WheelFactory.Instance.Create(size, compound, hub.attachTransform.position, hub.attachTransform.rotation);
                    }
                }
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
        if (doTasks && director != null && director.Sim != null && !director.Tuning.Level(director.Difficulty).autoClearUsed)
            StartCoroutine(ClearBox());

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

    // A wheel from the cart (this size; this compound if given), out of its socket.
    WheelInfo TakeFromCart(WheelInfo.WheelSize size, TyreCompound? compound)
    {
        foreach (var socket in cart.GetComponentsInChildren<XRSocketInteractor>())
        {
            if (!socket.hasSelection) continue;
            var info = socket.interactablesSelected[0].transform.GetComponent<WheelInfo>();
            if (info == null || info.size != size || (compound.HasValue && info.compound != compound.Value)) continue;
            manager.SelectExit(socket, socket.interactablesSelected[0]);
            return info;
        }
        return null;
    }

    // Down to the last new slick set: keep the used set on the cart (the engineer may want it).
    bool KeepUsedSet()
    {
        var sim = director != null ? director.Sim : null;
        if (sim == null || sim.OurTyres.unlimited) return false;
        int sets = 0;
        for (int k = 0; k < 3; k++) sets += sim.OurTyres.NewSets((TyreCompound)k);
        return sets <= 1;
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
        else
        {
            // On the floor at the -X end of the box, clear of the cart and the car (moving the Rigidbody too, or the
            // hub socket would grab it straight back).
            var p = new Vector3(-6.4f + (float)rng.NextDouble(), 0.45f, -1.6f + 1.2f * (float)rng.NextDouble());
            var rb = item.GetComponent<Rigidbody>();
            if (rb != null) { rb.position = p; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            item.position = p;
        }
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
        if (call.used) return;                               // a used set comes from the cart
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
            if (TyreAllocation.Instance != null && !TyreAllocation.Instance.TryTake(compound, size)) continue;   // from the wall
            var wheel = WheelFactory.Instance.Create(size, compound, socket.attachTransform.position, socket.attachTransform.rotation);
            manager.SelectEnter((IXRSelectInteractor)socket, (IXRSelectInteractable)wheel.GetComponent<XRGrabInteractable>());
        }
    }
}
#endif
