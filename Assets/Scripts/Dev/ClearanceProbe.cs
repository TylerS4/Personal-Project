#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Editor-only test tool: while running, records the smallest gap between a moving object's colliders (e.g. a car
/// driving in and out) and every renderer under the given roots, per top-level piece. Gaps are measured between
/// world-space bounding boxes, so they are conservative (the real gap is at least this). Used to check that new
/// scenery stays clear of the car path.
/// </summary>
public class ClearanceProbe : MonoBehaviour
{
    Collider[] movers;
    readonly List<(string name, Renderer r)> targets = new List<(string, Renderer)>();
    readonly Dictionary<string, float> minGap = new Dictionary<string, float>();
    PitCarController car;                      // when the mover is a car: its state changes are timed
    PitCarController.CarState lastState;
    readonly List<string> stateLog = new List<string>();

    /// <summary>"Stopped->Leaving at 12.30 s" etc. (Time.time), for timing the drive in and out.</summary>
    public IReadOnlyList<string> StateLog => stateLog;

    /// <summary>Watch `mover`'s colliders against the renderers under each root (named by the root's direct child).</summary>
    public static ClearanceProbe Begin(Transform mover, params Transform[] roots)
    {
        var probe = new GameObject("ClearanceProbe").AddComponent<ClearanceProbe>();
        var cols = new List<Collider>();
        foreach (var c in mover.GetComponentsInChildren<Collider>()) if (!c.isTrigger) cols.Add(c);
        probe.movers = cols.ToArray();
        probe.car = mover.GetComponent<PitCarController>();
        if (probe.car != null) probe.lastState = probe.car.State;
        foreach (var root in roots)
        {
            if (root == null) continue;
            foreach (Transform piece in root)
                foreach (var r in piece.GetComponentsInChildren<Renderer>(true))
                    if (!(r is TMPro.TMP_SubMesh) && r.GetComponent<TMPro.TMP_Text>() == null && !r.name.StartsWith("Merged_"))
                        probe.targets.Add((root.name + "/" + piece.name, r));   // the original pieces, not StaticMeshCombiner output
        }
        return probe;
    }

    void LateUpdate()
    {
        if (car != null && car.State != lastState)
        {
            stateLog.Add($"{lastState}->{car.State} at {Time.time:0.00} s");
            lastState = car.State;
        }
        foreach (var (name, r) in targets)
        {
            var b = r.bounds;
            foreach (var c in movers)
            {
                float gap = Gap(b, c.bounds);
                if (!minGap.TryGetValue(name, out var best) || gap < best) minGap[name] = gap;
            }
        }
    }

    static float Gap(Bounds a, Bounds b)
    {
        float dx = Mathf.Max(0f, Mathf.Max(a.min.x - b.max.x, b.min.x - a.max.x));
        float dy = Mathf.Max(0f, Mathf.Max(a.min.y - b.max.y, b.min.y - a.max.y));
        float dz = Mathf.Max(0f, Mathf.Max(a.min.z - b.max.z, b.min.z - a.max.z));
        return Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    /// <summary>The closest pieces, nearest first: "name 1.23 m".</summary>
    public string Report(int count = 12)
    {
        var list = new List<KeyValuePair<string, float>>(minGap);
        list.Sort((x, y) => x.Value.CompareTo(y.Value));
        var parts = new List<string>();
        for (int i = 0; i < list.Count && i < count; i++) parts.Add($"{list[i].Key} {list[i].Value:0.00} m");
        return string.Join(" | ", parts);
    }
}
#endif
