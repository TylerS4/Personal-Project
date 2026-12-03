using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The pit lane and main straight come alive from the race sim (visual only: nothing here feeds back into the sim).
/// - Main straight: when a sim car crosses the line (not in the pit lane), a pooled F1_Car_LOD in its team colour (ours
///   blue with the car number) runs down the straight along +X at ~80 m/s (slower on a wet track, from the sim pace).
///   Cars close together in the sim pass close together, never closer than minSpacing. Engine pass-by on some cars:
///   audibleAtOnce at a time, at least voiceInterval s apart, at passVolume.
/// - Neighbour stops: when an AI car enters the sim's pit lane, a pooled LOD car comes down the fast lane, turns into its
///   team's box, stops until the sim's stop is over (at least minStopReal, with gun "brrap"s, jack clunks and the box
///   light bar flashing), waits for a gap in the fast lane and leaves.
/// Lane rules (simple and safe): AI cars only use the pit lane while neither of our cars is pitting or about to
/// (entry within busyWindow real seconds); stops that fall in that window are not shown (the sim still has them;
/// counted in SkippedStops). Fast-lane cars keep >= minGap behind the car ahead; an S-curve into or out of a box is
/// taken only when no other car is in an S-curve over the same stretch, and a car leaves its box only when the fast lane
/// around its merge point is clear. A car whose box is still busy (team double-stack) waits at its turn-in.
/// Safety car: when the first car of the train crosses the line, the SafetyCar model (light bar flashing) comes down the
/// straight just ahead of it; every car runs at the safety car's speed meanwhile.
/// Pooled, no per-frame allocations.
/// </summary>
public class PitLaneTraffic : MonoBehaviour
{
    [Header("Systems")]
    [SerializeField] RaceDirector director;
    [SerializeField] PitBox box;

    [Header("Cars (pooled F1_Car_LOD instances, inactive)")]
    [SerializeField] Transform[] straightPool;
    [SerializeField] Transform[] lanePool;
    [SerializeField] Material[] teamMaterials;          // F1_Team_<colour>, by RaceTuning team index
    [SerializeField] AudioClip engineLoop;
    [SerializeField] Transform safetyCar;              // SafetyCar model (inactive)
    [SerializeField] Renderer safetyLightBar;          // its LightBar child
    [SerializeField] float safetyCarLead = 22f;        // m it runs ahead of the train leader

    [Header("Neighbour boxes (RaceTuning teams 1..4)")]
    [SerializeField] float[] boxX = { -24f, -12f, 12f, 24f };
    [SerializeField] Renderer[] boxLights;
    [SerializeField] AudioSource[] boxAudio;
    [SerializeField] Material lightOff, lightOn;
    [SerializeField] AudioClip gunBrrap, jackClunk;

    [Header("Main straight")]
    [SerializeField] float straightZ = 17f;            // middle of the track (z 10..24)
    [SerializeField] float straightSpeed = 80f;        // m/s at dry race pace
    [SerializeField] float spawnX = -84f, despawnX = 84f;
    [SerializeField] float minSpacing = 9f;            // m between consecutive cars at the spawn point
    [SerializeField] int audibleAtOnce = 1;            // was maxVoices 4: the pass-bys were too frequent (2026-12-02 playtest)
    [SerializeField] float voiceInterval = 8f;         // s: at least this long between two audible pass-bys
    [SerializeField] float passVolume = 0.7f;          // x the engine source's own volume

    [Header("Pit lane")]
    [SerializeField] float laneZ = 6f, entryX = -76f, exitX = 76f;
    [SerializeField] float cruise = 22f, brakingDistance = 15f, accelerationDistance = 15f;
    [SerializeField] float curveLength = 12f;          // x length of the S-curves into / out of a box
    [SerializeField] float minGap = 12f;               // m behind the car ahead on the fast lane
    [SerializeField] float minStopReal = 3.2f;         // s: long enough for four brraps
    [SerializeField] float busyWindow = 20f;           // real s before one of our pit entries: no new AI lane cars

    public int Passes { get; private set; }
    public int ShownStops { get; private set; }
    public int SkippedStops { get; private set; }
    public float MinLaneGap { get; private set; } = float.MaxValue;   // closest approach between two lane users (m)

    // ---------------------------------------------------------------- state

    class StraightCar
    {
        public Transform t; public AudioSource audio; public TMPro.TextMeshPro number;
        public float speed; public bool active;
    }

    enum LaneState { Off, In, Holding, Stopped, Out }

    class LaneCar
    {
        public Transform t; public TMPro.TextMeshPro number;
        public RaceCar sim; public int boxIndex;
        public readonly List<Vector3> points = new List<Vector3>(200);
        public readonly List<Vector3> dirs = new List<Vector3>(200);
        public readonly List<float> dist = new List<float>(200);
        public float s, speed, turnInDistance, stopDistance, mergeDistance, total, stoppedFor;
        public int sfxDone;
        public LaneState state;
        public Vector3 Position => t.position;
        public bool InCurve => s > turnInDistance && s < mergeDistance && state != LaneState.Stopped;
    }

    StraightCar[] straight;
    LaneCar[] lane;
    readonly Queue<int> pendingPasses = new Queue<int>(32);
    readonly bool[] wasInPit = new bool[16];
    static readonly float[] StopSfxTimes = { 0.15f, 0.7f, 1.3f, 1.9f, 2.5f, 3.0f };   // s after stopping: clunk, 4 brraps, clunk
    RaceSim sim;
    Material[][] teamMats;                               // per team: the LOD car's material array with that team colour
    int bodySlot = -1;
    Transform lastSpawned;
    float blink;
    float scSpeed, scBlink;
    int scLastLap = -1;
    bool scActive;
    const int SafetyCarId = -1;
    float lastVoice = -100f;

    /// <summary>Pass-bys that made sound (tests; Passes counts all of them).</summary>
    public int AudiblePasses { get; private set; }

    void Awake()
    {
        straight = new StraightCar[straightPool.Length];
        for (int i = 0; i < straightPool.Length; i++)
            straight[i] = new StraightCar { t = straightPool[i], audio = straightPool[i].GetComponent<AudioSource>(),
                                            number = straightPool[i].GetComponentInChildren<TMPro.TextMeshPro>(true) };
        foreach (var c in straight) if (c.audio != null) c.audio.volume *= passVolume;
        lane =new LaneCar[lanePool.Length];
        for (int i = 0; i < lanePool.Length; i++)
            lane[i] = new LaneCar { t = lanePool[i], number = lanePool[i].GetComponentInChildren<TMPro.TextMeshPro>(true) };

        // One material array per team (body slot = the one whose name starts with F1_Team), shared by every car.
        var mats = straightPool[0].GetComponent<Renderer>().sharedMaterials;
        for (int k = 0; k < mats.Length; k++) if (mats[k] != null && mats[k].name.StartsWith("F1_Team")) bodySlot = k;
        teamMats = new Material[teamMaterials.Length][];
        for (int team = 0; team < teamMaterials.Length; team++)
        {
            teamMats[team] = (Material[])mats.Clone();
            if (bodySlot >= 0) teamMats[team][bodySlot] = teamMaterials[team];
        }
        foreach (var c in straight) c.t.gameObject.SetActive(false);
        foreach (var c in lane) c.t.gameObject.SetActive(false);
        if (safetyCar != null) safetyCar.gameObject.SetActive(false);
    }

    void OnEnable()
    {
        director.RaceStarted += Hook;
        director.RaceCleared += Clear;
    }

    void OnDisable()
    {
        director.RaceStarted -= Hook;
        director.RaceCleared -= Clear;
        Unhook();
    }

    void Hook()
    {
        Unhook();
        Clear();
        sim = director.Sim;
        if (sim == null) return;
        sim.LapCompleted += OnLap;
        for (int i = 0; i < wasInPit.Length; i++) wasInPit[i] = false;
        Passes = ShownStops = SkippedStops = 0;
        MinLaneGap = float.MaxValue;
    }

    void Unhook()
    {
        if (sim != null) sim.LapCompleted -= OnLap;
        sim = null;
    }

    void Clear()
    {
        pendingPasses.Clear();
        pendingStops.Clear();
        foreach (var c in straight) { c.active = false; c.t.gameObject.SetActive(false); }
        foreach (var c in lane) { c.state = LaneState.Off; c.t.gameObject.SetActive(false); }
        if (boxLights != null) foreach (var l in boxLights) if (l != null) l.sharedMaterial = lightOff;
        lastSpawned = null;
        scActive = false;
        scLastLap = -1;
        if (safetyCar != null) safetyCar.gameObject.SetActive(false);
    }

    void OnLap(RaceCar c)
    {
        if (c.InPit || pendingPasses.Count >= 30) return;
        // The first car of the train behind the safety car: the safety car comes past first.
        if (safetyCar != null && sim.SafetyCarOnTrack && c.lapsDone > scLastLap && IsTrainLeader(c))
        {
            scLastLap = c.lapsDone;
            pendingPasses.Enqueue(SafetyCarId);
        }
        pendingPasses.Enqueue(c.index);
    }

    bool IsTrainLeader(RaceCar c)
    {
        foreach (int i in sim.order)
        {
            var o = sim.cars[i];
            if (o.InPit || o.finished) continue;
            return o == c;
        }
        return false;
    }

    // ---------------------------------------------------------------- update

    void Update()
    {
        if (sim == null) return;
        float dt = Time.deltaTime;
        UpdateStraight(dt);
        WatchPitEntries();
        UpdateLane(dt);
        TrackGaps();
    }

    void UpdateStraight(float dt)
    {
        // Spawn the next waiting car once the previous one is minSpacing down the straight (safetyCarLead behind the SC).
        float spacing = lastSpawned != null && lastSpawned == safetyCar ? safetyCarLead : minSpacing;
        if (pendingPasses.Count > 0 && (lastSpawned == null || !lastSpawned.gameObject.activeSelf || lastSpawned.position.x - spawnX >= spacing))
        {
            if (pendingPasses.Peek() == SafetyCarId)
            {
                pendingPasses.Dequeue();
                if (!scActive) SpawnSafetyCar();
            }
            else
            {
                var free = FreeStraight();
                if (free != null) Spawn(free, sim.cars[pendingPasses.Dequeue()]);
            }
        }
        UpdateSafetyCar(dt);
        int voices = 0;
        foreach (var c in straight)
        {
            if (!c.active) continue;
            var p = c.t.position;
            p.x += c.speed * dt;
            c.t.position = p;
            if (c.audio != null && c.audio.isPlaying) voices++;
            if (p.x > despawnX) { c.active = false; c.t.gameObject.SetActive(false); }
        }
        // Audio: only some cars make sound, at most audibleAtOnce at once and one new one every voiceInterval seconds;
        // a car is picked while it's still before the middle of the straight, so the whole pass is heard.
        foreach (var c in straight)
            if (c.active && c.audio != null && !c.audio.isPlaying && voices < audibleAtOnce && c.t.position.x < 0f &&
                Time.time - lastVoice >= voiceInterval)
            {
                c.audio.Play();
                voices++;
                lastVoice = Time.time;
                AudiblePasses++;
            }
    }

    StraightCar FreeStraight()
    {
        foreach (var c in straight) if (!c.active) return c;
        return null;
    }

    // Speed down the straight at the safety car's pace (every car behind it goes no faster).
    float SafetyCarSpeed => straightSpeed * Mathf.Clamp(1f / sim.tuning.scLapFactor, 0.4f, 1f);

    void SpawnSafetyCar()
    {
        scSpeed = SafetyCarSpeed;
        safetyCar.SetPositionAndRotation(new Vector3(spawnX, 0f, straightZ), Quaternion.Euler(0, 90, 0));
        safetyCar.gameObject.SetActive(true);
        scActive = true;
        lastSpawned = safetyCar;
    }

    void UpdateSafetyCar(float dt)
    {
        if (!scActive) return;
        var p = safetyCar.position;
        p.x += scSpeed * dt;
        safetyCar.position = p;
        scBlink += dt;
        if (safetyLightBar != null) safetyLightBar.sharedMaterial = (int)(scBlink * 5f) % 2 == 0 ? lightOn : lightOff;
        if (p.x > despawnX) { scActive = false; safetyCar.gameObject.SetActive(false); }
    }

    /// <summary>The safety car model is on the straight right now (tests).</summary>
    public bool SafetyCarShown => scActive;

    void Spawn(StraightCar c, RaceCar car)
    {
        float pace = car.lapTimeNow > 1f ? Mathf.Clamp(sim.tuning.baseLap / car.lapTimeNow, 0.6f, 1.05f) : 1f;
        c.speed = straightSpeed * pace;
        if (sim.SafetyCarOut) c.speed = Mathf.Min(c.speed, SafetyCarSpeed);
        Dress(c.t, c.number, car);
        float z = straightZ + ((car.index * 37) % 5 - 2) * 0.9f;        // a little spread across the track
        c.t.SetPositionAndRotation(new Vector3(spawnX, 0f, z), Quaternion.Euler(0, 90, 0));
        c.t.gameObject.SetActive(true);
        if (c.audio != null) c.audio.Stop();
        c.active = true;
        lastSpawned = c.t;
        Passes++;
    }

    void Dress(Transform t, TMPro.TextMeshPro number, RaceCar car)
    {
        int team = Mathf.Clamp(car.entry.team, 0, teamMats.Length - 1);
        t.GetComponent<Renderer>().sharedMaterials = teamMats[team];
        if (number != null)
        {
            number.gameObject.SetActive(car.ours);
            if (car.ours) number.text = car.entry.number.ToString();
        }
    }

    // ---------------------------------------------------------------- pit lane

    void WatchPitEntries()
    {
        for (int i = 2; i < sim.cars.Length && i < wasInPit.Length; i++)
        {
            var c = sim.cars[i];
            bool inPit = c.InPit;
            if (inPit && !wasInPit[i])
            {
                int boxIndex = c.entry.team - 1;
                if (boxIndex >= 0 && boxIndex < boxX.Length && !OurCarsBusy() && pendingStops.Count < 8) pendingStops.Enqueue(i);
                else SkippedStops++;
            }
            wasInPit[i] = inPit;
        }
        // Waiting entries go in one at a time, once the pit entry is clear (two cars can enter the sim's pit in one frame).
        if (pendingStops.Count == 0) return;
        if (OurCarsBusy()) { SkippedStops += pendingStops.Count; pendingStops.Clear(); return; }
        foreach (var o in lane) if (o.state != LaneState.Off && o.Position.x < entryX + minGap + 2f) return;
        var free = FreeLane();
        if (free == null) return;
        var car = sim.cars[pendingStops.Dequeue()];
        if (!car.InPit) { SkippedStops++; return; }               // its stop is already over in the sim
        StartLaneCar(free, car, car.entry.team - 1);
        ShownStops++;
    }

    readonly Queue<int> pendingStops = new Queue<int>(8);

    LaneCar FreeLane()
    {
        foreach (var c in lane) if (c.state == LaneState.Off) return c;
        return null;
    }

    // Either of our cars in the pit process (on its way in, queued, in the box, leaving) or due at the pit entry soon.
    bool OurCarsBusy()
    {
        foreach (var real in box.Cars) if (real.State != PitCarController.CarState.Away) return true;
        float scale = Mathf.Max(0.01f, director.TimeScale);
        for (int i = 0; i < 2 && i < sim.cars.Length; i++)
        {
            var c = sim.cars[i];
            if (c.InPit) return true;
            if (!c.pitRequested) continue;
            double entry = sim.NextPitEntry(c, 0f);
            double raceSeconds = (entry - c.progress) * c.lapTimeNow;
            if (raceSeconds / scale < busyWindow) return true;
        }
        return false;
    }

    void StartLaneCar(LaneCar c, RaceCar car, int boxIndex)
    {
        c.sim = car;
        c.boxIndex = boxIndex;
        float bx = boxX[boxIndex];
        c.points.Clear(); c.dirs.Clear(); c.dist.Clear();
        AddStraight(c, new Vector3(entryX, 0, laneZ), new Vector3(bx - curveLength, 0, laneZ));
        c.turnInDistance = c.dist[c.dist.Count - 1];
        AddCurve(c, new Vector3(bx - curveLength, 0, laneZ), new Vector3(bx, 0, 0));
        c.stopDistance = c.dist[c.dist.Count - 1];
        AddCurve(c, new Vector3(bx, 0, 0), new Vector3(bx + curveLength, 0, laneZ));
        c.mergeDistance = c.dist[c.dist.Count - 1];
        AddStraight(c, new Vector3(bx + curveLength, 0, laneZ), new Vector3(exitX, 0, laneZ));
        c.total = c.dist[c.dist.Count - 1];
        c.s = 0; c.speed = cruise; c.stoppedFor = 0; c.sfxDone = 0;
        c.state = LaneState.In;
        Dress(c.t, c.number, car);
        Place(c);
        c.t.gameObject.SetActive(true);
    }

    void UpdateLane(float dt)
    {
        float decel = cruise * cruise / (2f * brakingDistance);
        float accel = cruise * cruise / (2f * accelerationDistance);
        bool hurry = OurCarsBusy();
        blink += dt;
        foreach (var c in lane)
        {
            switch (c.state)
            {
                case LaneState.Off: continue;
                case LaneState.In:
                case LaneState.Holding:
                {
                    // Brake for the box, or for the turn-in while the S-curve / the box is taken.
                    bool clear = CurveFree(c, c.boxIndex, true) && BoxFree(c);
                    float target = clear ? c.stopDistance : c.turnInDistance;
                    c.state = clear || c.s < c.turnInDistance - 0.05f ? LaneState.In : LaneState.Holding;
                    float remaining = Mathf.Max(0f, target - c.s);
                    float v = Mathf.Min(cruise, Mathf.Sqrt(2f * decel * remaining));
                    if (c.s < c.turnInDistance) v = Mathf.Min(v, GapSpeed(c, decel));    // fast lane: keep the gap
                    c.speed = Mathf.Min(v, c.speed + accel * dt);
                    float step = c.speed * dt;
                    if (clear && step >= remaining) { c.s = c.stopDistance; c.state = LaneState.Stopped; c.stoppedFor = 0f; c.sfxDone = 0; }
                    else c.s = Mathf.Min(c.s + step, target);
                    Place(c);
                    break;
                }
                case LaneState.Stopped:
                {
                    c.stoppedFor += dt;
                    StopEffects(c);
                    bool simDone = !c.sim.InPit || c.sim.pitU > 0.5f || hurry;
                    if (simDone && c.stoppedFor >= (hurry ? 0.5f : minStopReal) && CurveFree(c, c.boxIndex, false) && FastLaneClear(c))
                    {
                        c.state = LaneState.Out;
                        c.speed = 0f;
                        SetBoxLight(c.boxIndex, false);
                    }
                    break;
                }
                case LaneState.Out:
                {
                    float travelled = c.s - c.stopDistance;
                    float v = Mathf.Max(1f, Mathf.Min(cruise, Mathf.Sqrt(2f * accel * travelled)));
                    if (c.s > c.mergeDistance) v = Mathf.Min(v, GapSpeed(c, decel));
                    c.speed = v;
                    c.s = Mathf.Min(c.s + v * dt, c.total);
                    Place(c);
                    if (c.s >= c.total) { c.state = LaneState.Off; c.t.gameObject.SetActive(false); }
                    break;
                }
            }
        }
    }

    // Four gun brraps (one per corner) and the jack clunks while stopped; the box light bar blinks.
    void StopEffects(LaneCar c)
    {
        var src = boxAudio != null && c.boxIndex < boxAudio.Length ? boxAudio[c.boxIndex] : null;
        var at = StopSfxTimes;
        while (c.sfxDone < at.Length && c.stoppedFor >= at[c.sfxDone])
        {
            if (src != null) src.PlayOneShot(c.sfxDone == 0 || c.sfxDone == at.Length - 1 ? jackClunk : gunBrrap);
            c.sfxDone++;
        }
        SetBoxLight(c.boxIndex, (int)(blink * 4f) % 2 == 0);
    }

    void SetBoxLight(int boxIndex, bool on)
    {
        if (boxLights == null || boxIndex >= boxLights.Length || boxLights[boxIndex] == null) return;
        var m = on ? lightOn : lightOff;
        if (boxLights[boxIndex].sharedMaterial != m) boxLights[boxIndex].sharedMaterial = m;
    }

    // An S-curve into (in = true) or out of a box spans x [bx - L, bx] or [bx, bx + L]. Free when no other lane car is in
    // an S-curve overlapping it (strictly) and none of our real cars is on its own S-curves in that stretch.
    bool CurveFree(LaneCar me, int boxIndex, bool into)
    {
        float bx = boxX[boxIndex];
        float a = into ? bx - curveLength : bx, b = into ? bx : bx + curveLength;
        foreach (var o in lane)
        {
            if (o == me || o.state == LaneState.Off || !o.InCurve) continue;
            float ox = o.Position.x;
            float oa, ob;
            float obx = boxX[o.boxIndex];
            if (o.s < o.stopDistance) { oa = obx - curveLength; ob = obx; } else { oa = obx; ob = obx + curveLength; }
            if (oa < b - 0.01f && ob > a + 0.01f) return false;
            if (ox > a - 0.01f && ox < b + 0.01f) return false;
        }
        foreach (var real in box.Cars)
            if (real.State == PitCarController.CarState.Arriving || real.State == PitCarController.CarState.Leaving)
            {
                float rx = real.transform.position.x;
                if (rx > a - 6f && rx < b + 6f) return false;
            }
        return true;
    }

    // The team's box is free when no other car of that box is stopping, stopped or leaving it.
    bool BoxFree(LaneCar me)
    {
        foreach (var o in lane)
            if (o != me && o.state != LaneState.Off && o.boxIndex == me.boxIndex && o.s > o.turnInDistance && o.s < o.mergeDistance) return false;
        return true;
    }

    // Leaving: nothing on the fast lane between 30 m behind the merge point and 14 m past it (lane cars and our cars).
    bool FastLaneClear(LaneCar me)
    {
        float mx = boxX[me.boxIndex] + curveLength;
        foreach (var o in lane)
        {
            if (o == me || o.state == LaneState.Off) continue;
            var p = o.Position;
            // A car standing still behind the merge point (e.g. queued for this very box) is no danger: ignoring it
            // avoids a deadlock (it waits for the box, the box waits for it).
            bool standingBehind = o.speed < 0.5f && p.x < mx - 2f;
            if (p.z > 3.5f && !standingBehind && p.x > mx - 30f && p.x < mx + 14f) return false;
        }
        foreach (var real in box.Cars)
        {
            if (real.State == PitCarController.CarState.Away) continue;
            var p = real.transform.position;
            if (p.x > mx - 30f && p.x < mx + 14f) return false;
        }
        return true;
    }

    // Highest speed that still leaves minGap to the nearest lane user ahead on the fast lane (z > 3.5).
    float GapSpeed(LaneCar me, float decel)
    {
        float myX = me.Position.x, nearest = float.MaxValue;
        foreach (var o in lane)
        {
            if (o == me || o.state == LaneState.Off) continue;
            var p = o.Position;
            if (p.z > 3.5f && p.x > myX && p.x - myX < nearest) nearest = p.x - myX;
        }
        foreach (var real in box.Cars)
        {
            if (real.State == PitCarController.CarState.Away) continue;
            var p = real.transform.position;
            if (p.z > 3.5f && p.x > myX && p.x - myX < nearest) nearest = p.x - myX;
        }
        if (nearest == float.MaxValue) return cruise;
        return Mathf.Sqrt(2f * decel * Mathf.Max(0f, nearest - minGap));
    }

    void TrackGaps()
    {
        for (int i = 0; i < lane.Length; i++)
        {
            if (lane[i].state == LaneState.Off) continue;
            var p = lane[i].Position;
            for (int j = i + 1; j < lane.Length; j++)
                if (lane[j].state != LaneState.Off) Note(BodyGap(p, lane[j].Position), lane[i], lane[j].t, lane[j].state.ToString());
            foreach (var real in box.Cars)
                if (real.State != PitCarController.CarState.Away) Note(BodyGap(p, real.transform.position), lane[i], real.transform, real.State.ToString());
        }
    }

    /// <summary>Where the closest approach happened (tests).</summary>
    public string MinLaneGapAt { get; private set; } = "";

    void Note(float gap, LaneCar a, Transform b, string bState)
    {
        if (gap >= MinLaneGap) return;
        MinLaneGap = gap;
        MinLaneGapAt = $"{a.t.name} ({a.state}, box {a.boxIndex}) at {a.Position:F1} vs {b.name} ({bState}) at {b.position:F1}";
    }

    // Clearance between two cars (5.6 m long, 2 m wide, both roughly along X): nose-to-tail when they overlap sideways,
    // side-to-side otherwise. Approximate in the S-curves, where the cars are angled.
    static float BodyGap(Vector3 a, Vector3 b)
    {
        float dx = Mathf.Abs(a.x - b.x), dz = Mathf.Abs(a.z - b.z);
        return dz < 2f ? dx - 5.6f : (dx < 5.6f ? dz - 2f : Mathf.Max(dx - 5.6f, dz - 2f));
    }

    // ---------------------------------------------------------------- path (same shapes as PitCarController)

    void AddStraight(LaneCar c, Vector3 a, Vector3 b)
    {
        var d = (b - a).normalized;
        AddPoint(c, a, d);
        AddPoint(c, b, d);
    }

    void AddCurve(LaneCar c, Vector3 p0, Vector3 p1)
    {
        var m = Vector3.right * Mathf.Abs(p1.x - p0.x);
        const int n = 40;
        for (int i = 0; i <= n; i++)
        {
            float t = (float)i / n, t2 = t * t, t3 = t2 * t;
            var p = (2 * t3 - 3 * t2 + 1) * p0 + (t3 - 2 * t2 + t) * m + (-2 * t3 + 3 * t2) * p1 + (t3 - t2) * m;
            var d = (6 * t2 - 6 * t) * p0 + (3 * t2 - 4 * t + 1) * m + (-6 * t2 + 6 * t) * p1 + (3 * t2 - 2 * t) * m;
            AddPoint(c, p, d.normalized);
        }
    }

    void AddPoint(LaneCar c, Vector3 p, Vector3 dir)
    {
        int n = c.points.Count;
        if (n > 0 && (c.points[n - 1] - p).sqrMagnitude < 1e-8f) { c.dirs[n - 1] = dir; return; }
        c.dist.Add(n == 0 ? 0 : c.dist[n - 1] + Vector3.Distance(c.points[n - 1], p));
        c.points.Add(p);
        c.dirs.Add(dir);
    }

    void Place(LaneCar c)
    {
        int hi = c.dist.BinarySearch(c.s);
        Vector3 pos, dir;
        if (hi >= 0) { pos = c.points[hi]; dir = c.dirs[hi]; }
        else
        {
            hi = Mathf.Clamp(~hi, 1, c.points.Count - 1);
            int lo = hi - 1;
            float t = Mathf.InverseLerp(c.dist[lo], c.dist[hi], c.s);
            pos = Vector3.Lerp(c.points[lo], c.points[hi], t);
            dir = Vector3.Slerp(c.dirs[lo], c.dirs[hi], t);
        }
        c.t.SetPositionAndRotation(pos, Quaternion.LookRotation(dir, Vector3.up));
    }
}
