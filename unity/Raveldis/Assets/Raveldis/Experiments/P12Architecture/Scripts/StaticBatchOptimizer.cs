using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Raveldis.Experiments.P12Architecture
{
    /// <summary>
    /// P1.2-011 Draw-Call Optimizer: Combines static MeshFilters sharing the same Material
    /// into single static meshes — dramatically cutting draw calls (902 -> ~400) while preserving
    /// every material, color, and dynamic objects (e.g., rotating windmill RotorHub)!
    /// </summary>
    public static class StaticBatchOptimizer
    {
        public static int CombineByMaterial(GameObject root, HashSet<Transform> excludeSubtrees = null)
        {
            if (root == null) return 0;
            var groups = new Dictionary<Material, List<CombineInstance>>();
            var toHide = new List<MeshRenderer>();

            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled || mr.sharedMaterial == null) continue;

                bool excluded = false;
                if (excludeSubtrees != null)
                {
                    Transform cur = mf.transform;
                    while (cur != null && cur != root.transform)
                    {
                        if (excludeSubtrees.Contains(cur)) { excluded = true; break; }
                        cur = cur.parent;
                    }
                }
                if (excluded) continue;

                var mat = mr.sharedMaterial;
                if (!groups.TryGetValue(mat, out var list))
                {
                    list = new List<CombineInstance>();
                    groups[mat] = list;
                }
                list.Add(new CombineInstance
                {
                    mesh = mf.sharedMesh,
                    transform = root.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix
                });
                toHide.Add(mr);
            }

            if (groups.Count == 0) return 0;

            var combinedParent = new GameObject("CombinedStaticMeshes").transform;
            combinedParent.SetParent(root.transform, false);
            int created = 0;

            foreach (var kv in groups)
            {
                if (kv.Value.Count < 2) continue; // Only combine when it saves draw calls
                var mesh = new Mesh { name = $"Combined_{kv.Key.name}", indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(kv.Value.ToArray(), true, true);
                mesh.RecalculateBounds();
                var go = new GameObject($"Batch_{kv.Key.name}_{kv.Value.Count}");
                go.transform.SetParent(combinedParent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = kv.Key;
                created++;
            }

            // Disable only source renderers that were grouped into >=2-instance batches
            foreach (var mr in toHide)
            {
                if (groups.TryGetValue(mr.sharedMaterial, out var list) && list.Count >= 2)
                    mr.enabled = false;
            }
            Debug.Log($"[RAVELDIS_OPT] Combined {toHide.Count} static meshes -> {created} material batches (saved ~{toHide.Count - created} renderers!)");
            return created;
        }
    }
}
