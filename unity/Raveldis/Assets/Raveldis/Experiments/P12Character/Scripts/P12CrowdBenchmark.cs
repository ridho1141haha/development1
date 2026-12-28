using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;

namespace Raveldis.Experiments.P12Character
{
    /// <summary>
    /// Batch C: Real skinned-mesh crowd benchmark (1, 5, 10, 20, 30, 50 CHR_Human_Prototype).
    /// Measures Animator Disabled vs Animator Active at 1600x900 on D3D11.
    /// </summary>
    public sealed class P12CrowdBenchmark : MonoBehaviour
    {
        public GameObject characterPrefab;
        public string outCsv;

        private readonly int[] counts = { 1, 5, 10, 20, 30, 50 };
        private readonly List<GameObject> spawned = new List<GameObject>();
        private readonly List<string> rows = new List<string>
        {
            "id,count,mode,avg_fps,p50_ms,p95_ms,p99_ms,worst_ms,draw_calls,batches,triangles,smr_count,animators_active,total_alloc_mb"
        };
        private float[] frameBuf = new float[4096];
        private int frameCount;

        private ProfilerRecorder drawRec, batchRec, triRec;
        private int stageIdx = -1;
        private bool activeAnim;
        private float timer;
        private bool warming = true;
        private const float WarmupSec = 3.0f;
        private const float MeasureSec = 6.0f;

        void Start()
        {
            Time.captureFramerate = 0;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Application.runInBackground = true;
            if (string.IsNullOrWhiteSpace(outCsv))
                outCsv = Raveldis.P1.Diagnostics.RaveldisPathUtility.GetLocalOutputPath(@"Reports\P1.2-005-Final\benchmark\char-perf-crowd.csv");
            else
                Directory.CreateDirectory(Path.GetDirectoryName(outCsv));

            drawRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            batchRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            triRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");

            NextStage();
        }

        void OnDestroy()
        {
            drawRec.Dispose();
            batchRec.Dispose();
            triRec.Dispose();
        }

        private void ClearSpawned()
        {
            for (int i = 0; i < spawned.Count; i++)
                if (spawned[i] != null) Destroy(spawned[i]);
            spawned.Clear();
        }

        private void NextStage()
        {
            ClearSpawned();
            stageIdx++;
            int totalStages = counts.Length * 2;
            if (stageIdx >= totalStages)
            {
                File.WriteAllLines(outCsv, rows);
                Debug.Log($"[RAVELDIS_CROWD] COMPLETE -> {outCsv}");
                Application.Quit(0);
                return;
            }

            int count = counts[stageIdx / 2];
            activeAnim = (stageIdx % 2) == 1;
            int cols = Mathf.CeilToInt(Mathf.Sqrt(count));
            float spacing = 1.6f;

            for (int i = 0; i < count; i++)
            {
                int cx = i % cols;
                int cz = i / cols;
                Vector3 pos = new Vector3((cx - (cols - 1) * 0.5f) * spacing, 0f, cz * spacing);
                var go = Instantiate(characterPrefab, pos, Quaternion.Euler(0f, 180f, 0f));
                var anim = go.GetComponent<Animator>();
                if (anim != null)
                {
                    anim.applyRootMotion = false;
                    anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    anim.enabled = activeAnim;
                    if (activeAnim)
                        anim.SetFloat("Speed", (i % 3 == 0) ? 0f : (i % 3 == 1 ? 1.8f : 4.7f));
                }
                spawned.Add(go);
            }

            timer = 0f;
            warming = true;
            frameCount = 0;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            timer += dt;

            if (warming)
            {
                if (timer >= WarmupSec) { warming = false; timer = 0f; frameCount = 0; }
                return;
            }

            if (frameCount < frameBuf.Length)
                frameBuf[frameCount++] = dt * 1000f;

            if (timer >= MeasureSec)
            {
                RecordStage();
                NextStage();
            }
        }

        private void RecordStage()
        {
            int count = counts[stageIdx / 2];
            string mode = activeAnim ? "SkinnedAnimated" : "SkinnedIdleNoAnim";
            string id = $"CP-{(stageIdx / 2) + 1:00}";
            Array.Sort(frameBuf, 0, frameCount);
            float sum = 0f;
            for (int i = 0; i < frameCount; i++) sum += frameBuf[i];
            float avgMs = frameCount > 0 ? sum / frameCount : 0f;
            float avgFps = avgMs > 0f ? 1000f / avgMs : 0f;
            float p50 = Pct(0.50f), p95 = Pct(0.95f), p99 = Pct(0.99f);
            float worst = frameCount > 0 ? frameBuf[frameCount - 1] : 0f;
            long dc = drawRec.Valid ? drawRec.LastValue : -1;
            long bc = batchRec.Valid ? batchRec.LastValue : -1;
            long tris = triRec.Valid ? triRec.LastValue : -1;
            float allocMb = Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f);
            int smrCount = count * 15;
            int animActive = activeAnim ? count : 0;

            string line = string.Format(CultureInfo.InvariantCulture,
                "{0},{1},{2},{3:F2},{4:F3},{5:F3},{6:F3},{7:F3},{8},{9},{10},{11},{12},{13:F2}",
                id, count, mode, avgFps, p50, p95, p99, worst, dc, bc, tris, smrCount, animActive, allocMb);
            rows.Add(line);
            Debug.Log("[RAVELDIS_CROWD] " + line);
        }

        private float Pct(float p)
        {
            if (frameCount == 0) return 0f;
            int idx = Mathf.Clamp(Mathf.RoundToInt((frameCount - 1) * p), 0, frameCount - 1);
            return frameBuf[idx];
        }
    }
}
