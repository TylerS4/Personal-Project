using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Merges the static pieces under this object (e.g. 40 pit wall modules) into one mesh per material per lightmap per X
/// chunk when the scene loads, so URP draws a few big meshes instead of one per piece (with the SRP Batcher every
/// renderer is still its own draw). Chunks along X keep frustum culling useful. The original pieces keep their
/// colliders; only their renderers are switched off. Done at load instead of in the builder so the merged meshes aren't
/// saved into the scene file and the lightmapper still sees the separate pieces.
/// Lightmapped pieces keep their baked lighting (each piece's lightmap UVs are moved into its atlas rect) and stop
/// casting realtime shadows: their shadows are already in the lightmap (Subtractive mode).
/// Source meshes need Read/Write (F1CarImportRules turns it on for Assets/Models/Environment and the LOD car).
/// </summary>
public class StaticMeshCombiner : MonoBehaviour
{
    [SerializeField] float chunkSize = 24f;    // metres along X per merged mesh
    [SerializeField] Transform[] keepSeparate; // not merged (e.g. lamps a script swaps materials on); still loses realtime
                                               // shadows when lightmapped

    static bool IsLightmapped(Renderer r) => r.lightmapIndex >= 0 && r.lightmapIndex < 0xFFFE;

    bool IsKeptSeparate(Transform t)
    {
        if (keepSeparate != null)
            foreach (var k in keepSeparate) if (k != null && t.IsChildOf(k)) return true;
        return false;
    }

    void Awake()
    {
        var buckets = new Dictionary<(Material, ShadowCastingMode, bool, int, int), List<CombineInstance>>();
        var merged = new List<MeshRenderer>();
        foreach (var mr in GetComponentsInChildren<MeshRenderer>())
        {
            var mf = mr.GetComponent<MeshFilter>();
            if (!mr.enabled || mf == null || mf.sharedMesh == null) continue;
            if (mr.GetComponent<TMPro.TMP_Text>() != null) continue;   // live text (pit board, screens): never merge
            if (IsKeptSeparate(mr.transform))
            {
                if (IsLightmapped(mr)) mr.shadowCastingMode = ShadowCastingMode.Off;
                continue;
            }
            if (!mf.sharedMesh.isReadable) { Debug.LogWarning("[Combiner] not readable: " + mf.sharedMesh.name, mr); continue; }
            bool baked = IsLightmapped(mr);
            int lightmap = baked ? mr.lightmapIndex : -1;
            var cast = baked ? ShadowCastingMode.Off : mr.shadowCastingMode;
            int chunk = Mathf.FloorToInt(mr.bounds.center.x / chunkSize);
            var toLocal = transform.worldToLocalMatrix * mr.transform.localToWorldMatrix;
            var mats = mr.sharedMaterials;
            for (int sub = 0; sub < mf.sharedMesh.subMeshCount && sub < mats.Length; sub++)
            {
                var key = (mats[sub], cast, mr.receiveShadows, chunk, lightmap);
                if (!buckets.TryGetValue(key, out var list)) buckets[key] = list = new List<CombineInstance>();
                list.Add(new CombineInstance
                {
                    mesh = mf.sharedMesh, subMeshIndex = sub, transform = toLocal,
                    lightmapScaleOffset = baked ? mr.lightmapScaleOffset : new Vector4(1, 1, 0, 0)
                });
            }
            merged.Add(mr);
        }

        foreach (var kv in buckets)
        {
            var (mat, cast, receive, chunk, lightmap) = kv.Key;
            var combine = kv.Value.ToArray();
            int verts = 0;
            foreach (var c in combine) verts += c.mesh.vertexCount;
            var mesh = new Mesh { name = $"{name}_{mat.name}_{chunk}" };
            if (verts > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.CombineMeshes(combine, true, true, lightmap >= 0);   // true: bake each piece's atlas rect into UV2

            var go = new GameObject("Merged_" + mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = cast;
            r.receiveShadows = receive;
            if (lightmap >= 0)
            {
                r.lightmapIndex = lightmap;
                r.lightmapScaleOffset = new Vector4(1, 1, 0, 0);
            }
        }
        foreach (var mr in merged) mr.enabled = false;
    }
}
