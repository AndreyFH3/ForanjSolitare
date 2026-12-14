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
        public struct StartupReading
        {
            public int frame;
            public long defaultDraws;
            public long[] rawDraws;
        }

        [Serializable]
        public sealed class Report : Metrics
        {
            public string startedUtc;
            public bool editor;
            public int seed;
            public Metrics drawCalls;
            public List<StartupReading> startupReadings = new List<StartupReading>(8);
        }

        [Serializable]
        public class Metrics
        {
            public int limit = 5;
            public string status;
            public int samples;
            public int multipleSampleFrames;
            public int bufferLimitHits;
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
                if (!value) ConfigurePause(false, PauseThreshold);
                UnityEditor.SessionState.SetBool(RecordKey, value);
            }
        }

        const string PauseKey = "Solitaire.BatchLog.Pause";
        const string ThresholdKey = "Solitaire.BatchLog.Threshold";
        public static bool PauseOnExcess { get; private set; } = UnityEditor.SessionState.GetBool(PauseKey, false);
        public static int PauseThreshold { get; private set; } = UnityEditor.SessionState.GetInt(ThresholdKey, 5);
        static int pauseRevision;
        int seenRevision;
        const int RecoveryFrames = 3;
        int recoveryRemaining;

        public static void ConfigurePause(bool pause, int threshold)
        {
            threshold = Math.Max(0, threshold);
            if (pause == PauseOnExcess && threshold == PauseThreshold) return;
            PauseOnExcess = pause;
            PauseThreshold = threshold;
            if (pause) Enabled = true;
            UnityEditor.SessionState.SetBool(PauseKey, pause);
            UnityEditor.SessionState.SetInt(ThresholdKey, threshold);
            pauseRevision++;
        }

        public static Report Active { get; private set; }

        readonly Report report = new Report();
        readonly string file;
        const int Capacity = 64;
        readonly List<ProfilerRecorderSample> readings = new List<ProfilerRecorderSample>(Capacity);

        // These counters already contain totals. Keep individual readings for peak detection.
        static ProfilerRecorder StartCounter(string name) =>
            ProfilerRecorder.StartNew(ProfilerCategory.Render, name, Capacity,
                ProfilerRecorderOptions.WrapAroundWhenCapacityReached);

        ProfilerRecorder recorder;
        ProfilerRecorder draws;
        ProfilerRecorder startupDefault;
        bool disposed;

        public BatchLog(int seed)
        {
            var now = DateTime.UtcNow;
            report.startedUtc = now.ToString("O");
            report.editor = UnityEngine.Application.isEditor;
            report.seed = seed;
            file = Path.Combine(UnityEngine.Application.persistentDataPath, "BatchLogs",
                now.ToString("yyyyMMdd-HHmmss-fffffff") + ".json");
            recorder = StartCounter("Batches Count");
            if (!recorder.Valid)
            {
                recorder.Dispose();
                recorder = StartCounter("Total Batches Count");
            }
            report.drawCalls = new Metrics();
            draws = StartCounter("Draw Calls Count");
            startupDefault = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            Active = report;
            Debug.Log("[BatchLog] " + file);
        }

        public void Sample()
        {
            if (disposed) return;
            Sample(report, recorder);
            int peak = Sample(report.drawCalls, draws);
            if (startupDefault.Valid)
            {
                if (report.startupReadings.Count < 8)
                {
                    var raw = new long[readings.Count];
                    for (int i = 0; i < raw.Length; i++) raw[i] = readings[i].Value;
                    report.startupReadings.Add(new StartupReading
                    {
                        frame = Time.frameCount - 1,
                        defaultDraws = startupDefault.Count > 0 ? startupDefault.LastValue : -1,
                        rawDraws = raw
                    });
                }
                else startupDefault.Dispose();
            }
            if (!PauseOnExcess || peak < 0) return;
            if (seenRevision != pauseRevision)
            {
                recoveryRemaining = 0;
                seenRevision = pauseRevision;
            }

            // Resuming the editor can briefly interrupt the render counters.
            if (peak <= PauseThreshold)
            {
                if (recoveryRemaining > 0) recoveryRemaining--;
                return;
            }
            bool armed = recoveryRemaining == 0;
            recoveryRemaining = RecoveryFrames;
            if (!armed) return;

            Debug.Log($"[BatchLog] Draw Calls {peak} > {PauseThreshold}, frame {report.drawCalls.lastFrame}, seed {report.seed}");
            UnityEditor.EditorApplication.isPaused = true;
        }

        int Sample(Metrics report, ProfilerRecorder recorder)
        {
            readings.Clear();
            if (!recorder.Valid) return -1;
            recorder.CopyTo(readings, true);
            if (readings.Count == 0) return -1;
            if (readings.Count > 1) report.multipleSampleFrames++;
            if (readings.Count == Capacity) report.bufferLimitHits++;

            int peak = 0;
            foreach (var reading in readings)
                peak = Math.Max(peak, (int)reading.Value);
            Append(report, Time.frameCount - 1, peak);
            return peak;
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
            if (startupDefault.Valid) startupDefault.Dispose();
            if (Active == report) Active = null;
            disposed = true;
        }
    }
}
#endif
