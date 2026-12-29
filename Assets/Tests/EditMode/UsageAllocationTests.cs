using System;
using System.Collections.Generic;
using System.Threading;
using DIecast.Lifetimes;
using DIecast.Lifetimes.Lifecycle;
using DIecast.Scopes;
using NUnit.Framework;
using R3;
using VContainer;

namespace DIecast.Editor
{
    // 使用ごとの割当を遅らせた後も、外から見える契約（同一性・取り消し・古い参照の切り離し）が変わらないこと。
    public sealed class UsageAllocationTests
    {
        [Test]
        public void TokenIsTheSameDuringAUseAndCanceledAfterIt()
        {
            var usage = new UsageLifetime();
            CancellationToken first = usage.Token;
            Assert.That(usage.Token, Is.EqualTo(first));
            Assert.That(first.IsCancellationRequested, Is.False);
            ((System.IDisposable)usage).Dispose();
            Assert.That(first.IsCancellationRequested, Is.True);
            Assert.That(usage.Token, Is.EqualTo(first));
        }

        [Test]
        public void TokenTakenForTheFirstTimeAfterTheEndIsAlreadyCanceled()
        {
            var usage = new UsageLifetime();
            ((System.IDisposable)usage).Dispose();
            bool isNotified = false;
            CancellationToken token = usage.Token;
            token.Register(() => isNotified = true);
            Assert.That(token.CanBeCanceled && token.IsCancellationRequested, Is.True);
            Assert.That(isNotified, Is.True);
        }

        // 後始末の途中では、まだ取り消されていない。ここで初めて取られた Token も、最後には取り消す。
        [Test]
        public void TokenTakenDuringCleanupIsCanceledAtTheEnd()
        {
            var usage = new UsageLifetime();
            CancellationToken token = default;
            bool wasCanceledInside = true;
            Disposable.Create(() =>
            {
                token = usage.Token;
                wasCanceledInside = token.IsCancellationRequested;
            }).AddTo(usage);
            ((System.IDisposable)usage).Dispose();
            Assert.That(wasCanceledInside, Is.False);
            Assert.That(token.IsCancellationRequested, Is.True);
        }

        [Test]
        public void TokenIsOneObjectAcrossThreads()
        {
            for (int round = 0; round < 200; round++)
            {
                var usage = new UsageLifetime();
                var tokens = new CancellationToken[8];
                System.Threading.Tasks.Parallel.For(0, tokens.Length, index => tokens[index] = usage.Token);
                Assert.That(new HashSet<CancellationToken>(tokens), Has.Count.EqualTo(1));
                ((System.IDisposable)usage).Dispose();
            }
        }

        sealed class HubUser : IInjectable
        {
            internal readonly List<LifecycleEventHub> Hubs = new();
            internal bool IsAsking = true;
            public void Injection(InjectableResolver resolver)
            {
                if (!IsAsking) return;
                resolver.Inject(out LifecycleEventHub first);
                resolver.Inject(out LifecycleEventHub second);
                Assert.That(second, Is.SameAs(first), "同じ使用の中では同じ Hub");
                Hubs.Add(first);
            }
        }

        static LifecycleRunner PooledRunner(IObjectResolver container, HubUser user, Action returned, Action destroyed)
            => new(new object[] { user }, container.Resolve<LifecycleEventHub>(), null, null, destroyed, returnToPool: returned);

        static IObjectResolver Container()
        {
            var builder = new ContainerBuilder();
            builder.RegisterInstance(new LifecycleEventHub(new(), new(), new()));
            return builder.Build();
        }

        [Test]
        public void EachUseHasItsOwnHubAndTheOldOneNoLongerEndsAnything()
        {
            using IObjectResolver container = Container();
            var user = new HubUser();
            int returns = 0;
            using LifecycleRunner runner = PooledRunner(container, user, () => returns++, () => { });
            var resolver = new InjectableResolver(container);

            runner.Run(resolver);
            LifecycleEventHub old = user.Hubs[0];
            old.End.OnNext(new EndRequest());
            Assert.That(returns, Is.EqualTo(1));
            Assert.That(user.Hubs[1], Is.SameAs(old), "返却時の再注入は、終わった使用の Hub を渡す");

            runner.Run(resolver);
            Assert.That(user.Hubs[2], Is.Not.SameAs(old));
            old.End.OnNext(new EndRequest());
            old.Destroy.OnNext(new DestroyRequest());
            Assert.That(runner.State, Is.EqualTo(LifecycleState.Active));
            user.Hubs[2].End.OnNext(new EndRequest());
            Assert.That(returns, Is.EqualTo(2));
        }

        // 使用中は Hub を求めず、返却時の再注入で初めて求める部品。完了済みの Hub を渡し、待機中の個体を動かさせない。
        [Test]
        public void HubAskedForTheFirstTimeOnReturnIsAlreadyCompleted()
        {
            using IObjectResolver container = Container();
            var user = new HubUser { IsAsking = false };
            bool isDestroyed = false;
            using LifecycleRunner runner = PooledRunner(container, user, () => { }, () => isDestroyed = true);
            runner.Run(new InjectableResolver(container));
            user.IsAsking = true;
            runner.EndForOwner();
            Assert.That(user.Hubs, Has.Count.EqualTo(1));

            bool isCompleted = false;
            user.Hubs[0].End.Subscribe(_ => { }, _ => isCompleted = true);
            user.Hubs[0].Destroy.OnNext(new DestroyRequest());
            Assert.That(isCompleted, Is.True);
            Assert.That(isDestroyed, Is.False);
            Assert.That(runner.State, Is.EqualTo(LifecycleState.Released));
        }
    }
}
