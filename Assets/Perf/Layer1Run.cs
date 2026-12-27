using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using VContainer.Unity;

namespace Layer1Perf
{
    public sealed class Layer1Run : IDisposable
    {
        static readonly string[] MarkerNames = { "Spawn", "CreateScope", "Build", "BeginUse", "End", "SceneStart" };
        static readonly string[] Arguments = Environment.GetCommandLineArgs();
        readonly DateTimeOffset started = DateTimeOffset.Now;
        readonly List<(long ns, long gc)> samples;
        readonly List<float> frameMs = new(3000);
        // 先行 B6: 使用の終わり（End → プールへ返却・再 Injection、または破棄）1 回ごとの時間と割当。--layer1-segments 1 のときだけ入る。
        readonly List<(long ns, long gc)> ends = new();
        readonly List<string> errors = new();
        readonly List<(string name, long value)> notes = new();
        readonly ProfilerRecorder[] recorders;
        readonly bool gcTrack;
        ProfilerRecorder frameGcBytes, frameGcCount;
        readonly List<long> gcFrameBytes = new(3300);
        readonly List<long> gcFrameCounts = new(3300);
        readonly long[] markerTimes = new long[MarkerNames.Length];
        readonly long[] markerCounts = new long[MarkerNames.Length];
        (long ns, long gc)? cold;
        public bool GcAvailable { get; }

        public Layer1Run(int capacity)
        {
            Application.runInBackground = true;
            samples = new(capacity);
            gcTrack = Arg("track") == "gc";
            if (gcTrack)
            {
                if (!UnityEngine.Debug.isDebugBuild || Application.isEditor)
                    throw new InvalidOperationException("Frame GC runs require a Development Player.");
                // These counters include the whole completed frame, not just the Spawn call.
                frameGcBytes = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
                frameGcCount = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocation In Frame Count", 1);
                return;
            }
            try
            {
                // A backend that always returns zero cannot distinguish unavailable from zero allocation.
                long before = GC.GetAllocatedBytesForCurrentThread();
                byte[] probe = new byte[1024];
                GcAvailable = GC.GetAllocatedBytesForCurrentThread() - before >= probe.Length;
                GC.KeepAlive(probe);
            }
            catch (NotSupportedException) { }
            catch (NotImplementedException) { }
            Profiler.enableBinaryLog = false;
            if (Arg("track", "main") != "markers") return;
            if (!Application.isEditor && !UnityEngine.Debug.isDebugBuild)
                throw new InvalidOperationException("Marker runs require the Editor or a Development Player.");
            recorders = new ProfilerRecorder[MarkerNames.Length];
            for (int i = 0; i < recorders.Length; i++)
            {
                // TODO(verify): Confirm marker availability and sums/counts on the first PC Development build.
                recorders[i] = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "SPELs-DIecast." + MarkerNames[i], 1,
                    ProfilerRecorderOptions.Default | ProfilerRecorderOptions.SumAllSamplesInFrame);
            }
        }

        public static string Arg(string name, string fallback = null)
        {
            int index = Array.IndexOf(Arguments, "--layer1-" + name);
            return index >= 0 && index + 1 < Arguments.Length ? Arguments[index + 1] : fallback;
        }

        public static int IntArg(string name, int fallback)
            => int.TryParse(Arg(name), NumberStyles.None, CultureInfo.InvariantCulture, out int value) ? value : fallback;

        public long Bytes() => GcAvailable ? GC.GetAllocatedBytesForCurrentThread() : -1;
        public void Error(string message) => errors.Add(message);

        // Follow-up values (claude-0045) written under "extra"; the analysis of the original matrix ignores them.
        public void Note(string name, long value) => notes.Add((name, value));

        public void Spawn(long ticks, long bytes, bool first, bool measured = true)
        {
            long ns = (long)Math.Round(ticks * (1e9 / Stopwatch.Frequency));
            if (first) cold = (ns, bytes);
            else if (measured) samples.Add((ns, bytes));
        }

        public void End(long ticks, long bytes) => ends.Add(((long)Math.Round(ticks * (1e9 / Stopwatch.Frequency)), bytes));

        public void Frame(float delta, bool measured)
        {
            if (measured) frameMs.Add(delta * 1000f);
            if (gcTrack && measured)
            {
                // Frame() is called after the measured workload frame has completed.
                // TODO(verify): Confirm both counter names and completed-frame alignment in IL2CPP.
                gcFrameBytes.Add(frameGcBytes.Valid && frameGcBytes.Count > 0 ? frameGcBytes.LastValue : -1);
                gcFrameCounts.Add(frameGcCount.Valid && frameGcCount.Count > 0 ? frameGcCount.LastValue : -1);
            }
            if (recorders == null) return;
            for (int i = 0; i < recorders.Length; i++)
            {
                if (recorders[i].Valid && recorders[i].Count > 0)
                {
                    ProfilerRecorderSample sample = recorders[i].GetSample(0);
                    markerTimes[i] += sample.Value;
                    markerCounts[i] += sample.Count;
                    recorders[i].Reset();
                }
            }
        }

        public void Finish(int warmup, string stage, IReadOnlyDictionary<string, int> objects,
            int? n = null, string r = null, int? p = null)
        {
            string mode = Application.isEditor ? "editor" : UnityEngine.Debug.isDebugBuild ? "player-dev" : "player-release";
            string measurement = Arg("measurement", "B");
            string version = Arg("version");
            string diag = Arg("diag", "na");
            int run = IntArg("run", 1);
            bool actualDiagnostics = VContainerSettings.DiagnosticsEnabled;
            if (mode != Arg("mode", mode)) Error("The actual build mode differs from the requested mode.");
            if (diag != "na" && actualDiagnostics != (diag == "on")) Error("The actual VContainer diagnostics differ from the request.");
            if (!cold.HasValue || samples.Count == 0) Error("The launch did not capture cold and measured Spawn calls.");
            if (objects.Count == 0) Error("The launch did not observe workload objects.");
            var markerJson = new List<string>();
            if (recorders != null)
            {
                for (int i = 0; i < recorders.Length; i++)
                {
                    string name = "SPELs-DIecast." + MarkerNames[i];
                    if (!recorders[i].Valid) Error("Unavailable ProfilerRecorder marker: " + name);
                    markerJson.Add(Q(name) + ":{\"count\":" + N(markerCounts[i]) + ",\"totalNs\":" + N(markerTimes[i]) + "}");
                }
            }
            if (gcTrack && (!frameGcBytes.Valid || !frameGcCount.Valid || gcFrameBytes.Count == 0 ||
                gcFrameBytes.Any(value => value < 0) || gcFrameCounts.Any(value => value < 0)))
                Error("Unavailable or incomplete frame GC counters.");
            string output = Arg("out");
            Directory.CreateDirectory(output);
            // A follow-up variant (gc/idle/regs) gets its own result file; the original matrix has no variant.
            string variant = Arg("variant");
            string suffix = string.IsNullOrEmpty(variant) ? "" : "-" + variant;
            string file = Path.Combine(output,
                $"{measurement}_{version}_{diag}_{stage}_N{N(n, "x")}_R{r ?? "x"}_P{N(p, "x")}{suffix}_run{run}.json");
            string temp = file + ".tmp";
            using (var writer = new StreamWriter(temp, false, new UTF8Encoding(false)))
            {
                writer.Write("{\"schema\":\"layer1-result/1\",\"measurement\":" + Q(measurement) + ",\"mode\":" + Q(mode));
                writer.Write(",\"condition\":{\"version\":" + Q(version) + ",\"diagnostics\":" + Q(diag) + ",\"stage\":" +
                    Q(stage) + ",\"n\":" + N(n) + ",\"r\":" + Q(r) + ",\"p\":" + N(p) + ",\"run\":" + N(run) +
                    ",\"variant\":" + Q(variant) + "}");
                WriteEnvironment(writer, diag == "na" ? "null" : actualDiagnostics ? "true" : "false");
                writer.Write(",\"cold\":");
                writer.Write(cold.HasValue ? "{\"ns\":" + N(cold.Value.ns) + ",\"gcBytes\":" + Gc(cold.Value.gc) + "}" : "null");
                writer.Write(",\"samples\":{\"ns\":[");
                WriteSamples(writer, false);
                writer.Write("],\"gcBytes\":[");
                WriteSamples(writer, true);
                writer.Write("]}");
                if (ends.Count > 0)
                {
                    writer.Write(",\"ends\":{\"ns\":[" + string.Join(",", ends.Select(e => N(e.ns))) + "],\"gcBytes\":[" +
                        string.Join(",", ends.Select(e => Gc(e.gc))) + "]}");
                }
                writer.Write(",\"frames\":{\"warmup\":" + N(warmup) + ",\"measured\":" + N(frameMs.Count) + ",\"frameMs\":[");
                writer.Write(string.Join(",", frameMs.Select(value => value.ToString("R", CultureInfo.InvariantCulture))));
                writer.Write("]},\"objects\":{\"total\":" + N(objects.Values.Sum()) + ",\"byName\":{");
                writer.Write(string.Join(",", objects.Select(pair => Q(pair.Key) + ":" + N(pair.Value))));
                writer.Write("}}");
                if (recorders != null) writer.Write(",\"markers\":{" + string.Join(",", markerJson) + "}");
                if (gcTrack)
                {
                    writer.Write(",\"gcFrames\":{\"unit\":\"whole-frame\",\"bytes\":[" +
                        string.Join(",", gcFrameBytes.Select(Gc)) + "],\"count\":[" +
                        string.Join(",", gcFrameCounts.Select(Gc)) + "]}");
                }
                if (notes.Count > 0)
                {
                    writer.Write(",\"extra\":{" + string.Join(",", notes.Select(note => Q(note.name) + ":" + N(note.value))) + "}");
                }
                writer.Write(",\"errors\":[" + string.Join(",", errors.Select(Q)) + "]}\n");
            }
            File.Move(temp, file);
        }

        void WriteEnvironment(StreamWriter writer, string diagnostics)
        {
#if ENABLE_IL2CPP
            const string backend = "il2cpp";
#else
            const string backend = "mono";
#endif
            writer.Write(",\"env\":{\"unity\":" + Q(Application.unityVersion) +
                ",\"scriptingBackend\":" + Q(backend) + ",\"cpu\":" + Q(Arg("cpu", SystemInfo.processorType)) +
                ",\"gpu\":" + Q(Arg("gpu", SystemInfo.graphicsDeviceName)) + ",\"powerPlan\":" + Q(Arg("power-plan")) +
                ",\"spelsHash\":" + Q(Arg("spels-hash")) + ",\"gameHash\":" + Q(Arg("game-hash")) +
                ",\"vcontainerDiagnostics\":" + diagnostics + ",\"args\":" + Q(string.Join(" ", Arguments)) +
                ",\"startedAt\":" + Q(started.ToString("o", CultureInfo.InvariantCulture)) + "}");
        }

        void WriteSamples(StreamWriter writer, bool allocation)
        {
            for (int i = 0; i < samples.Count; i++)
            {
                if (i != 0) writer.Write(',');
                writer.Write(allocation ? Gc(samples[i].gc) : N(samples[i].ns));
            }
        }

        static string N(long? value, string missing = "null") => value?.ToString(CultureInfo.InvariantCulture) ?? missing;
        static string Gc(long value) => value < 0 ? "null" : N(value);

        static string Q(string value)
        {
            if (value == null) return "null";
            var quoted = new StringBuilder("\"");
            foreach (char c in value)
            {
                if (c == '"') quoted.Append("\\\"");
                else if (c == '\\') quoted.Append("\\\\");
                else if (c < ' ') quoted.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else quoted.Append(c);
            }
            return quoted.Append('"').ToString();
        }

        public void Dispose()
        {
            if (gcTrack)
            {
                frameGcBytes.Dispose();
                frameGcCount.Dispose();
            }
            if (recorders == null) return;
            for (int i = 0; i < recorders.Length; i++) recorders[i].Dispose();
        }
    }
}
