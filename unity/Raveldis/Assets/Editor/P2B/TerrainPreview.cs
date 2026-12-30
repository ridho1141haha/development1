using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Raveldis.P2B.Editor
{
    /// <summary>
    /// Editor-only, unsaved additive preview of tools/p2b terrain.bin (1001 x 1001 float32 LE, 2 m grid,
    /// X -1250..750, Z -750..1250). Builds 16 sector meshes of 500 m that share edge samples and leaves a
    /// 32 x 32 m hole so no collider overlaps the P1/P2A core floor or its boundary walls.
    /// Touches no gameplay scene, asset or setting.
    /// </summary>
    internal static class TerrainPreview
    {
        const int N = 1001, Side = 251, Sector = 250, Step = 2, X0 = -1250, Z0 = -750, Hole = 16;

        [MenuItem("Raveldis/P2B/Preview terrain.bin (additive, unsaved)")]
        static void Build()
        {
            string path = EditorUtility.OpenFilePanel("P2B heightfield", "", "bin");
            if (string.IsNullOrEmpty(path)) return;
            var root = BuildPreview(Load(path), NewSceneMode.Additive);
            Selection.activeGameObject = root;
            SceneView.lastActiveSceneView?.FrameSelected();
        }

        static GameObject BuildPreview(float[] h, NewSceneMode mode)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, mode);
            var root = new GameObject("P2B transient preview");
            SceneManager.MoveGameObjectToScene(root, scene);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("URP Lit shader not found");
            var mat = new Material(shader) { color = new Color(.47f, .62f, .32f) };
            for (int row = 0; row < 4; row++)
            for (int col = 0; col < 4; col++)
            {
                var mesh = BuildSector(h, col, row);
                var tile = new GameObject(mesh.name);
                tile.transform.SetParent(root.transform, false);
                tile.AddComponent<MeshFilter>().sharedMesh = mesh;
                tile.AddComponent<MeshRenderer>().sharedMaterial = mat;
                tile.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
            return root;
        }

        // Use a graphics-enabled batch editor for the terrain-only player view.
        static void CapturePlayerView()
        {
            var args = Environment.GetCommandLineArgs();
            string terrain = ReadArgument(args, "-p2bTerrain");
            string output = ReadArgument(args, "-p2bImage");
            if (!Application.isBatchMode) throw new InvalidOperationException("Capture requires batch mode");
            var h = Load(terrain);
            var root = BuildPreview(h, NewSceneMode.Single);

            var light = new GameObject("Preview sun").AddComponent<Light>();
            light.transform.SetParent(root.transform, false);
            light.type = LightType.Directional;
            light.intensity = 1.4f;
            light.transform.rotation = Quaternion.Euler(45f, -35f, 0f);

            var camera = new GameObject("Player eye").AddComponent<Camera>();
            camera.transform.SetParent(root.transform, false);
            const int x = -36, z = -26;
            float ground = h[(z - Z0) / Step * N + (x - X0) / Step];
            camera.transform.SetPositionAndRotation(new Vector3(x, ground + 1.65f, z),
                Quaternion.Euler(3f, -65f, 0f));
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.66f, .78f, .88f);
            camera.farClipPlane = 1800f;

            const int width = 1600, height = 900;
            var target = RenderTexture.GetTemporary(width, height, 24);
            var previous = RenderTexture.active;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                File.WriteAllBytes(output, image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(image);
            }
        }

        static string ReadArgument(string[] args, string name)
        {
            int index = Array.IndexOf(args, name);
            if (index < 0 || index + 1 >= args.Length)
                throw new InvalidOperationException($"Missing {name} PATH");
            return args[index + 1];
        }

        /// <summary>
        /// Headless verification for -executeMethod Raveldis.P2B.Editor.TerrainPreview.VerifyBatch
        /// with -p2bTerrain PATH [-p2bReport PATH]. Touches no scene or asset.
        /// </summary>
        static void VerifyBatch()
        {
            var args = Environment.GetCommandLineArgs();
            string path = null, report = null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-p2bTerrain") path = args[i + 1];
                if (args[i] == "-p2bReport") report = args[i + 1];
            }
            if (string.IsNullOrEmpty(path)) throw new InvalidOperationException("Missing -p2bTerrain PATH");
            var h = Load(path);
            int tris = 0, tiles = 0;
            var bounds = new Bounds();
            for (int row = 0; row < 4; row++)
            for (int col = 0; col < 4; col++)
            {
                var mesh = BuildSector(h, col, row);
                if (mesh.triangles.Length % 3 != 0) throw new InvalidDataException("Bad triangle buffer");
                tris += mesh.triangles.Length / 3;
                bounds.Encapsulate(mesh.bounds);
                foreach (var v in mesh.vertices)
                    if (!float.IsFinite(v.y)) throw new InvalidDataException("Non-finite height");
                tiles++;
                UnityEngine.Object.DestroyImmediate(mesh);
            }
            const int expected = 16 * Sector * Sector * 2 - (2 * Hole / Step) * (2 * Hole / Step) * 2;
            if (tiles != 16 || tris != expected)
                throw new InvalidDataException($"Expected 16 tiles and {expected} tris, got {tiles} and {tris}");
            var summary = $"{{\"tiles\":{tiles},\"triangles\":{tris},\"bounds_min\":[{bounds.min.x},{bounds.min.z}],\"bounds_max\":[{bounds.max.x},{bounds.max.z}],\"hole_half_m\":{Hole},\"editor\":\"{Application.unityVersion}\"}}";
            if (!string.IsNullOrEmpty(report)) File.WriteAllText(report, summary + "\n");
            Debug.Log("[P2B] VerifyBatch PASS: " + summary);
        }

        internal static float[] Load(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            if (bytes.Length != N * N * 4 || !BitConverter.IsLittleEndian)
                throw new InvalidDataException("Expected 1001 squared float32 LE");
            var h = new float[N * N];
            Buffer.BlockCopy(bytes, 0, h, 0, bytes.Length);
            foreach (float y in h)
                if (!(y >= -4 && y <= 35)) throw new InvalidDataException("Invalid elevation");
            return h;
        }

        internal static Mesh BuildSector(float[] h, int col, int row)
        {
            var vertices = new Vector3[Side * Side];
            var normals = new Vector3[vertices.Length];
            var indices = new List<int>(Sector * Sector * 6);
            for (int v = 0; v < Side; v++)
            for (int u = 0; u < Side; u++)
            {
                int i = col * Sector + u, j = row * Sector + v, k = j * N + i, a = v * Side + u;
                int x = X0 + Step * i, z = Z0 + Step * j;
                vertices[a] = new Vector3(x, h[k], z);
                // Central differences on global indices keep normals identical across seams.
                int l = i > 0 ? k - 1 : k, r = i < N - 1 ? k + 1 : k;
                int d = j > 0 ? k - N : k, up = j < N - 1 ? k + N : k;
                normals[a] = new Vector3((h[l] - h[r]) / ((r - l) * Step), 1f,
                    (h[d] - h[up]) / ((up - d) / N * Step)).normalized;
                if (u == Sector || v == Sector) continue;
                // Cell min corner (x, z); omit every cell that touches the protected core.
                if (x >= -Hole && x < Hole && z >= -Hole && z < Hole) continue;
                indices.Add(a); indices.Add(a + Side); indices.Add(a + 1);
                indices.Add(a + 1); indices.Add(a + Side); indices.Add(a + Side + 1);
            }
            var mesh = new Mesh { name = $"P2B sector {col},{row}", vertices = vertices, normals = normals };
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
