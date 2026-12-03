using System;
using System.Collections.Generic;
using RHK.Application.Contracts;
using RHK.Core;
using UnityEngine;
using UnityEngine.Profiling;

namespace RHK.Presentation
{
    /// <summary>Local render-loop evidence only; not a physical-present or VM acceptance counter.</summary>
    public sealed class GamePerformanceSampler
    {
        [Serializable] private sealed class Result
        {
            public string kind = "G3 local Unity render-loop sample; not VM/display-present acceptance";
            public string unity, platform, cpu, gpu;
            public string buildGuid, catalog, scenario = "first-shift technical demand v1; full unpaused 240s required";
            public int shiftNumber = 1, timestampRoundingDigits = 6;
            public uint seed;
            public bool developmentBuild, complete240SecondWindow;
            public int beginFrame, endFrame;
            public int systemMemoryMB, width, height, frames, ticks, secondsAtLeast30, totalSeconds;
            public double wallSeconds, averageFPS;
            public bool uninterrupted;
            public long peakAllocatedBytes, peakReservedBytes;
            public int[] framesPerSecond;
            public double[] renderFrameElapsedSeconds;
            public int[] renderFrameSecondIndices;
        }
        private Result result;
        private double start;
        private long attempt = -1;
        private bool finished;
        private int observedFrame = -1;
        private readonly List<double> timestamps = new List<double>();
        private readonly List<int> secondIndices = new List<int>();
        public string LastJson { get; private set; }
        public void Observe(ShiftSnapshot snapshot, string scenarioVersion = null, int shiftNumber = 1)
        {
            if (snapshot == null) return;
            if (observedFrame == Time.frameCount) return;
            observedFrame = Time.frameCount;
            if (attempt != snapshot.AttemptId)
            { attempt = snapshot.AttemptId; result = null; finished = false; LastJson = null; timestamps.Clear(); secondIndices.Clear(); }
            if (finished || snapshot.Phase == ShiftPhase.Preparation) return;
            if (result == null && snapshot.Phase != ShiftPhase.Running) return;
            if (result == null)
            {
                start = Time.realtimeSinceStartupAsDouble;
                result = new Result { unity = UnityEngine.Application.unityVersion, platform = UnityEngine.Application.platform.ToString(),
                    cpu = SystemInfo.processorType, gpu = SystemInfo.graphicsDeviceName, systemMemoryMB = SystemInfo.systemMemorySize,
                    buildGuid = UnityEngine.Application.buildGUID, developmentBuild = Debug.isDebugBuild, catalog = snapshot.Version, seed = snapshot.Seed, beginFrame = Time.frameCount,
                    width = Screen.width, height = Screen.height, uninterrupted = snapshot.Tick <= 1,
                    framesPerSecond = new int[240] };
                result.shiftNumber = shiftNumber;
                if (scenarioVersion != null)
                { result.kind = "G4 local Unity render-loop sample; not VM/display-present acceptance"; result.scenario = scenarioVersion; }
            }
            double elapsed = Time.realtimeSinceStartupAsDouble - start;
            if (snapshot.PauseReasons != PauseReason.None || !UnityEngine.Application.isFocused || Screen.width != result.width || Screen.height != result.height) result.uninterrupted = false;
            if (snapshot.Phase != ShiftPhase.Closed)
            {
                result.frames++;
                timestamps.Add(Math.Round(elapsed, 6));
                int second = (int)Math.Floor(elapsed);
                // Preserve the actual classification before timestamp display rounding.
                secondIndices.Add(second);
                if (second >= 0 && second < result.framesPerSecond.Length) result.framesPerSecond[second]++;
                result.peakAllocatedBytes = Math.Max(result.peakAllocatedBytes, Profiler.GetTotalAllocatedMemoryLong());
                result.peakReservedBytes = Math.Max(result.peakReservedBytes, Profiler.GetTotalReservedMemoryLong());
                return;
            }
            result.ticks = snapshot.Tick; result.wallSeconds = elapsed;
            result.averageFPS = elapsed > 0 ? result.frames / elapsed : 0;
            result.totalSeconds = (int)Math.Floor(elapsed);
            result.endFrame = Time.frameCount; result.renderFrameElapsedSeconds = timestamps.ToArray();
            result.renderFrameSecondIndices = secondIndices.ToArray();
            result.complete240SecondWindow = result.uninterrupted && snapshot.Tick == 2400 && elapsed >= 240;
            foreach (int frames in result.framesPerSecond) if (frames >= 30) result.secondsAtLeast30++;
            finished = true; LastJson = JsonUtility.ToJson(result);
            // Browser console transports may truncate individual messages. Preserve
            // the complete frame journal in bounded, numbered diagnostic records.
            const int chunkLength = 5000;
            int parts = (LastJson.Length + chunkLength - 1) / chunkLength;
            string key = result.buildGuid + ":" + attempt;
            string prefix = scenarioVersion == null ? "G3_LOCAL_PERFORMANCE" : "G4_LOCAL_PERFORMANCE";
            for (int part = 0; part < parts; part++)
            {
                int offset = part * chunkLength;
                Debug.Log(prefix + "_PART " + key + " " + (part + 1) + "/" + parts + " " + LastJson.Substring(offset, Math.Min(chunkLength, LastJson.Length - offset)));
            }
            Debug.Log(prefix + "_END " + key + " " + parts + " " + LastJson.Length);
        }
    }
}
