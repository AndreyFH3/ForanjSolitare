using System;
using System.Collections.Generic;
using System.IO;
using Solitaire.Bootstrap;
using UnityEditor;
using UnityEngine;

namespace Solitaire.Editor
{
    public sealed class BatchLogWindow : EditorWindow
    {
        readonly List<BatchLog.Report> reports = new List<BatchLog.Report>();
        Vector2 scroll;
        int source;
        int skipped;
        const int PageSize = 10;
        int page;
        int pages;
        static string Folder => Path.Combine(UnityEngine.Application.persistentDataPath, "BatchLogs");

        [MenuItem("Tools/Solitaire/Draw Calls")]
        static void Open() => GetWindow<BatchLogWindow>("Draw Calls");

        string selected;
        int metric;
        int range;
        BatchLog.Report live;

        void OnEnable()
        {
            wantsMouseMove = true;
            Reload();
        }

        void OnInspectorUpdate()
        {
            if (live != BatchLog.Active)
            {
                live = BatchLog.Active;
                page = 0;
                selected = null;
                if (live != null) { source = 0; metric = 0; }
                Reload();
                Repaint();
            }
            if (live != null) Repaint();
        }
        void OnFocus() => Reload();

        void Reload()
        {
            reports.Clear();
            skipped = 0;
            pages = 1;
            try
            {
                if (!Directory.Exists(Folder)) return;
                var files = Directory.GetFiles(Folder, "*.json");
                Array.Sort(files, StringComparer.Ordinal);
                pages = Math.Max(1, (files.Length + PageSize - 1) / PageSize);
                page = Mathf.Clamp(page, 0, pages - 1);
                int end = files.Length - page * PageSize;
                for (int i = end - 1; i >= Math.Max(0, end - PageSize); i--)
                {
                    try
                    {
                        var report = JsonUtility.FromJson<BatchLog.Report>(File.ReadAllText(files[i]));
                        if (string.IsNullOrEmpty(report?.startedUtc)) skipped++;
                        else reports.Add(report);
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
                    {
                        skipped++;
                    }
                }
                reports.Sort((a, b) => string.CompareOrdinal(b.startedUtc, a.startedUtc));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning(e.Message);
                skipped++;
            }
        }

        void OnGUI()
        {
            EditorGUILayout.BeginHorizontal();
            BatchLog.Enabled = GUILayout.Toggle(BatchLog.Enabled, "Record", EditorStyles.toolbarButton, GUILayout.Width(62));
            int filter = GUILayout.Toolbar(source, new[] { "All", "Player (archive)", "Editor" });
            if (filter != source) { source = filter; selected = null; }
            if (GUILayout.Button("Refresh")) Reload();
            if (GUILayout.Button("Folder") && Directory.Exists(Folder)) EditorUtility.RevealInFinder(Folder);
            EditorGUILayout.EndHorizontal();
            if (skipped > 0) EditorGUILayout.HelpBox($"Unreadable reports or folder ({skipped})", MessageType.Warning);
            EditorGUILayout.BeginHorizontal();
            bool pause = GUILayout.Toggle(BatchLog.PauseOnExcess, "Pause when Draw Calls >", GUILayout.ExpandWidth(false));
            int threshold = EditorGUILayout.IntField(BatchLog.PauseThreshold, GUILayout.Width(72));
            EditorGUILayout.EndHorizontal();
            BatchLog.ConfigurePause(pause, threshold);
            EditorGUILayout.LabelField("Report limit ≤ 5   •   Startup includes frames 1–2", EditorStyles.boldLabel);
            var active = source == 1 ? null : live;
            var current = reports.Find(r => r.startedUtc == selected && Visible(r))
                          ?? active ?? reports.Find(Visible);
            if (current != null)
            {
                GUILayout.Label($"{(current == active ? "LIVE" : "Saved")}    {current.startedUtc.Split('.')[0]} UTC    seed {current.seed}", EditorStyles.boldLabel);
                EditorGUILayout.BeginHorizontal();
                metric = GUILayout.Toolbar(metric, new[] { "Draw Calls", "Batches" });
                range = GUILayout.Toolbar(range, new[] { "Full run", "Last 300" });
                EditorGUILayout.EndHorizontal();
                Graph(metric == 0 ? current.drawCalls : current);
            }
            if (active != null && current != active && GUILayout.Button("Return to live")) selected = null;
            if (pages > 1)
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Newer") && page > 0) { page--; Reload(); }
                GUILayout.Label($"Archive {page + 1}/{pages}");
                if (GUILayout.Button("Older") && page + 1 < pages) { page++; Reload(); }
                EditorGUILayout.EndHorizontal();
            }
            scroll = EditorGUILayout.BeginScrollView(scroll);
            bool any = false;
            foreach (var r in reports)
            {
                if (!Visible(r) || r.startedUtc == active?.startedUtc) continue;
                any = true;
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                if (GUILayout.Button($"{r.startedUtc.Replace("T", " ").Split('.')[0]} UTC    {(r.editor ? "Editor" : "Player")}    seed {r.seed}", EditorStyles.toolbarButton)) selected = r.startedUtc;
                Row("Draw Calls", r.drawCalls);
                Row("Batches", r);
                EditorGUILayout.EndVertical();
            }
            if (!any && active == null) GUILayout.Label("No saved sessions. Stop Play Mode, then refresh.");
            EditorGUILayout.EndScrollView();
        }

        bool Visible(BatchLog.Report r) => source == 0 || r.editor == (source == 2);

        void Graph(BatchLog.Metrics data)
        {
            if (data?.changes == null || data.changes.Count == 0 || data.peak <= 0)
            {
                EditorGUILayout.HelpBox(metric == 0 ? "No Draw Calls data. Check Batches for older reports." : "No Batches data.", MessageType.Info);
                return;
            }

            if (data.compacted && range == 0) GUILayout.Label("Older intervals show maxima. Last 300 is exact.", EditorStyles.miniLabel);
            var runs = data.changes;
            int last = data.lastFrame;
            int first = Math.Max(runs[0].firstFrame, range == 0 ? 0 : last - 299);
            int count = last - first + 1;
            if (count <= 0) return;
            var box = GUILayoutUtility.GetRect(100, 145, GUILayout.ExpandWidth(true));
            var plot = new Rect(box.x + 38, box.y + 10, Mathf.Max(1, box.width - 44), box.height - 20);
            int width = Mathf.Max(1, Mathf.FloorToInt(plot.width));
            if (Event.current.type == EventType.MouseMove) Repaint();
            var mouse = Event.current.mousePosition;
            int cursor = plot.Contains(mouse) ? Mathf.Clamp((int)(mouse.x - plot.x), 0, width - 1) : width - 1;

            // Keep the highest sample and its frame in each horizontal pixel.
            if (values.Length != width)
            {
                values = new int[width];
                frames = new int[width];
            }
            int index = runs.Count - 1;
            if (first == runs[0].firstFrame) index = 0;
            while (index > 0 && runs[index].firstFrame > first) index--;
            int top = 7;
            for (int x = 0; x < width; x++)
            {
                int start = first + (int)((long)x * count / width);
                int end = first + (int)((long)(x + 1) * count / width);
                while (index + 1 < runs.Count && runs[index + 1].firstFrame <= start) index++;
                values[x] = runs[index].batches;
                frames[x] = runs[index].level > 0 ? runs[index].peakFrame : start;
                while (index + 1 < runs.Count && runs[index + 1].firstFrame < end)
                {
                    var run = runs[++index];
                    if (run.batches <= values[x]) continue;
                    values[x] = run.batches;
                    frames[x] = run.level > 0 ? run.peakFrame : run.firstFrame;
                }
                top = Math.Max(top, values[x]);
            }

            float Y(int value) => plot.yMax - value * plot.height / top;
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(plot, new Color(.09f, .11f, .14f));
                var normal = new Color(.18f, .78f, .72f);
                var high = new Color(1f, .32f, .2f);
                for (int x = 0; x < width;)
                {
                    int start = x;
                    int value = values[x++];
                    while (x < width && values[x] == value) x++;
                    float y = Y(value);
                    var color = value > 5 ? high : normal;
                    EditorGUI.DrawRect(new Rect(plot.x + start, y, x - start, plot.yMax - y), color * new Color(1, 1, 1, .32f));
                    EditorGUI.DrawRect(new Rect(plot.x + start, y - 1, x - start, 2), color);
                }
                for (int x = 0; x < width; x += 8)
                    EditorGUI.DrawRect(new Rect(plot.x + x, Y(5), 4, 1), Color.yellow);
                EditorGUI.DrawRect(new Rect(plot.x + cursor, plot.y, 1, plot.height), new Color(1, 1, 1, .5f));
            }
            GUI.Label(new Rect(box.x, plot.y - 9, 38, 19), top.ToString());
            GUI.Label(new Rect(box.x, Y(5) - 9, 38, 19), "5");
            GUILayout.Label($"Frames {first}–{last}    •    Frame {frames[cursor]} = {values[cursor]}    •    Run peak {data.peak}    •    >5   {data.framesOverLimit}/{data.samples}", EditorStyles.wordWrappedLabel);
        }

        int[] values = Array.Empty<int>();
        int[] frames = Array.Empty<int>();

        static void Row(string name, BatchLog.Metrics data)
        {
            if (data == null || string.IsNullOrEmpty(data.status) || data.peak <= 0)
            {
                GUILayout.Label(name + "    —    " + (string.IsNullOrEmpty(data?.status) ? "not recorded" : data.status));
                return;
            }

            int peakFrame = -1;
            int later = data.peakAfterStartup;
            int end = data.lastFrame;
            if (data.changes != null)
                for (int i = data.changes.Count - 1; i >= 0; i--)
                {
                    var run = data.changes[i];
                    if (run.batches == data.peak) peakFrame = run.level > 0 ? run.peakFrame : run.firstFrame;
                    if (end > 2 && data.startupFrames == 0)
                        later = Math.Max(later, run.batches);
                    end = run.firstFrame - 1;
                }

            var rect = GUILayoutUtility.GetRect(320, 21, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(new Rect(rect.x, rect.y + 2, 4, 17),
                data.peak > 5 ? new Color(1f, .32f, .2f) : new Color(.2f, .75f, .45f));
            rect.xMin += 10;
            GUI.Label(rect, $"{name}    peak {data.peak} @ frame {peakFrame}    •    >5   {data.framesOverLimit}/{data.samples}");
            GUILayout.Label($"    After frame 2    peak {(later > 0 ? later.ToString() : "—")}");
        }
    }
}
