using DIecast.Events;
using DIecast.Lifetimes;
using DIecast.Lifetimes.Lifecycle;
using DIecast.Lifetimes.Lifecycle.Phases;
using DIecast.Scopes;
using NUnit.Framework;
using R3;
using System;
using System.Collections.Generic;
using VContainer;

namespace DIecast.Editor
{
    public class LifecycleTests
    {
        static IObjectResolver Build()
        {
            ContainerBuilder builder = new();
            builder.RegisterEventHub<LifecycleEventHub>();
            return builder.Build();
        }

        [Test]
        public void AllTargetsFinishEachPhaseBeforeTheNextPhase()
        {
            using IObjectResolver container = Build();
            List<string> trace = new();
            Probe first = new("A", trace), second = new("B", trace);
            using LifecycleRunner runner = new(new[] { first, second }, container.Resolve<LifecycleEventHub>(),
                () => trace.Add("show"), null, () => trace.Add("destroy"));
            runner.Run(new(container));
            Assert.That(trace, Is.EqualTo(new[] { "A.inject", "B.inject", "A.initialize", "B.initialize",
                "A.view", "B.view", "A.updated", "B.updated", "A.subscribe", "B.subscribe", "A.activate", "B.activate", "show" }));
            Assert.That(runner.State, Is.EqualTo(LifecycleState.Active));
        }

        [Test]
        public void ReleaseDisposesSubscriptionsBeforeHooksAndDestroysOnlyOnce()
        {
            using IObjectResolver container = Build();
            LifecycleEventHub events = container.Resolve<LifecycleEventHub>();
            List<string> trace = new();
            Probe probe = new("A", trace);
            int destroyed = 0;
            using LifecycleRunner runner = new(new[] { probe }, events, null, () => trace.Add("hide"), () => destroyed++);
            runner.Run(new(container));
            probe.Signal.OnNext(1);
            Assert.That(probe.Received, Is.EqualTo(1));
            events.End.OnNext(new());
            probe.Signal.OnNext(1);
            events.End.OnNext(new());
            events.Destroy.OnNext(new());
            Assert.That(probe.Received, Is.EqualTo(1));
            Assert.That(probe.ReleasedWithClosedUsage, Is.True);
            Assert.That(trace.FindIndex(value => value == "A.release"), Is.LessThan(trace.IndexOf("hide")));
            Assert.That(destroyed, Is.EqualTo(1));
            runner.Dispose();
            Assert.That(trace.FindAll(value => value == "A.release").Count, Is.EqualTo(1));
        }

        [Test]
        public void ScopedControlEventsDoNotReleaseParentOrSibling()
        {
            using IObjectResolver parent = Build();
            using IScopedObjectResolver child = parent.CreateScope(builder => builder.RegisterEventHub<LifecycleEventHub>());
            using IScopedObjectResolver sibling = parent.CreateScope(builder => builder.RegisterEventHub<LifecycleEventHub>());
            int parentDestroyed = 0, childDestroyed = 0, siblingDestroyed = 0;
            using LifecycleRunner parentRunner = new(Array.Empty<object>(), parent.Resolve<LifecycleEventHub>(), null, null, () => parentDestroyed++);
            using LifecycleRunner childRunner = new(Array.Empty<object>(), child.Resolve<LifecycleEventHub>(), null, null, () => childDestroyed++);
            using LifecycleRunner siblingRunner = new(Array.Empty<object>(), sibling.Resolve<LifecycleEventHub>(), null, null, () => siblingDestroyed++);
            parentRunner.Run(new(parent)); childRunner.Run(new(child)); siblingRunner.Run(new(sibling));
            child.Resolve<LifecycleEventHub>().End.OnNext(new());
            Assert.That((parentDestroyed, childDestroyed, siblingDestroyed), Is.EqualTo((0, 1, 0)));
        }

        [TestCase("initialize")]
        [TestCase("updated")]
        [TestCase("activate")]
        public void SynchronousEndRequestStopsRemainingWorkWithoutReentry(string phase)
        {
            using IObjectResolver container = Build();
            LifecycleEventHub events = container.Resolve<LifecycleEventHub>();
            List<string> trace = new();
            Probe first = new("A", trace), second = new("B", trace);
            first.Action = current => { if (current == phase) events.End.OnNext(new()); };
            using LifecycleRunner runner = new(new[] { first, second }, events, null, null, () => trace.Add("destroy"));
            runner.Run(new(container));
            Assert.That(trace, Does.Not.Contain("B." + phase));
            Assert.That(trace.FindAll(value => value == "destroy").Count, Is.EqualTo(1));
            Assert.That(trace.IndexOf("A.release"), Is.GreaterThan(trace.IndexOf("A." + phase)));
        }

        [TestCase("initialize")]
        [TestCase("updated")]
        [TestCase("activate")]
        public void FailedCallbackStopsOtherCallbacksAndDiscardsTheInstance(string failingPhase)
        {
            using IObjectResolver container = Build();
            List<string> trace = new();
            Probe probe = new("A", trace) { Action = phase => { if (phase == failingPhase) throw new InvalidOperationException("failed"); } };
            using LifecycleRunner runner = new(new[] { probe, new Probe("B", trace) }, container.Resolve<LifecycleEventHub>(),
                () => trace.Add("show"), null, () => trace.Add("destroy"), returnToPool: () => trace.Add("pool"));
            Assert.Throws<InvalidOperationException>(() => runner.Run(new(container)));
            Assert.That(trace, Does.Not.Contain("B." + failingPhase));
            Assert.That(trace, Does.Not.Contain("show"));
            Assert.That(trace, Does.Not.Contain("pool"));
            Assert.That(trace, Does.Contain("A.release").And.Contain("destroy"));
        }

        [Test]
        public void ExceptionFromTheSecondInjectionSkipsTheThirdAndDiscardsTheInstance()
        {
            using IObjectResolver container = Build();
            List<string> trace = new();
            Probe second = new("B", trace) { Action = phase => { if (phase == "inject") throw new InvalidOperationException("failed"); } };
            using LifecycleRunner runner = new(new[] { new Probe("A", trace), second, new Probe("C", trace) }, container.Resolve<LifecycleEventHub>(),
                () => trace.Add("show"), null, () => trace.Add("destroy"), returnToPool: () => trace.Add("pool"));
            Assert.Throws<InvalidOperationException>(() => runner.Run(new(container)));
            Assert.That(trace, Does.Contain("A.inject").And.Contain("B.inject"));
            Assert.That(trace, Does.Not.Contain("C.inject").And.Not.Contain("show").And.Not.Contain("pool"));
            Assert.That(trace, Does.Contain("destroy"));
        }

        [Test]
        public void AllReleaseFailuresAreAggregatedAndHideAndClearStillRun()
        {
            using IObjectResolver container = Build();
            List<string> trace = new();
            Action<string> fail = phase => { if (phase == "release") throw new InvalidOperationException(); };
            Probe first = new("A", trace) { Action = fail }, second = new("B", trace) { Action = fail };
            LifecycleRunner runner = new(new[] { first, second }, container.Resolve<LifecycleEventHub>(), null, () => trace.Add("hide"),
                () => { }, clearArguments: () => trace.Add("clear"));
            runner.Run(new(container));
            AggregateException failure = Assert.Throws<AggregateException>(() => runner.Dispose());
            Assert.That(failure.InnerExceptions.Count, Is.EqualTo(2));
            Assert.That(trace, Does.Contain("A.release").And.Contain("B.release").And.Contain("hide").And.Contain("clear"));
        }

        [Test]
        public void ReleaseFailureDoesNotSkipOtherTargetsOrHide()
        {
            using IObjectResolver container = Build();
            List<string> trace = new();
            Probe first = new("A", trace), second = new("B", trace) { Action = phase => { if (phase == "release") throw new InvalidOperationException(); } };
            LifecycleRunner runner = new(new[] { first, second }, container.Resolve<LifecycleEventHub>(), null, () => trace.Add("hide"), () => { });
            runner.Run(new(container));
            Assert.Throws<AggregateException>(() => runner.Dispose());
            Assert.That(trace, Does.Contain("A.release").And.Contain("hide"));
            Assert.That(runner.State, Is.EqualTo(LifecycleState.Disposed));
            Assert.DoesNotThrow(runner.Dispose);
        }

        [Test]
        public void SpawnRequestExecutesTheExistingTypedFactoryOnlyWhileActive()
        {
            using IObjectResolver container = Build();
            LifecycleEventHub events = container.Resolve<LifecycleEventHub>();
            int spawned = 0;
            Func<int, int> factory = amount => spawned += amount;
            using LifecycleRunner runner = new(Array.Empty<object>(), events, null, null, () => { });
            events.Spawn.OnNext(new(() => factory(3)));
            Assert.That(spawned, Is.Zero);
            runner.Run(new(container));
            events.Spawn.OnNext(new(() => factory(3)));
            events.End.OnNext(new());
            events.Spawn.OnNext(new(() => factory(5)));
            Assert.That(spawned, Is.EqualTo(3));
        }

        [Test]
        public void DisposeEndsLiveUsageWithoutRequestingAnotherDestroy()
        {
            using IObjectResolver container = Build();
            int destroyed = 0;
            Probe probe = new("A", new());
            LifecycleRunner runner = new(new[] { probe }, container.Resolve<LifecycleEventHub>(), null, null, () => destroyed++);
            runner.Run(new(container));
            Assert.Throws<InvalidOperationException>(() => runner.Run(new(container)));
            runner.Dispose(); runner.Dispose();
            Assert.That(probe.ReleasedWithClosedUsage, Is.True);
            Assert.That(destroyed, Is.Zero);
        }

        [Test]
        public void OwnedChildrenEndBeforeParentSubscriptionsAndReleaseHooks()
        {
            using IObjectResolver container = Build();
            List<string> trace = new();
            Probe parent = new("parent", trace);
            using LifecycleRunner runner = new(new[] { parent }, container.Resolve<LifecycleEventHub>(), null, null,
                () => { }, () =>
                {
                    Assert.That(parent.ReleasedWithClosedUsage, Is.False);
                    trace.Add("children.end");
                });
            runner.Run(new(container));
            runner.Dispose();
            Assert.That(trace.IndexOf("children.end"), Is.LessThan(trace.IndexOf("parent.release")));
        }

        [Test]
        public void TargetSnapshotIsIndependentOfChangesToTheSourceList()
        {
            using IObjectResolver container = Build();
            List<string> trace = new();
            List<object> targets = new() { new Probe("A", trace) };
            using LifecycleRunner runner = new(targets, container.Resolve<LifecycleEventHub>(), null, null, () => { });
            targets.Clear();
            runner.Run(new(container));
            Assert.That(trace, Does.Contain("A.activate"));
        }

        [Test]
        public void UsageDisposalIsPermanentAndLateRegistrationDisposesImmediately()
        {
            UsageLifetime oldUsage = new();
            int disposed = 0;
            Disposable.Create(() => disposed++).AddTo(oldUsage);
            var token = oldUsage.Token;
            ((System.IDisposable)oldUsage).Dispose(); ((System.IDisposable)oldUsage).Dispose();
            Disposable.Create(() => disposed++).AddTo(oldUsage);
            using UsageLifetime nextUsage = new();
            Assert.That(disposed, Is.EqualTo(2));
            Assert.That(token.IsCancellationRequested, Is.True);
            Assert.That(oldUsage.Token.IsCancellationRequested, Is.True);
            Assert.That(nextUsage.IsDisposed, Is.False);
        }

        [Test]
        public void ReentrantDisposalPreservesOrderAndClosesLateRegistrations()
        {
            using UsageLifetime lifetime = new();
            List<string> trace = new();
            lifetime.Token.Register(() => trace.Add("cancel"));
            Disposable.Create(() =>
            {
                trace.Add("first");
                ((System.IDisposable)lifetime).Dispose();
                Disposable.Create(() => trace.Add("late")).AddTo(lifetime);
            }).AddTo(lifetime);
            Disposable.Create(() => trace.Add("second")).AddTo(lifetime);

            ((System.IDisposable)lifetime).Dispose();
            Assert.That(trace, Is.EqualTo(new[] { "first", "late", "second", "cancel" }));
        }

        [Test]
        public void FailingResourceDoesNotPreventOtherDisposalsOrCancellation()
        {
            UsageLifetime lifetime = new();
            int disposed = 0;
            Disposable.Create(() => throw new InvalidOperationException()).AddTo(lifetime);
            Disposable.Create(() => disposed++).AddTo(lifetime);
            lifetime.Token.Register(() => throw new ArgumentException());
            Assert.Throws<AggregateException>(((System.IDisposable)lifetime).Dispose);
            Assert.That(disposed, Is.EqualTo(1));
            Assert.That(lifetime.Token.IsCancellationRequested, Is.True);
            Assert.DoesNotThrow(((System.IDisposable)lifetime).Dispose);
        }

        [Test]
        public void StartupSpawnRequestsAreAcceptedOnlyAfterAllSubscriptionsAreReady()
        {
            using IObjectResolver container = Build();
            LifecycleEventHub events = container.Resolve<LifecycleEventHub>();
            List<string> spawned = new();
            Probe sender = new("sender", new()) { Action = phase => events.Spawn.OnNext(new(() => spawned.Add(phase))) };
            using LifecycleRunner runner = new(new[] { sender }, events, () => spawned.Add("shown"), null, () => { });
            runner.Run(new(container));
            Assert.That(spawned, Is.EqualTo(new[] { "activate", "shown" }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FailedSpawnFromSubscribedCancelsTheOwnerBeforeShow(bool useInjectedHub)
        {
            using IObjectResolver container = Build();
            LifecycleEventHub management = container.Resolve<LifecycleEventHub>();
            List<string> trace = new();
            Probe first = new("A", trace), second = new("B", trace);
            var failure = new InvalidOperationException("factory failed");
            first.Action = phase =>
            {
                if (phase == "activate")
                    (useInjectedHub ? first.Events : management).Spawn.OnNext(new(() => throw failure));
            };
            using LifecycleRunner runner = new(new[] { first, second }, management,
                () => trace.Add("show"), null, () => trace.Add("destroy"));
            Assert.That(Assert.Throws<InvalidOperationException>(() => runner.Run(new(container))), Is.SameAs(failure));
            Assert.That(trace, Does.Not.Contain("B.activate"));
            Assert.That(trace, Does.Not.Contain("show"));
            Assert.That(trace, Does.Contain("destroy"));
        }

        [Test]
        public void ReleaseCancelsUnfiredViewCallbacksAndDoesNotReplayThemOnReuse()
        {
            using IObjectResolver container = Build();
            LifecycleEventHub events = container.Resolve<LifecycleEventHub>();
            List<string> trace = new();
            Probe first = new("A", trace), second = new("B", trace);
            int streamValues = 0, streamCompletions = 0;
            first.Action = phase => { if (phase == "updated") events.End.OnNext(new()); };
            second.Action = phase =>
            {
                if (phase == "view")
                    second.LastView.AsObservable().Subscribe(_ => streamValues++, _ => streamCompletions++);
            };
            using LifecycleRunner runner = new(new[] { first, second }, events, () => trace.Add("show"), null,
                () => trace.Add("destroy"), returnToPool: () => trace.Add("pool"));
            runner.Run(new(container));
            Assert.That(trace, Does.Not.Contain("B.updated"));
            Assert.That(trace, Does.Not.Contain("show"));
            Assert.That(runner.State, Is.EqualTo(LifecycleState.Released));
            Assert.That((streamValues, streamCompletions), Is.EqualTo((0, 1)));

            int lateValues = 0, lateCompletions = 0;
            using var lateCallback = second.LastView.Subscribe(() => lateValues++);
            using var oldStream = second.LastView.AsObservable().Subscribe(_ => lateValues++, _ => lateCompletions++);
            Assert.That(lateCompletions, Is.EqualTo(1));
            first.Action = null;
            second.Action = null;
            runner.Run(new(container));
            Assert.That(trace.FindAll(value => value == "A.initialize").Count, Is.EqualTo(2),
                "返却時の再Injectionでは初期化しない");
            Assert.That(trace.FindAll(value => value == "B.updated").Count, Is.EqualTo(1));
            Assert.That(lateValues, Is.Zero);
            Assert.That((streamValues, streamCompletions), Is.EqualTo((0, 1)));
        }

        [Test]
        public void DisposedCompletionSubscriptionSkipsTheCallback()
        {
            using IObjectResolver container = Build();
            Probe probe = new("A", new());
            int cancelled = 0, completed = 0;
            probe.Action = phase =>
            {
                if (phase == "view")
                {
                    probe.LastView.Subscribe(() => cancelled++).Dispose();
                    probe.LastView.Subscribe(() => completed++);
                }
            };
            using LifecycleRunner runner = new(new[] { probe }, container.Resolve<LifecycleEventHub>(), null, null, () => { });
            runner.Run(new(container));
            Assert.That((cancelled, completed), Is.EqualTo((0, 1)));
        }

        [Test]
        public void ResolverOutsideLifecycleHasAnEmptyCompletion()
        {
            using IObjectResolver container = Build();
            LifecycleCompletion completion = new InjectableResolver(container).Injected;
            int calls = 0, ended = 0;
            using var callback = completion.Subscribe(() => calls++);
            using var stream = completion.AsObservable().Subscribe(_ => calls++, _ => ended++);
            Assert.That((calls, ended), Is.EqualTo((0, 1)));
        }

        sealed class Probe : ISubscribingViewUpdater, IReleasable
        {
            readonly string name;
            readonly List<string> trace;
            UsageLifetime usage;
            internal readonly Subject<int> Signal = new();
            internal Action<string> Action;
            internal int Received;
            internal bool ReleasedWithClosedUsage;
            internal Probe(string name, List<string> trace) { this.name = name; this.trace = trace; }
            void Record(string phase) { trace.Add(name + "." + phase); Action?.Invoke(phase); }
            internal LifecycleCompletion LastView;
            internal LifecycleEventHub Events;
            public void Injection(InjectableResolver resolver)
            {
                resolver.Inject(out Events);
                Record("inject");
                resolver.Injected.Subscribe(() => Record("initialize"));
            }
            public void UpdateView(ViewContext context)
            {
                LastView = context.UpdatedView;
                Record("view");
                LastView.Subscribe(() => Record("updated"));
            }
            public void Subscribe(SubscriptionContext context)
            {
                usage = context.Lifetime;
                Signal.Subscribe(amount => Received += amount).AddTo(usage);
                Record("subscribe");
                context.Subscribed.Subscribe(() => Record("activate"));
            }
            public void Release() { ReleasedWithClosedUsage = usage == null || usage.IsDisposed; Record("release"); }
        }
    }
}
