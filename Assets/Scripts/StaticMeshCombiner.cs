using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Merges the static art pieces under this object (e.g. 40 pit wall modules) into one mesh per material per X chunk
/// when the scene loads, so URP draws a few big meshes instead of one per piece (with the SRP Batcher every renderer is
/// still its own draw). Chunks along X keep frustum culling useful. The original pieces keep their colliders; only their
/// renderers are switched off. Done at load instead of in the builder so the merged meshes aren't saved into the scene
/// file. Source meshes need Read/Write (F1CarImportRules turns it on for Assets/Models/Environment).
/// </summary>
public class StaticMeshCombiner : MonoBehaviour
{
    [SerializeField] float chunkSize = 24f;    // metres along X per merged mesh

    void Awake()
    {
        var buckets = new Dictionary<(Material, ShadowCastingMode, bool, int), List<(Mesh mesh, int sub, Matrix4x4 m)>>();
        var merged = new List<MeshRenderer>();
        foreach (var mr in GetComponentsInChildren<MeshRenderer>())
        {
            var mf = mr.GetComponent<MeshFilter>();
            if (!mr.enabled || mf == null || mf.sharedMesh == null) continue;
            if (!mf.sharedMesh.isReadable) { Debug.LogWarning("[Combiner] not readable: " + mf.sharedMesh.name, mr); continue; }
            int chunk = Mathf.FloorToInt(mr.bounds.center.x / chunkSize);
            var toLocal = transform.worldToLocalMatrix * mr.transform.localToWorldMatrix;
            var mats = mr.sharedMaterials;
            for (int sub = 0; sub < mf.sharedMesh.subMeshCount && sub < mats.Length; sub++)
            {
                var key = (mats[sub], mr.shadowCastingMode, mr.receiveShadows, chunk);
                if (!buckets.TryGetValue(key, out var list)) buckets[key] = list = new List<(Mesh, int, Matrix4x4)>();
                list.Add((mf.sharedMesh, sub, toLocal));
            }
            merged.Add(mr);
        }

        foreach (var kv in buckets)
        {
            var combine = new CombineInstance[kv.Value.Count];
            int verts = 0;
            for (int i = 0; i < combine.Length; i++)
            {
                var (mesh, sub, m) = kv.Value[i];
                combine[i] = new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = m };
                verts += mesh.vertexCount;
            }
            var merged1 = new Mesh { name = $"{name}_{kv.Key.Item1.name}_{kv.Key.Item4}" };
            if (verts > 65535) merged1.indexFormat = IndexFormat.UInt32;
            merged1.CombineMeshes(combine, true, true);

            var go = new GameObject("Merged_" + merged1.name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = merged1;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = kv.Key.Item1;
            r.shadowCastingMode = kv.Key.Item2;
            r.receiveShadows = kv.Key.Item3;
        }
        foreach (var mr in merged) mr.enabled = false;
    }
}
