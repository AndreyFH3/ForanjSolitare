#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using Unity.Profiling;
using UnityEngine;

namespace Solitaire.Bootstrap
{
    // One report per scene session. No Canvas overlay or per-frame file writes.
    public sealed class BatchLog : IDisposable
    {
        [Serializable]
        public struct Run
        {
            public int firstFrame;
            public int batches;
            public int peakFrame;
            public int level;
        }

        [Serializable]
        public sealed class Report : Metrics
        {
            public string startedUtc;
            public bool editor;
            public int seed;
            public Metrics drawCalls;
        }

        [Serializable]
        public class Metrics
        {
            public int limit = 5;
            public string status;
            public int samples;
            public int lastFrame;
            public int peak;
            public bool compacted;
            public int framesOverLimit;
            public int startupFrames = 2;
            public int peakAfterStartup;
            public int framesOverLimitAfterStartup;
            public List<Run> changes = new List<Run>();
        }

        const string RecordKey = "Solitaire.BatchLog.Recording";
        static bool enabled = UnityEditor.SessionState.GetBool(RecordKey, false);
        public static bool Enabled
        {
            get => enabled;
            set
            {
                if (value == enabled) return;
                enabled = value;
                UnityEditor.SessionState.SetBool(RecordKey, value);
            }
        }

        public static Report Active { get; private set; }

        readonly Report report = new Report();
        readonly string file;
        ProfilerRecorder recorder;
        ProfilerRecorder draws;
        bool disposed;

        public BatchLog(int seed)
        {
            var now = DateTime.UtcNow;
            report.startedUtc = now.ToString("O");
            report.editor = UnityEngine.Application.isEditor;
            report.seed = seed;
            file = Path.Combine(UnityEngine.Application.persistentDataPath, "BatchLogs",
                now.ToString("yyyyMMdd-HHmmss-fffffff") + ".json");
            recorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            if (!recorder.Valid)
            {
                recorder.Dispose();
                recorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Total Batches Count");
            }
            report.drawCalls = new Metrics();
            draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            Active = report;
            Debug.Log("[BatchLog] " + file);
        }

        public void Sample()
        {
            if (disposed) return;
            Sample(report, recorder);
            Sample(report.drawCalls, draws);
        }

        static void Sample(Metrics report, ProfilerRecorder recorder)
        {
            if (!recorder.Valid || recorder.Count == 0) return;
            int frame = Time.frameCount - 1;
            int batches = (int)recorder.LastValue;
            Append(report, frame, batches);
        }

        // Merge equal-sized groups of changes, leaving the newest 512 untouched.
        static void Compact(Metrics report)
        {
            var runs = report.changes;
            int write = 0;
            int count = runs.Count;
            for (int i = 0; i < count; i++)
            {
                var a = runs[i];
                if (i + 1 < count - 512 && a.level == runs[i + 1].level)
                {
                    var b = runs[++i];
                    if (b.batches > a.batches)
                    {
                        a.batches = b.batches;
                        a.peakFrame = b.peakFrame;
                    }
                    a.level++;
                }
                runs[write++] = a;
            }
            runs.RemoveRange(write, count - write);
            report.compacted = true;
        }

        internal static void Append(Metrics report, int frame, int batches)
        {
            if (report.samples > 0 && frame <= report.lastFrame) return;
            var runs = report.changes;
            if (runs.Count == 0 || runs[runs.Count - 1].batches != batches || frame != report.lastFrame + 1)
            {
                if (runs.Count == 8192) Compact(report);
                runs.Add(new Run { firstFrame = frame, batches = batches, peakFrame = frame });
            }
            report.lastFrame = frame;
            report.samples++;
            if (frame > report.startupFrames)
            {
                report.peakAfterStartup = Math.Max(report.peakAfterStartup, batches);
                if (batches > report.limit) report.framesOverLimitAfterStartup++;
            }
            report.peak = Math.Max(report.peak, batches);
            if (batches > report.limit) report.framesOverLimit++;
        }

        public void Save()
        {
            if (disposed) return;
            SetStatus(report, recorder);
            SetStatus(report.drawCalls, draws);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, JsonUtility.ToJson(report));
                Debug.Log($"[BatchLog] Batches {report.peak} ({report.status}), Draw Calls {report.drawCalls.peak} ({report.drawCalls.status}). {file}");
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning("[BatchLog] " + error.Message);
            }
        }

        static void SetStatus(Metrics report, ProfilerRecorder recorder)
        {
            report.status = !recorder.Valid ? "unavailable" : report.peak == 0 ? "no_render_data" :
                report.framesOverLimit > 0 ? "over_limit" : "within_limit";
        }

        public void Dispose()
        {
            if (disposed) return;
            Save();
            recorder.Dispose();
            draws.Dispose();
            if (Active == report) Active = null;
            disposed = true;
        }
    }
}
#endif
