using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using DIecast.Lifetimes;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.Scripting;
using VContainer;
using VContainer.Diagnostics;
using VContainer.Unity;

namespace Layer1Perf
{
    public sealed class LadderRunner : MonoBehaviour
    {
        [SerializeField] GameObject template1, template32;
        [SerializeField] LadderSpawner spawner;
        [SerializeField] LifetimeScope parent;
        readonly LadderPayload payload = new();
        ObjectPool<GameObject> pool;
        GameObject template;
        Layer1Run run;
        bool first = true;
        bool checkedWorkload;
        int completedCount;
        // Follow-up (claude-0045): extra registrations per VContainer scope (P2 only), idle scopes kept alive during the run.
        int registrationCount;
        readonly List<LifetimeScope> idleScopes = new();
        // With GC disabled the heap only grows; past this size the run is aborted (and counted as an error) instead of exhausting the PC.
        long heapLimitBytes;
        bool batchNoted;
        bool emptySpawn;
        // 先行 B6: 使用の終わりの時間と割当を 1 回ずつ記録する（--layer1-segments 1）。
        bool segments;

        public void Configure(GameObject one, GameObject many, LadderSpawner spawner, LifetimeScope parent)
        {
            template1 = one;
            template32 = many;
            this.spawner = spawner;
            this.parent = parent;
        }

        IEnumerator Start()
        {
            if (Layer1Run.Arg("out") == null) yield break;
            string stage = Layer1Run.Arg("stage", "P0");
            string repeat = Layer1Run.Arg("r", "once");
            int n = Layer1Run.IntArg("n", 100);
            int parts = Layer1Run.IntArg("p", 1);
            int warmup = Layer1Run.IntArg("warmup", 300);
            int frames = Layer1Run.IntArg("frames", 3000);
            if (n < 2 || parts is not (1 or 32) || repeat is not ("once" or "high") || frames < 1)
                throw new ArgumentException("Layer 1 requires N >= 2, P = 1 or 32, and R = once or high.");
            // Follow-up knobs for the diagnostics cost study; the defaults leave the original Layer 1 behavior unchanged.
            // gc=disabled turns off garbage collection for the whole run (short runs only), to separate scan time from GC time.
            // idle=K keeps K extra scopes alive (diagnostics collectors) so the live-scope count is independent of the batch size N.
            // regs=M registers M extra instances per P2 scope, to vary the registration count without changing the Resolve count.
            string gcMode = Layer1Run.Arg("gc", "normal");
            int idle = Layer1Run.IntArg("idle", 0);
            registrationCount = Layer1Run.IntArg("regs", 0);
            BuildFillers(registrationCount);
            if (gcMode is not ("normal" or "disabled"))
                throw new ArgumentException("--layer1-gc must be normal or disabled.");
            if ((idle > 0 || registrationCount > 0) && stage != "P2")
                throw new ArgumentException("--layer1-idle and --layer1-regs apply to P2 only.");
            // Validity checks of the timing itself (claude-0045): empty = a Spawn that creates nothing (the floor of the timed region),
            // pad=K adds a busy-wait of K microseconds inside the timed region (does the measurement recover a known increment?).
            int pad = Layer1Run.IntArg("pad", 0);
            emptySpawn = Layer1Run.Arg("empty") == "1";
            segments = Layer1Run.Arg("segments") == "1";
            if (emptySpawn && stage != "P0")
                throw new ArgumentException("--layer1-empty applies to P0 only.");
            if (gcMode == "disabled") heapLimitBytes = Layer1Run.IntArg("gc-limit-mb", 10240) * 1024L * 1024L;
            bool high = repeat == "high";
            template = parts == 1 ? template1 : template32;
            var leases = new Lease[n];
            using (run = new Layer1Run(checked(n * (high ? frames : 1))))
            {
                Func<Lease> spawn = null;
                try
                {
                    spawn = Setup(stage, n, parts);
                    if (emptySpawn) spawn = () => default;
                    if (pad > 0) spawn = Padded(spawn, pad);
                }
                catch (Exception error) { run.Error(error.ToString()); }
                if (spawn != null)
                {
                    try
                    {
                        for (int i = 0; i < idle; i++) idleScopes.Add(parent.CreateChild(RegisterPayload, "Ladder idle"));
                    }
                    catch (Exception error) { run.Error(error.ToString()); }
                    run.Note("stopwatchFrequency", Stopwatch.Frequency);
                    run.Note("stopwatchHighResolution", Stopwatch.IsHighResolution ? 1 : 0);
                    run.Note("padMicroseconds", pad);
                    run.Note("emptySpawn", emptySpawn ? 1 : 0);
                    run.Note("gcDisabled", gcMode == "disabled" ? 1 : 0);
                    run.Note("idleScopes", idleScopes.Count);
                    run.Note("extraRegistrations", registrationCount);
                    if (gcMode == "disabled")
                    {
                        GarbageCollector.GCMode = GarbageCollector.Mode.Disabled;
                        if (GarbageCollector.GCMode != GarbageCollector.Mode.Disabled)
                            run.Error("GarbageCollector.GCMode did not switch to Disabled.");
                    }
                    for (int frame = 0; frame < warmup + frames; frame++)
                    {
                        bool measured = frame >= warmup;
                        bool usesDi = stage is "P2" or "P3" or "P4";
                        if ((high || frame == warmup) && !Batch(spawn, leases, parts, measured, usesDi)) break;
                        yield return null;
                        run.Frame(Time.unscaledDeltaTime, measured);
                    }
                }
                if (gcMode == "disabled") GarbageCollector.GCMode = GarbageCollector.Mode.Enabled;
                pool?.Clear();
                var workload = new Dictionary<string, int>();
                if (completedCount > 0 && emptySpawn)
                {
                    // Nothing was created; do not report ladder objects that do not exist.
                    workload["EmptySpawn"] = completedCount;
                }
                else if (completedCount > 0)
                {
                    workload["LadderInstance"] = completedCount;
                    workload["LadderPart"] = completedCount * parts;
                }
                run.Finish(warmup, stage, workload, n, repeat, parts);
            }
            Application.Quit();
        }

        Func<Lease> Setup(string stage, int n, int parts)
        {
            if (stage == "P0") return () => new Lease(Activate(Instantiate(template, transform)));
            if (stage == "P1")
            {
                pool = new ObjectPool<GameObject>(() => Instantiate(template, transform), obj => obj.SetActive(true),
                    obj => obj.SetActive(false), obj => Destroy(obj), collectionCheck: false, defaultCapacity: n, maxSize: n);
                return () => new Lease(pool.Get());
            }
            if (stage == "P2") return SpawnWithVContainer;
            if (stage is not ("P3" or "P4")) throw new ArgumentException("Unknown stage " + stage);
            Func<LadderPayload, LadderPart> factory = spawner.Select(stage == "P4", parts);
            return () =>
            {
                LadderPart primary = factory(payload);
                return new Lease(primary.gameObject, events: primary.Events ?? throw new InvalidOperationException("Mold has no End endpoint."));
            };
        }

        Lease SpawnWithVContainer()
        {
            LifetimeScope scope = parent.CreateChild(RegisterPayload, "Ladder VContainer");
            try
            {
                var instance = Instantiate(template, scope.transform);
                scope.Container.InjectGameObject(instance);
                return new Lease(Activate(instance), scope);
            }
            catch
            {
                scope.Dispose();
                throw;
            }
        }

        static Func<Lease> Padded(Func<Lease> inner, int microseconds)
        {
            long ticks = microseconds * Stopwatch.Frequency / 1_000_000;
            return () =>
            {
                long end = Stopwatch.GetTimestamp() + ticks;
                while (Stopwatch.GetTimestamp() < end) { }
                return inner();
            };
        }

        void RegisterPayload(IContainerBuilder builder)
        {
            builder.RegisterInstance(payload);
            // Each extra registration costs a diagnostics RegisterInfo, which is what this knob is meant to vary. They must be
            // DIFFERENT implementation types: registering one type twice throws "Conflict implementation type" in Build (VContainer 1.18),
            // which the first version of this knob did (the exception surfaced as a NullReferenceException in the IL2CPP Release Player).
            for (int i = 0; i < registrationCount; i++) builder.RegisterInstance(fillers[i]);
        }

        static readonly Type[] FillerMarkers =
        {
            typeof(Marker0), typeof(Marker1), typeof(Marker2), typeof(Marker3), typeof(Marker4),
            typeof(Marker5), typeof(Marker6), typeof(Marker7), typeof(Marker8), typeof(Marker9),
        };

        // Built once, before the timed region: M distinct closed generic types (10 x 10 x 10 = up to 1000), one instance each.
        object[] fillers = Array.Empty<object>();

        void BuildFillers(int count)
        {
            if (count > 1000) throw new ArgumentException("--layer1-regs supports up to 1000.");
            fillers = new object[count];
            for (int i = 0; i < count; i++)
            {
                Type type = typeof(LadderFiller<,,>).MakeGenericType(FillerMarkers[i / 100 % 10], FillerMarkers[i / 10 % 10], FillerMarkers[i % 10]);
                fillers[i] = Activator.CreateInstance(type);
            }
        }

        static GameObject Activate(GameObject instance)
        {
            instance.SetActive(true);
            return instance;
        }

        bool Batch(Func<Lease> spawn, Lease[] leases, int parts, bool measured, bool usesDi)
        {
            int count = 0;
            try
            {
                bool record = measured && !batchNoted;
                long heapBefore = record ? GC.GetTotalMemory(false) : 0;
                // Unity's own clock, to compare the sum of the Stopwatch intervals with the wall time of the whole batch.
                double wallStart = record ? Time.realtimeSinceStartupAsDouble : 0;
                for (; count < leases.Length; count++)
                {
                    long before = run.Bytes();
                    long start = Stopwatch.GetTimestamp();
                    leases[count] = spawn();
                    long ticks = Stopwatch.GetTimestamp() - start;
                    run.Spawn(ticks, before < 0 ? -1 : run.Bytes() - before, first, measured);
                    first = false;
                    // Outside the timed region, every 32 spawns.
                    if (heapLimitBytes > 0 && (count & 31) == 31 && GC.GetTotalMemory(false) > heapLimitBytes)
                    {
                        GarbageCollector.GCMode = GarbageCollector.Mode.Enabled;
                        throw new InvalidOperationException("The heap passed the limit while GC was disabled (" + heapLimitBytes + " bytes).");
                    }
                }
                if (record)
                {
                    batchNoted = true;
                    run.Note("batchWallNs", (long)((Time.realtimeSinceStartupAsDouble - wallStart) * 1e9));
                    // Heap growth over one batch is the allocation of the whole batch when GC is disabled; the diagnostics count
                    // shows whether the idle/regs knobs reached the collectors (VContainer keeps one collector per live scope).
                    run.Note("heapGrowthBytes", GC.GetTotalMemory(false) - heapBefore);
                    if (VContainerSettings.DiagnosticsEnabled)
                    {
                        int infos = 0;
                        foreach (DiagnosticsInfo info in DiagnositcsContext.GetDiagnosticsInfos()) infos++;
                        run.Note("liveDiagnosticsInfos", infos);
                    }
                }
                if (!checkedWorkload && !emptySpawn)
                {
                    foreach (Lease lease in leases)
                    {
                        LadderPart[] observed = lease.Object.GetComponents<LadderPart>();
                        if (observed.Length != parts) throw new InvalidOperationException("Wrong number of parts.");
                        foreach (LadderPart part in observed)
                        {
                            if (part.Injected != usesDi) throw new InvalidOperationException("Unexpected injection state.");
                        }
                    }
                    checkedWorkload = true;
                }
                completedCount = count;
                return true;
            }
            catch (Exception error)
            {
                run.Error(error.ToString());
                return false;
            }
            finally
            {
                for (int i = 0; i < count; i++)
                {
                    Lease lease = leases[i];
                    long endBytes = segments && measured ? run.Bytes() : -1;
                    long endStart = segments && measured ? Stopwatch.GetTimestamp() : 0;
                    try
                    {
                        if (lease.Events != null) lease.Events.End.OnNext(new EndRequest());
                        else if (lease.Scope) lease.Scope.Dispose();
                        else if (pool != null) pool.Release(lease.Object);
                        else if (lease.Object) Destroy(lease.Object);
                    }
                    catch (Exception error) { run.Error(error.ToString()); }
                    if (segments && measured) run.End(Stopwatch.GetTimestamp() - endStart, endBytes < 0 ? -1 : run.Bytes() - endBytes);
                    leases[i] = default;
                }
            }
        }

        [UnityEngine.Scripting.Preserve] sealed class LadderFiller<TA, TB, TC> { }
        [UnityEngine.Scripting.Preserve] sealed class Marker0 { }
        [UnityEngine.Scripting.Preserve] sealed class Marker1 { }
        [UnityEngine.Scripting.Preserve] sealed class Marker2 { }
        [UnityEngine.Scripting.Preserve] sealed class Marker3 { }
        [UnityEngine.Scripting.Preserve] sealed class Marker4 { }
        [UnityEngine.Scripting.Preserve] sealed class Marker5 { }
        [UnityEngine.Scripting.Preserve] sealed class Marker6 { }
        [UnityEngine.Scripting.Preserve] sealed class Marker7 { }
        [UnityEngine.Scripting.Preserve] sealed class Marker8 { }
        [UnityEngine.Scripting.Preserve] sealed class Marker9 { }

        readonly struct Lease
        {
            public readonly GameObject Object;
            public readonly LifetimeScope Scope;
            public readonly LifecycleEventHub Events;

            public Lease(GameObject instance, LifetimeScope scope = null, LifecycleEventHub events = null)
            {
                Object = instance;
                Scope = scope;
                Events = events;
            }
        }
    }
}
