using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Raveldis.P2A.Discovery
{
    // One batch root per moving or independently visible part.
    public sealed class PropMeshBatch : MonoBehaviour
    {
        private readonly List<(Mesh mesh, MeshRenderer output, List<MeshRenderer> sources)> batches = new();

        public static PropMeshBatch Build(Transform root, bool includeDescendants = false, float zoneLength = 0f, float zoneWidth = 0f)
        {
            var groups = new Dictionary<(Material material, ShadowCastingMode shadows, bool receive, int layer, Vector2Int zone),
                List<MeshRenderer>>();
            Matrix4x4 toLocal = root.worldToLocalMatrix;
            foreach (MeshRenderer source in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!source.enabled || !source.gameObject.activeSelf ||
                    (!includeDescendants && source.transform.parent != root) ||
                    source.HasPropertyBlock() || source.sharedMaterials.Length != 1)
                    continue;

                var filter = source.GetComponent<MeshFilter>();
                Material material = source.sharedMaterial;
                if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable ||
                    filter.sharedMesh.subMeshCount != 1 || material == null || material.renderQueue >= 2500)
                    continue;

                Vector3 center = toLocal.MultiplyPoint3x4(source.bounds.center);
                var zone = new Vector2Int(
                    zoneWidth > 0f ? Mathf.FloorToInt(center.x / zoneWidth) : 0,
                    zoneLength > 0f ? Mathf.FloorToInt(center.z / zoneLength) : 0);
                var key = (material, source.shadowCastingMode, source.receiveShadows, source.gameObject.layer, zone);
                if (!groups.TryGetValue(key, out var sources))
                    groups.Add(key, sources = new List<MeshRenderer>());
                sources.Add(source);
            }

            var host = new GameObject("PropMeshBatches");
            host.transform.SetParent(root, false);
            var owner = host.AddComponent<PropMeshBatch>();
            foreach (var group in groups)
            {
                List<MeshRenderer> sources = group.Value;
                if (sources.Count < 2)
                    continue;

                var instances = new CombineInstance[sources.Count];
                for (int i = 0; i < sources.Count; i++)
                {
                    MeshRenderer source = sources[i];
                    instances[i] = new CombineInstance
                    {
                        mesh = source.GetComponent<MeshFilter>().sharedMesh,
                        transform = toLocal * source.localToWorldMatrix
                    };
                }

                var mesh = new Mesh { name = root.name + "_Combined", indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(instances, true, true);
                var chunk = new GameObject("Zone_" + group.Key.zone);
                chunk.layer = group.Key.layer;
                chunk.transform.SetParent(host.transform, false);
                chunk.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = chunk.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = group.Key.material;
                renderer.shadowCastingMode = group.Key.shadows;
                renderer.receiveShadows = group.Key.receive;
                owner.batches.Add((mesh, renderer, sources));
            }

            owner.SetBatched(true);
            return owner;
        }

        public void SetBatched(bool batched)
        {
            foreach (var batch in batches)
            {
                batch.output.enabled = batched;
                foreach (MeshRenderer source in batch.sources)
                    source.enabled = !batched;
            }
        }

        private void OnDestroy()
        {
            foreach (var batch in batches)
                Destroy(batch.mesh);
        }
    }
}
