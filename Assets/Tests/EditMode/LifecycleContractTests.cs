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
using System.Linq;
using VContainer;

namespace DIecast.Editor
{
    // 最適化計画の「先-12」: 使用開始の完了通知（A1）や使用期間（A2・A4）を内部で変える前に、
    // 利用者から見える現行の契約を固定する。ここが落ちる変更は、契約を変える変更として別に判断する。
    // 対応する項目: ① 購読順 ② 通知中の追加・取消 ③ 3つの完了段階の終了・失敗 ④ 生のR3購読との差 ⑤ 返却後の再使用。
    public class LifecycleContractTests
    {
        static IObjectResolver Build()
        {
            ContainerBuilder builder = new();
            builder.RegisterEventHub<LifecycleEventHub>();
            return builder.Build();
        }

        // ---- ① 直接購読（Subscribe(Action)）と Observable 購読の混在順 ----

        [Test]
        public void DirectAndObservableSubscribersAreNotifiedInSubscriptionOrderAndEachObservableCompletesRightAfterItsValue()
        {
            List<string> trace = new();
            using CompletionPhase phase = new(() => true, exception => trace.Add("fail:" + exception.Message));
            LifecycleCompletion completion = phase.Completion;
            completion.Subscribe(() => trace.Add("A.direct"));
            completion.AsObservable().Subscribe(_ => trace.Add("B.next"), result => trace.Add("B.done"));
            completion.Subscribe(() => trace.Add("C.direct"));
            completion.AsObservable().Subscribe(_ => trace.Add("D.next"), result => trace.Add("D.done"));

            phase.Publish();

            Assert.That(trace, Is.EqualTo(new[] { "A.direct", "B.next", "B.done", "C.direct", "D.next", "D.done" }));
        }

        [Test]
        public void EndRequestedInsideAnObservableCompletionStopsTheLaterDirectAndObservableSubscribers()
        {
            List<string> trace = new();
            bool ended = false;
            using CompletionPhase phase = new(() => !ended, exception => trace.Add("fail"));
            LifecycleCompletion completion = phase.Completion;
            completion.Subscribe(() => trace.Add("A.direct"));
            completion.AsObservable().Subscribe(_ => trace.Add("B.next"), result => { trace.Add("B.done"); ended = true; });
            completion.Subscribe(() => trace.Add("C.direct"));
            completion.AsObservable().Subscribe(_ => trace.Add("D.next"), result => trace.Add("D.done"));

            phase.Publish();

            // C と D の値は届かない。D は値なしの完了だけを受け取る。
            Assert.That(trace, Is.EqualTo(new[] { "A.direct", "B.next", "B.done", "D.done" }));
        }

        [Test]
        public void ClosedPhaseCompletesObservableSubscribersWithoutAValueAndIgnoresDirectOnes()
        {
            List<string> trace = new();
            CompletionPhase phase = new(() => true, exception => trace.Add("fail"));
            LifecycleCompletion completion = phase.Completion;
            completion.AsObservable().Subscribe(_ => trace.Add("early.next"), result => trace.Add("early.done"));
            phase.Dispose();
            completion.Subscribe(() => trace.Add("late.direct"));
            completion.AsObservable().Subscribe(_ => trace.Add("late.next"), result => trace.Add("late.done"));
            phase.Publish();

            Assert.That(trace, Is.EqualTo(new[] { "early.done", "late.done" }));
        }

        [Test]
        public void PublishingTwiceNotifiesOnlyOnce()
        {
            int calls = 0;
            using CompletionPhase phase = new(() => true, exception => { });
            phase.Completion.Subscribe(() => calls++);
            phase.Publish();
            phase.Publish();
            Assert.That(calls, Is.EqualTo(1));
        }

        // ---- ② 通知中の追加・取消・自己取消 ----

        [Test]
        public void SubscribingDuringNotificationDoesNotReceiveTheCurrentValue()
        {
            List<string> trace = new();
            using CompletionPhase phase = new(() => true, exception => { });
            LifecycleCompletion completion = phase.Completion;
            completion.Subscribe(() =>
            {
                trace.Add("A");
                completion.Subscribe(() => trace.Add("late.direct"));
                completion.AsObservable().Subscribe(_ => trace.Add("late.next"), result => trace.Add("late.done"));
            });
            completion.Subscribe(() => trace.Add("B"));

            phase.Publish();

            // 通知中に増えた購読は現在の値を受け取らない。値なしの完了だけが、段階を閉じるときに届く。
            Assert.That(trace, Is.EqualTo(new[] { "A", "B", "late.done" }));
        }

        [Test]
        public void CancelingALaterSubscriberDuringNotificationSkipsIt()
        {
            List<string> trace = new();
            using CompletionPhase phase = new(() => true, exception => { });
            LifecycleCompletion completion = phase.Completion;
            IDisposable later = null;
            completion.Subscribe(() => { trace.Add("A"); later.Dispose(); });
            later = completion.Subscribe(() => trace.Add("B"));
            completion.Subscribe(() => trace.Add("C"));

            phase.Publish();

            Assert.That(trace, Is.EqualTo(new[] { "A", "C" }));
        }

        [Test]
        public void SubscriberCancelingItselfDuringNotificationStillRunsOnceAndDoesNotAffectTheOthers()
        {
            List<string> trace = new();
            using CompletionPhase phase = new(() => true, exception => { });
            LifecycleCompletion completion = phase.Completion;
            IDisposable self = null;
            self = completion.Subscribe(() => { trace.Add("A"); self.Dispose(); });
            completion.Subscribe(() => trace.Add("B"));

            phase.Publish();

            Assert.That(trace, Is.EqualTo(new[] { "A", "B" }));
        }

        [Test]
        public void DirectSubscriberFailureIsReportedOnceAndSuppressesLaterSubscribersWhenTheOwnerStops()
        {
            List<string> trace = new();
            List<Exception> failures = new();
            bool ended = false;
            using CompletionPhase phase = new(() => !ended, exception => { failures.Add(exception); ended = true; });
            LifecycleCompletion completion = phase.Completion;
            InvalidOperationException failure = new("direct failed");
            completion.Subscribe(() => trace.Add("A"));
            completion.Subscribe(() => throw failure);
            completion.Subscribe(() => trace.Add("C"));

            phase.Publish();

            Assert.That(trace, Is.EqualTo(new[] { "A" }));
            Assert.That(failures, Is.EqualTo(new Exception[] { failure }));
        }

        // ---- ③ 3つの完了段階（Injected・UpdatedView・Subscribed）での End・Destroy・Dispose・失敗 ----

        public enum Phase { Injected, UpdatedView, Subscribed }
        public enum Trigger { End, Destroy, Dispose, Throw, FailApi }

        [Test]
        public void EndFromAnyPhaseStopsTheRestAndReturnsTheInstanceToThePoolWithoutShowing(
            [Values] Phase phase)
        {
            Outcome outcome = RunWith(phase, Trigger.End, withPool: true);
            Assert.That(outcome.Thrown, Is.Null);
            Assert.That((outcome.Destroyed, outcome.Pooled, outcome.Shown), Is.EqualTo((0, 1, 0)));
            Assert.That(outcome.State, Is.EqualTo(LifecycleState.Released));
            Assert.That(outcome.Trace.Count(entry => entry == "Probe.release"), Is.EqualTo(1));
            Assert.That(outcome.Trace, Does.Not.Contain("Next." + Name(phase)), "後続の対象の同じ段階は実行しない");
        }

        [Test]
        public void DestroyFromAnyPhaseDestroysInsteadOfPoolingEvenWhenAPoolIsGiven([Values] Phase phase)
        {
            Outcome outcome = RunWith(phase, Trigger.Destroy, withPool: true);
            Assert.That(outcome.Thrown, Is.Null);
            Assert.That((outcome.Destroyed, outcome.Pooled, outcome.Shown), Is.EqualTo((1, 0, 0)));
            Assert.That(outcome.State, Is.EqualTo(LifecycleState.Destroying));
            Assert.That(outcome.Trace.Count(entry => entry == "Probe.release"), Is.EqualTo(1));
        }

        [Test]
        public void DisposeFromAnyPhaseFinishesTheStartThenReleasesDestroysAndDisposesOnce([Values] Phase phase)
        {
            Outcome outcome = RunWith(phase, Trigger.Dispose, withPool: true);
            Assert.That(outcome.Thrown, Is.Null);
            Assert.That((outcome.Destroyed, outcome.Pooled, outcome.Shown), Is.EqualTo((1, 0, 0)));
            Assert.That(outcome.State, Is.EqualTo(LifecycleState.Disposed));
            Assert.That(outcome.Trace.Count(entry => entry == "Probe.release"), Is.EqualTo(1));
        }

        [Test]
        public void ExceptionFromAnyPhaseIsRethrownAndTheInstanceIsDestroyedNotPooled(
            [Values] Phase phase, [Values(Trigger.Throw, Trigger.FailApi)] Trigger trigger)
        {
            Outcome outcome = RunWith(phase, trigger, withPool: true);
            Assert.That(outcome.Thrown, Is.SameAs(outcome.Failure));
            Assert.That((outcome.Destroyed, outcome.Pooled, outcome.Shown), Is.EqualTo((1, 0, 0)));
            Assert.That(outcome.Trace.Count(entry => entry == "Probe.release"), Is.EqualTo(1));
            Assert.That(outcome.Trace, Does.Not.Contain("Next." + Name(phase)));
        }

        [Test]
        public void StartFailureAndCleanupFailuresAreAggregatedWithTheOriginalFirst(
            [Values] Phase phase, [Values(Trigger.Throw, Trigger.FailApi)] Trigger trigger)
        {
            Outcome outcome = RunWith(phase, trigger, withPool: true, releaseThrows: true, hideThrows: true);
            AggregateException aggregate = outcome.Thrown as AggregateException;
            Assert.That(aggregate, Is.Not.Null, "元の失敗と後始末の失敗は AggregateException にまとめる");
            Exception[] flat = aggregate.Flatten().InnerExceptions.ToArray();
            Assert.That(flat[0], Is.SameAs(outcome.Failure), "最初の要素は元の失敗");
            Assert.That(flat.Select(exception => exception.Message), Does.Contain("release failed").And.Contain("hide failed"));
            Assert.That(outcome.Destroyed, Is.EqualTo(1));
            Assert.That(outcome.Pooled, Is.Zero);
        }

        // ---- ④ 生の R3 購読と同期 API の差 ----

        [Test]
        public void SynchronousCallbackExceptionReturnsToTheCallerOfRunButARawObserverExceptionGoesToTheUnhandledHandler()
        {
            Action<Exception> original = ObservableSystem.GetUnhandledExceptionHandler();
            List<Exception> unhandled = new();
            ObservableSystem.RegisterUnhandledExceptionHandler(unhandled.Add);
            try
            {
                using IObjectResolver container = Build();
                List<string> trace = new();
                InvalidOperationException rawFailure = new("raw failed");
                ContractProbe probe = new("Probe", trace);
                probe.OnPhase = (phase, completion) =>
                {
                    if (phase == Phase.Injected)
                    {
                        completion.AsObservable().Subscribe(_ => throw rawFailure);
                        completion.Subscribe(() => trace.Add("after.raw"));
                    }
                };
                int shown = 0;
                using LifecycleRunner runner = new(new object[] { probe }, container.Resolve<LifecycleEventHub>(), () => shown++, null, () => { });
                Assert.DoesNotThrow(() => runner.Run(new(container)));
                Assert.That(unhandled, Is.EqualTo(new Exception[] { rawFailure }), "生のObserverの失敗は開始処理へ戻らず、未処理の例外として通知される");
                Assert.That(trace, Does.Contain("after.raw"), "後続の購読は止まらない");
                Assert.That((runner.State, shown), Is.EqualTo((LifecycleState.Active, 1)));

                InvalidOperationException syncFailure = new("sync failed");
                ContractProbe syncProbe = new("Sync", trace);
                syncProbe.OnPhase = (phase, completion) =>
                {
                    if (phase == Phase.Injected)
                    {
                        completion.Subscribe(() => throw syncFailure);
                    }
                };
                using LifecycleRunner syncRunner = new(new object[] { syncProbe }, container.Resolve<LifecycleEventHub>(), null, null, () => { });
                Assert.That(Assert.Throws<InvalidOperationException>(() => syncRunner.Run(new(container))), Is.SameAs(syncFailure));
                Assert.That(unhandled.Count, Is.EqualTo(1), "同期APIの失敗は未処理の通知へ出ない");
            }
            finally { ObservableSystem.RegisterUnhandledExceptionHandler(original); }
        }

        [Test]
        public void ARawObserverWithItsOwnErrorHandlerReceivesTheExceptionAndTheStartContinues()
        {
            using IObjectResolver container = Build();
            List<Exception> received = new();
            InvalidOperationException failure = new("raw failed");
            ContractProbe probe = new("Probe", new());
            probe.OnPhase = (phase, completion) =>
            {
                if (phase == Phase.Subscribed)
                {
                    completion.AsObservable().Subscribe(_ => throw failure, received.Add, result => { });
                }
            };
            using LifecycleRunner runner = new(new object[] { probe }, container.Resolve<LifecycleEventHub>(), null, null, () => { });
            Assert.DoesNotThrow(() => runner.Run(new(container)));
            Assert.That(received, Is.EqualTo(new Exception[] { failure }));
            Assert.That(runner.State, Is.EqualTo(LifecycleState.Active));
        }

        // ---- ⑤ 返却での再 Injection と古い段階・古い Hub ----

        [Test]
        public void ReturnReinjectsOnceWithoutRunningInitializationAndTheOldHubCannotEndTheNextUse()
        {
            using IObjectResolver container = Build();
            LifecycleEventHub management = container.Resolve<LifecycleEventHub>();
            List<string> trace = new();
            ContractProbe probe = new("Probe", trace);
            int destroyed = 0, pooled = 0;
            using LifecycleRunner runner = new(new object[] { probe }, management, null, null, () => destroyed++, returnToPool: () => pooled++);

            runner.Run(new(container));
            LifecycleEventHub firstHub = probe.Events;
            LifecycleCompletion firstInjected = probe.LastInjected;
            Assert.That(trace.Count(entry => entry == "Probe.inject"), Is.EqualTo(1));
            firstHub.End.OnNext(new());
            Assert.That((pooled, destroyed, runner.State), Is.EqualTo((1, 0, LifecycleState.Released)));
            Assert.That(trace.Count(entry => entry == "Probe.inject"), Is.EqualTo(2), "返却のとき、対象は一度だけ再Injectionされる");
            Assert.That(trace.Count(entry => entry == "Probe.injected"), Is.EqualTo(1), "再Injectionでは初期化（完了通知）を実行しない");

            runner.Run(new(container));
            Assert.That(trace.Count(entry => entry == "Probe.inject"), Is.EqualTo(3));
            Assert.That(trace.Count(entry => entry == "Probe.injected"), Is.EqualTo(2));
            LifecycleEventHub secondHub = probe.Events;
            Assert.That(secondHub, Is.Not.SameAs(firstHub), "使用ごとに新しいHubを渡す");

            firstHub.End.OnNext(new());
            firstHub.Destroy.OnNext(new());
            firstHub.Spawn.OnNext(new(() => trace.Add("stale.spawn")));
            Assert.That((runner.State, pooled, destroyed), Is.EqualTo((LifecycleState.Active, 1, 0)), "古いHubは次の使用を終了させない");
            Assert.That(trace, Does.Not.Contain("stale.spawn"));

            int lateCalls = 0, lateDone = 0;
            using var lateDirect = firstInjected.Subscribe(() => lateCalls++);
            using var lateObservable = firstInjected.AsObservable().Subscribe(_ => lateCalls++, result => lateDone++);
            Assert.That((lateCalls, lateDone), Is.EqualTo((0, 1)), "古い完了通知は値を再生せず、完了だけを返す");

            secondHub.End.OnNext(new());
            Assert.That((pooled, runner.State), Is.EqualTo((2, LifecycleState.Released)));
        }

        [Test]
        public void ReleaseOfTheFirstUseClosesItsUsageLifetimeAndTheNextUseGetsANewOne()
        {
            using IObjectResolver container = Build();
            List<string> trace = new();
            ContractProbe probe = new("Probe", trace);
            using LifecycleRunner runner = new(new object[] { probe }, container.Resolve<LifecycleEventHub>(), null, null, () => { }, returnToPool: () => { });

            runner.Run(new(container));
            UsageLifetime first = probe.Usage;
            var firstToken = first.Token;
            int disposedByFirst = 0;
            Disposable.Create(() => disposedByFirst++).AddTo(first);
            probe.Events.End.OnNext(new());
            Assert.That((first.IsDisposed, firstToken.IsCancellationRequested, disposedByFirst), Is.EqualTo((true, true, 1)));

            runner.Run(new(container));
            Assert.That(probe.Usage, Is.Not.SameAs(first));
            Assert.That(probe.Usage.IsDisposed, Is.False);
            int lateDisposed = 0;
            Disposable.Create(() => lateDisposed++).AddTo(first);
            Assert.That(lateDisposed, Is.EqualTo(1), "終わった使用へ登録した処理は、その場で終了する");
            Assert.That(probe.Usage.IsDisposed, Is.False);
        }

        // ---- 補助 ----

        static string Name(Phase phase) => phase switch
        {
            Phase.Injected => "injected",
            Phase.UpdatedView => "view",
            _ => "subscribed",
        };

        sealed class Outcome
        {
            internal Exception Thrown;
            internal Exception Failure;
            internal int Destroyed, Pooled, Shown;
            internal LifecycleState State;
            internal List<string> Trace;
        }

        static Outcome RunWith(Phase phase, Trigger trigger, bool withPool, bool releaseThrows = false, bool hideThrows = false)
        {
            using IObjectResolver container = Build();
            LifecycleEventHub management = container.Resolve<LifecycleEventHub>();
            Outcome outcome = new() { Trace = new(), Failure = new InvalidOperationException("start failed") };
            LifecycleRunner runner = null;
            ContractProbe probe = new("Probe", outcome.Trace) { ThrowOnRelease = releaseThrows };
            ContractProbe next = new("Next", outcome.Trace);
            probe.OnPhase = (current, completion) =>
            {
                if (current != phase) return;
                completion.Subscribe(() =>
                {
                    switch (trigger)
                    {
                        case Trigger.End: probe.Events.End.OnNext(new()); break;
                        case Trigger.Destroy: probe.Events.Destroy.OnNext(new()); break;
                        case Trigger.Dispose: runner.Dispose(); break;
                        case Trigger.Throw: throw outcome.Failure;
                        case Trigger.FailApi: probe.FailApi(current, outcome.Failure); break;
                    }
                });
            };
            // Next は同じ段階の完了通知を使わない。「後続の対象の同じ段階」が実行されたかを、対象自身の記録で見る。
            next.OnPhase = null;
            runner = new LifecycleRunner(new object[] { probe, next }, management, () => outcome.Shown++,
                hideThrows ? (Action)(() => throw new InvalidOperationException("hide failed")) : null,
                () => outcome.Destroyed++, returnToPool: withPool ? () => outcome.Pooled++ : null);
            try { runner.Run(new(container)); }
            catch (Exception exception) { outcome.Thrown = exception; }
            outcome.State = runner.State;
            return outcome;
        }

        // 3つの完了段階（Injected・UpdatedView・Subscribed）のそれぞれで、完了通知を購読できる対象。
        sealed class ContractProbe : ISubscribingViewUpdater, IReleasable
        {
            readonly string name;
            readonly List<string> trace;
            InjectableResolver resolver;
            ViewContext viewContext;
            SubscriptionContext subscriptionContext;
            internal Action<Phase, LifecycleCompletion> OnPhase;
            internal bool ThrowOnRelease;
            internal LifecycleEventHub Events;
            internal LifecycleCompletion LastInjected;
            internal UsageLifetime Usage;

            internal ContractProbe(string name, List<string> trace) { this.name = name; this.trace = trace; }

            internal void FailApi(Phase phase, Exception exception)
            {
                switch (phase)
                {
                    case Phase.Injected: resolver.Fail(exception); break;
                    case Phase.UpdatedView: viewContext.Fail(exception); break;
                    default: subscriptionContext.Fail(exception); break;
                }
            }

            public void Injection(InjectableResolver injectableResolver)
            {
                resolver = injectableResolver;
                injectableResolver.Inject(out Events);
                trace.Add(name + ".inject");
                LastInjected = injectableResolver.Injected;
                injectableResolver.Injected.Subscribe(() => trace.Add(name + ".injected"));
                OnPhase?.Invoke(Phase.Injected, injectableResolver.Injected);
                injectableResolver.Injected.Subscribe(() => trace.Add(name + ".injected.late"));
            }

            public void UpdateView(ViewContext context)
            {
                viewContext = context;
                trace.Add(name + ".updateView");
                context.UpdatedView.Subscribe(() => trace.Add(name + ".view"));
                OnPhase?.Invoke(Phase.UpdatedView, context.UpdatedView);
            }

            public void Subscribe(SubscriptionContext context)
            {
                subscriptionContext = context;
                Usage = context.Lifetime;
                trace.Add(name + ".subscribe");
                context.Subscribed.Subscribe(() => trace.Add(name + ".subscribed"));
                OnPhase?.Invoke(Phase.Subscribed, context.Subscribed);
            }

            public void Release()
            {
                trace.Add(name + ".release");
                if (ThrowOnRelease) throw new InvalidOperationException("release failed");
            }
        }
    }
}
