using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Raveldis.Experiments.P12Architecture
{
    /// <summary>
    /// P1.2-011 / RC2 Draw-Call Optimizer:
    /// Combines single-submesh readable static MeshFilters sharing the same (Material, ShadowCastingMode, receiveShadows)
    /// into static batch meshes — idempotent, multi-submesh safe, and reports exact disabled renderer counts.
    /// </summary>
    public static class StaticBatchOptimizer
    {
        private readonly struct BatchKey : IEquatable<BatchKey>
        {
            public readonly Material Material;
            public readonly ShadowCastingMode ShadowCasting;
            public readonly bool ReceiveShadows;

            public BatchKey(Material material, ShadowCastingMode shadowCasting, bool receiveShadows)
            {
                Material = material;
                ShadowCasting = shadowCasting;
                ReceiveShadows = receiveShadows;
            }

            public bool Equals(BatchKey other)
            {
                return Equals(Material, other.Material)
                    && ShadowCasting == other.ShadowCasting
                    && ReceiveShadows == other.ReceiveShadows;
            }

            public override bool Equals(object obj) => obj is BatchKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = Material != null ? Material.GetHashCode() : 0;
                    hash = (hash * 397) ^ (int)ShadowCasting;
                    hash = (hash * 397) ^ (ReceiveShadows ? 1 : 0);
                    return hash;
                }
            }
        }

        private readonly struct SourceEntry
        {
            public readonly MeshRenderer Renderer;
            public readonly BatchKey Key;

            public SourceEntry(MeshRenderer renderer, BatchKey key)
            {
                Renderer = renderer;
                Key = key;
            }
        }

        public static int CombineByMaterial(GameObject root, HashSet<Transform> excludeSubtrees = null)
        {
            if (root == null) return 0;

            if (root.transform.Find("CombinedStaticMeshes") != null)
            {
                Debug.Log($"[RAVELDIS_OPT] Skip combine on '{root.name}': CombinedStaticMeshes already exists (idempotent guard).");
                return 0;
            }

            var groups = new Dictionary<BatchKey, List<CombineInstance>>();
            var sources = new List<SourceEntry>();
            int skippedMultiSubmeshOrUnreadable = 0;

            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                if (mesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled) continue;

                var mats = mr.sharedMaterials;
                if (mesh.subMeshCount != 1 || !mesh.isReadable || mats == null || mats.Length != 1 || mats[0] == null)
                {
                    skippedMultiSubmeshOrUnreadable++;
                    continue;
                }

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

                var key = new BatchKey(mats[0], mr.shadowCastingMode, mr.receiveShadows);
                if (!groups.TryGetValue(key, out var list))
                {
                    list = new List<CombineInstance>();
                    groups[key] = list;
                }
                list.Add(new CombineInstance
                {
                    mesh = mesh,
                    transform = root.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix
                });
                sources.Add(new SourceEntry(mr, key));
            }

            if (groups.Count == 0)
            {
                Debug.Log($"[RAVELDIS_OPT] No eligible static meshes on '{root.name}' (skipped={skippedMultiSubmeshOrUnreadable}).");
                return 0;
            }

            int created = 0;
            Transform combinedParent = null;

            foreach (var kv in groups)
            {
                if (kv.Value.Count < 2) continue; // Only combine when it saves draw calls
                if (combinedParent == null)
                {
                    combinedParent = new GameObject("CombinedStaticMeshes").transform;
                    combinedParent.SetParent(root.transform, false);
                }

                var combinedMesh = new Mesh
                {
                    name = $"Combined_{kv.Key.Material.name}",
                    indexFormat = IndexFormat.UInt32
                };
                combinedMesh.CombineMeshes(kv.Value.ToArray(), true, true);
                combinedMesh.RecalculateBounds();

                var go = new GameObject($"Batch_{kv.Key.Material.name}_{kv.Value.Count}");
                go.transform.SetParent(combinedParent, false);
                go.AddComponent<MeshFilter>().sharedMesh = combinedMesh;

                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = kv.Key.Material;
                mr.shadowCastingMode = kv.Key.ShadowCasting;
                mr.receiveShadows = kv.Key.ReceiveShadows;
                created++;
            }

            int disabledRenderers = 0;
            for (int i = 0; i < sources.Count; i++)
            {
                var entry = sources[i];
                if (groups.TryGetValue(entry.Key, out var list) && list.Count >= 2 && entry.Renderer.enabled)
                {
                    entry.Renderer.enabled = false;
                    disabledRenderers++;
                }
            }

            Debug.Log($"[RAVELDIS_OPT] Root='{root.name}' disabled={disabledRenderers} -> created={created} batches (saved={disabledRenderers - created} renderers, skipped={skippedMultiSubmeshOrUnreadable})");
            return created;
        }
    }
}
