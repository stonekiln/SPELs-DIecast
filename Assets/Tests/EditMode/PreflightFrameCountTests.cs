#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using DIecast.Events;
using DIecast.Lifetimes;
using DIecast.Lifetimes.Lifecycle;
using DIecast.Lifetimes.Lifecycle.Phases;
using DIecast.Scopes;
using NUnit.Framework;
using R3;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using VContainer;
using Debug = UnityEngine.Debug;

namespace DIecast.Editor
{
    /// <summary>
    /// 最適化計画の「先-1 B0②」: 完了通知に登録した処理の中で、呼び出しスタックの深さ（FrameCount）を数える。
    /// 時間ではなく深さだけを数えるので、結果は決定的で、現行と試作（A1③）を同じテストで比べられる。
    /// 予測は docs/spels-optimization-plan/B0-a1-predictions.md に測定の前に固定してある。
    /// 結果はログの「PROBE|FRAMES|...」「PROBE|STACK|...」の行に出す。契約を固定するテストではないので、通常の全件実行には含めない。
    /// </summary>
    [Explicit("先-1 B0② 用。-testFilter PreflightFrameCountTests で実行する。")]
    [Category("PreflightProbe")]
    public class PreflightFrameCountTests
    {
        static IObjectResolver Build()
        {
            ContainerBuilder builder = new();
            builder.RegisterEventHub<LifecycleEventHub>();
            return builder.Build();
        }

        static void Emit(string kind, params object[] fields) => Debug.Log("PROBE|" + kind + "|" + string.Join("|", fields));

        // 完了通知（Subscribe(Action)）と、比較用の AsObservable() の購読で、FrameCount を記録する対象。
        sealed class FrameProbe : ISubscribingViewUpdater, IReleasable
        {
            readonly string scenario;
            readonly int subscribers;
            readonly Action nestedAtSubscribed;
            readonly bool dumpStacks;
            internal LifecycleEventHub Events;
            internal readonly List<(string phase, string kind, int frames)> Counts = new();

            internal FrameProbe(string scenario, int subscribers, bool dumpStacks = false, Action nestedAtSubscribed = null)
            {
                this.scenario = scenario;
                this.subscribers = subscribers;
                this.dumpStacks = dumpStacks;
                this.nestedAtSubscribed = nestedAtSubscribed;
            }

            void Record(string phase, string kind)
            {
                StackTrace trace = new();
                Counts.Add((phase, kind, trace.FrameCount));
                if (!dumpStacks) return;
                StackFrame[] frames = trace.GetFrames();
                for (int i = 0; i < frames.Length; i++)
                {
                    var method = frames[i].GetMethod();
                    Emit("STACK", scenario, phase, kind, i, (method.DeclaringType?.FullName ?? "?") + "." + method.Name);
                }
            }

            void Observe(string phase, LifecycleCompletion completion)
            {
                for (int i = 0; i < subscribers; i++) completion.Subscribe(() => Record(phase, "direct"));
                completion.AsObservable().Subscribe(_ => Record(phase, "observable"), result => { });
            }

            public void Injection(InjectableResolver resolver)
            {
                resolver.Inject(out Events);
                Observe("injected", resolver.Injected);
            }

            public void UpdateView(ViewContext context) => Observe("updatedView", context.UpdatedView);

            public void Subscribe(SubscriptionContext context)
            {
                Observe("subscribed", context.Subscribed);
                if (nestedAtSubscribed != null) context.Subscribed.Subscribe(nestedAtSubscribed);
            }

            public void Release() { }

            internal void Report(string label)
            {
                foreach (var (phase, kind, frames) in Counts) Emit("FRAMES", scenario, label, phase, kind, frames);
            }
        }

        static LifecycleRunner NewRunner(IObjectResolver container, FrameProbe probe, bool pooled)
            => new(new object[] { probe }, container.Resolve<LifecycleEventHub>(), () => { }, null, () => { },
                returnToPool: pooled ? () => { } : null);

        [Test]
        public void ColdNonPooledOneSubscriber()
        {
            using IObjectResolver container = Build();
            FrameProbe probe = new("cold-nonpooled", 1, dumpStacks: true);
            using LifecycleRunner runner = NewRunner(container, probe, pooled: false);
            runner.Run(new(container));
            probe.Report("use1");
        }

        [Test]
        public void ColdPooledOneSubscriber()
        {
            using IObjectResolver container = Build();
            FrameProbe probe = new("cold-pooled", 1);
            using LifecycleRunner runner = NewRunner(container, probe, pooled: true);
            runner.Run(new(container));
            probe.Report("use1");
        }

        [Test]
        public void PooledHitAfterReturnOneSubscriber()
        {
            using IObjectResolver container = Build();
            FrameProbe probe = new("hit-pooled", 1);
            using LifecycleRunner runner = NewRunner(container, probe, pooled: true);
            runner.Run(new(container));
            probe.Events.End.OnNext(new());
            probe.Counts.Clear();
            runner.Run(new(container));
            probe.Report("use2");
        }

        [Test]
        public void ColdNonPooledThreeSubscribers()
        {
            using IObjectResolver container = Build();
            FrameProbe probe = new("cold-nonpooled-3sub", 3);
            using LifecycleRunner runner = NewRunner(container, probe, pooled: false);
            runner.Run(new(container));
            probe.Report("use1");
        }

        [Test]
        public void NestedSpawnInsideACompletionCallback()
        {
            using IObjectResolver container = Build();
            FrameProbe inner = new("nested-inner", 1);
            FrameProbe outer = null;
            outer = new FrameProbe("nested-outer", 1, nestedAtSubscribed: () =>
            {
                // 外側の完了通知の中から、別の使用開始を行う（Factory の再入に相当）。
                using LifecycleRunner runner = NewRunner(container, inner, pooled: false);
                runner.Run(new(container));
            });
            using LifecycleRunner outerRunner = NewRunner(container, outer, pooled: false);
            outerRunner.Run(new(container));
            outer.Report("outer");
            inner.Report("inner");
        }

        [Test]
        public void CompletionCallbacksOtherThanCompletionAreNotAffected()
        {
            // 完了通知以外（SubscriptionContext の Subscribe(SubscriptionContext) など）の深さは、試作でも変わらない予測。
            using IObjectResolver container = Build();
            List<(string, int)> counts = new();
            using LifecycleRunner runner = new(new object[] { new PlainSubscriber(counts) }, container.Resolve<LifecycleEventHub>(),
                () => { }, null, () => { }, returnToPool: null);
            runner.Run(new(container));
            foreach ((string name, int frames) in counts) Emit("FRAMES", "non-completion", "use1", name, "direct", frames);
        }

        sealed class PlainSubscriber : ISubscribingViewUpdater
        {
            readonly List<(string, int)> counts;
            internal PlainSubscriber(List<(string, int)> counts) => this.counts = counts;
            public void Injection(InjectableResolver resolver) => counts.Add(("injection", new StackTrace().FrameCount));
            public void UpdateView(ViewContext context) => counts.Add(("updateView", new StackTrace().FrameCount));
            public void Subscribe(SubscriptionContext context) => counts.Add(("subscribe", new StackTrace().FrameCount));
        }
    }
}
