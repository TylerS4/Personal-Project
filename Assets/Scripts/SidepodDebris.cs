using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Debris in a car's sidepod inlets (radiator): Spawn(count, side) puts 1-3 pieces (DebrisPiece) into the left (0)
/// or right (1) inlet; Count = pieces still in. Pulled pieces drop out of the list. Left in, they overheat the car in
/// the race sim (RaceCar.debris). Cleared when the car is reset (new arrival, sent away).
/// </summary>
public class SidepodDebris : MonoBehaviour
{
    [SerializeField] Transform[] inlets;               // Inlet_L, Inlet_R (chassis children, inlet centres)
    [SerializeField] GameObject[] prefabs;             // Debris_Paper / Debris_Rubber / Debris_TearOff
    [SerializeField] Transform looseParent;            // --- INTERACTABLES ---
    [SerializeField] Vector2 spread = new Vector2(0.11f, 0.04f);   // m across / up inside the inlet

    readonly List<DebrisPiece> pieces = new List<DebrisPiece>();

    public int Count => pieces.Count;
    public int Side { get; private set; }
    public Transform LooseParent => looseParent;
    public IReadOnlyList<DebrisPiece> Pieces => pieces;

    /// <summary>Car, pieces left after one was pulled.</summary>
    public static event Action<SidepodDebris, int> Pulled;

    public static string SideName(int side) => side == 0 ? "LEFT" : "RIGHT";

    public void Spawn(int count, int side)
    {
        Clear();
        Side = Mathf.Clamp(side, 0, inlets.Length - 1);
        var inlet = inlets[Side];
        for (int i = 0; i < count; i++)
        {
            var prefab = prefabs[UnityEngine.Random.Range(0, prefabs.Length)];
            float x = count == 1 ? 0f : Mathf.Lerp(-spread.x, spread.x, i / (float)(count - 1));
            var pos = inlet.TransformPoint(new Vector3(x, UnityEngine.Random.Range(-spread.y, spread.y), 0f));
            var rot = inlet.rotation * Quaternion.Euler(UnityEngine.Random.Range(-25f, 25f), UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(-25f, 25f));
            var go = Instantiate(prefab, pos, rot, inlet);
            go.name = prefab.name;
            var piece = go.GetComponent<DebrisPiece>();
            piece.Attach(this);
            pieces.Add(piece);
        }
    }

    public void Clear()
    {
        var old = new List<DebrisPiece>(pieces);
        pieces.Clear();
        foreach (var p in old) if (p != null) Destroy(p.gameObject);
    }

    internal void Removed(DebrisPiece p)
    {
        if (!pieces.Remove(p)) return;
        Pulled?.Invoke(this, pieces.Count);
    }
}
