using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// A small vertex-coloured mesh for the screens (map lines, dots, colour bars): quads, discs and polyline strips in
/// the screen's local XY plane, z = how far toward the viewer (negative z). Lists are reused, so rebuilding it every
/// frame allocates nothing. Drawn with one unlit vertex-colour material (URP Particles/Unlit).
/// </summary>
public class ScreenMesh
{
    public readonly Mesh mesh = new Mesh { name = "ScreenMesh" };
    readonly List<Vector3> verts = new List<Vector3>(512);
    readonly List<Color32> cols = new List<Color32>(512);
    readonly List<int> tris = new List<int>(1024);

    // The project renders in linear colour space and vertex colours are used as they are, so store them linear
    // (otherwise every colour comes out washed out).
    static readonly byte[] ToLinear = BuildLut();
    static byte[] BuildLut()
    {
        var lut = new byte[256];
        for (int i = 0; i < 256; i++) lut[i] = (byte)Mathf.RoundToInt(Mathf.GammaToLinearSpace(i / 255f) * 255f);
        return lut;
    }
    static Color32 Lin(Color32 c) => new Color32(ToLinear[c.r], ToLinear[c.g], ToLinear[c.b], c.a);

    public ScreenMesh() => mesh.MarkDynamic();

    public void Clear() { verts.Clear(); cols.Clear(); tris.Clear(); }

    public void Apply()
    {
        mesh.Clear();
        mesh.SetVertices(verts);
        mesh.SetColors(cols);
        mesh.SetTriangles(tris, 0);
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(4f, 3f, 0.2f));   // fixed: always on the screen
    }

    public void Quad(Vector2 centre, Vector2 size, Color32 c, float z)
    {
        Vector2 h = size * 0.5f;
        Quad(new Vector2(centre.x - h.x, centre.y - h.y), new Vector2(centre.x - h.x, centre.y + h.y),
             new Vector2(centre.x + h.x, centre.y + h.y), new Vector2(centre.x + h.x, centre.y - h.y), c, z);
    }

    public void Quad(Vector2 a, Vector2 b, Vector2 d, Vector2 e, Color32 c, float z)
    {
        int i = verts.Count;
        c = Lin(c);
        verts.Add(new Vector3(a.x, a.y, z)); verts.Add(new Vector3(b.x, b.y, z));
        verts.Add(new Vector3(d.x, d.y, z)); verts.Add(new Vector3(e.x, e.y, z));
        for (int k = 0; k < 4; k++) cols.Add(c);
        tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
    }

    public void Line(Vector2 a, Vector2 b, float width, Color32 c, float z)
    {
        Vector2 d = b - a;
        if (d.sqrMagnitude < 1e-12f) return;
        Vector2 n = new Vector2(-d.y, d.x).normalized * (width * 0.5f);
        Quad(a - n, a + n, b + n, b - n, c, z);
    }

    public void Disc(Vector2 centre, float radius, Color32 c, float z, int segments = 12)
    {
        int i = verts.Count;
        c = Lin(c);
        verts.Add(new Vector3(centre.x, centre.y, z)); cols.Add(c);
        for (int k = 0; k < segments; k++)
        {
            float a = k * Mathf.PI * 2f / segments;
            verts.Add(new Vector3(centre.x + Mathf.Cos(a) * radius, centre.y + Mathf.Sin(a) * radius, z));
            cols.Add(c);
        }
        for (int k = 0; k < segments; k++) { tris.Add(i); tris.Add(i + 1 + k); tris.Add(i + 1 + (k + 1) % segments); }
    }

    /// <summary>Polyline as a strip of quads with round joints. Points are scaled then offset into screen space.</summary>
    public void Strip(IReadOnlyList<Vector2> points, bool closed, float width, Color32 c, float z, float scale, Vector2 offset)
    {
        int n = points.Count, count = closed ? n : n - 1;
        for (int k = 0; k < count; k++)
        {
            Vector2 a = points[k] * scale + offset, b = points[(k + 1) % n] * scale + offset;
            Line(a, b, width, c, z);
            Disc(b, width * 0.5f, c, z, 6);
        }
    }
}

/// <summary>Number formatting into a StringBuilder without allocating strings (screens update several times a second).</summary>
public static class RaceText
{
    public static StringBuilder Int(this StringBuilder sb, int v)
    {
        if (v < 0) { sb.Append('-'); v = -v; }
        if (v >= 10) Int(sb, v / 10);
        return sb.Append((char)('0' + v % 10));
    }

    /// <summary>One decimal: 12.3</summary>
    public static StringBuilder Fixed1(this StringBuilder sb, float v)
    {
        if (v < 0f) { sb.Append('-'); v = -v; }
        int tenths = Mathf.RoundToInt(v * 10f);
        return sb.Int(tenths / 10).Append('.').Append((char)('0' + tenths % 10));
    }

    /// <summary>m:ss.t clock.</summary>
    public static StringBuilder Clock(this StringBuilder sb, float seconds)
    {
        int tenths = Mathf.RoundToInt(Mathf.Max(0f, seconds) * 10f);
        int m = tenths / 600, s = tenths / 10 % 60;
        sb.Int(m).Append(':');
        if (s < 10) sb.Append('0');
        return sb.Int(s).Append('.').Append((char)('0' + tenths % 10));
    }

    public static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
}
