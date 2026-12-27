using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;

namespace Raveldis.P1.Diagnostics
{
    public struct MemoryCheckpoint
    {
        public string Label;
        public float ElapsedSeconds;
        public long TotalAllocatedBytes;
        public long TotalReservedBytes;
        public long MonoUsedBytes;
        public long GcAllocPerFrameBytes;
        public int GcGen0;
        public int GcGen1;
        public int GcGen2;
        public int GameObjectCount;
        public long MainThreadNs;
        public long RenderThreadNs;
        public long GpuFrameNs;
        public long DrawCalls;
        public long Batches;
        public long SetPassCalls;
        public long Triangles;
        public long Vertices;
        public bool MainValid;
        public bool RenderValid;
        public bool GpuValid;
        public bool DrawValid;
        public bool BatchValid;
        public bool SetPassValid;
        public bool TriValid;
        public bool VertValid;
        public bool GcAllocValid;
    }

    /// <summary>
    /// Pengambil sampel memori & profiler counters Unity (menggunakan UNAVAILABLE jika counter tidak didukung).
    /// Tidak pernah memanggil GC.Collect() atau alokasi besar per frame.
    /// </summary>
    public sealed class MemorySampler : IDisposable
    {
        private ProfilerRecorder mainThreadRec;
        private ProfilerRecorder renderThreadRec;
        private ProfilerRecorder gpuFrameRec;
        private ProfilerRecorder drawCallsRec;
        private ProfilerRecorder batchesRec;
        private ProfilerRecorder setPassRec;
        private ProfilerRecorder trianglesRec;
        private ProfilerRecorder verticesRec;
        private ProfilerRecorder gcAllocRec;

        public readonly List<MemoryCheckpoint> Checkpoints = new List<MemoryCheckpoint>(16);

        public void Start()
        {
            Checkpoints.Clear();
            mainThreadRec = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
            renderThreadRec = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Render Thread", 15);
            gpuFrameRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "GPU Frame Time", 15);
            drawCallsRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            batchesRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            setPassRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            trianglesRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            verticesRec = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Vertices Count");
            gcAllocRec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        }

        public MemoryCheckpoint Capture(string label, float elapsedSeconds)
        {
            var cp = new MemoryCheckpoint
            {
                Label = label,
                ElapsedSeconds = elapsedSeconds,
                TotalAllocatedBytes = Profiler.GetTotalAllocatedMemoryLong(),
                TotalReservedBytes = Profiler.GetTotalReservedMemoryLong(),
                MonoUsedBytes = Profiler.GetMonoUsedSizeLong(),
                GcGen0 = GC.CollectionCount(0),
                GcGen1 = GC.CollectionCount(1),
                GcGen2 = GC.CollectionCount(2),
                GameObjectCount = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Length,

                MainValid = mainThreadRec.Valid,
                MainThreadNs = mainThreadRec.Valid ? mainThreadRec.LastValue : -1,
                RenderValid = renderThreadRec.Valid,
                RenderThreadNs = renderThreadRec.Valid ? renderThreadRec.LastValue : -1,
                GpuValid = gpuFrameRec.Valid,
                GpuFrameNs = gpuFrameRec.Valid ? gpuFrameRec.LastValue : -1,
                DrawValid = drawCallsRec.Valid,
                DrawCalls = drawCallsRec.Valid ? drawCallsRec.LastValue : -1,
                BatchValid = batchesRec.Valid,
                Batches = batchesRec.Valid ? batchesRec.LastValue : -1,
                SetPassValid = setPassRec.Valid,
                SetPassCalls = setPassRec.Valid ? setPassRec.LastValue : -1,
                TriValid = trianglesRec.Valid,
                Triangles = trianglesRec.Valid ? trianglesRec.LastValue : -1,
                VertValid = verticesRec.Valid,
                Vertices = verticesRec.Valid ? verticesRec.LastValue : -1,
                GcAllocValid = gcAllocRec.Valid,
                GcAllocPerFrameBytes = gcAllocRec.Valid ? gcAllocRec.LastValue : -1
            };

            Checkpoints.Add(cp);
            return cp;
        }

        public void Dispose()
        {
            mainThreadRec.Dispose();
            renderThreadRec.Dispose();
            gpuFrameRec.Dispose();
            drawCallsRec.Dispose();
            batchesRec.Dispose();
            setPassRec.Dispose();
            trianglesRec.Dispose();
            verticesRec.Dispose();
            gcAllocRec.Dispose();
        }
    }
}
