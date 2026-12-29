#pragma warning disable 0618 // LifetimePool と LifetimePoolStorage は 2.0.0 で internal にする予告つき。内部と契約の試験では使う。
using System;
using DIecast.Lifetimes;
using DIecast.Lifetimes.Lifecycle;
using DIecast.Lifetimes.Pooling;
using DIecast.Lifetimes.Pooling.Storage;
using DIecast.Scopes;
using NUnit.Framework;
using VContainer;

namespace DIecast.Editor
{
    // static の累計なので、値そのものではなく、操作の前後の差を見る。
    public sealed class LifetimeStatisticsTests
    {
        sealed class Item { }

        [Test]
        public void PoolHitsAndMissesAreCountedSeparately()
        {
            LifetimeCounters before = LifetimeStatistics.Counters;
            using var storage = new LifetimePoolStorage<Item>(_ => new Item(), (_, _) => { }, _ => { }, _ => true);
            Item item = storage.Rent(LifetimeArguments.Create());
            storage.Return(item);
            storage.Rent(LifetimeArguments.Create());
            Assert.That(LifetimeStatistics.Counters.PoolMisses - before.PoolMisses, Is.EqualTo(1));
            Assert.That(LifetimeStatistics.Counters.PoolHits - before.PoolHits, Is.EqualTo(1));
        }

        // maxRetained が足りないことは、破棄の数で分かる（使用中と待機中の数だけでは、足りているときと区別できない）。
        [Test]
        public void ReturnsOverTheLimitAreCountedAsDiscarded()
        {
            using var storage = new LifetimePoolStorage<Item>(_ => new Item(), (_, _) => { }, _ => { }, _ => true, maxRetained: 1);
            Item first = storage.Rent(LifetimeArguments.Create());
            Item second = storage.Rent(LifetimeArguments.Create());
            storage.Return(first);
            Assert.That(storage.DiscardCount, Is.Zero);
            storage.Return(second);
            Assert.That(storage.DiscardCount, Is.EqualTo(1));
            Assert.That(storage.MissCount, Is.EqualTo(2));
            storage.Rent(LifetimeArguments.Create());
            Assert.That(storage.HitCount, Is.EqualTo(1));
        }

        sealed class Part : IInjectable
        {
            internal bool IsFailing;
            public void Injection(InjectableResolver resolver)
            {
                if (IsFailing) throw new InvalidOperationException("injection");
            }
        }

        // 開始に失敗しても終わりと対になり、「使用中」が増えたままにならない。
        [Test]
        public void StartsAndEndsStayBalancedAcrossReuseAndFailure()
        {
            var builder = new ContainerBuilder();
            builder.RegisterInstance(new LifecycleEventHub(new(), new(), new()));
            using IObjectResolver container = builder.Build();
            LifetimeCounters before = LifetimeStatistics.Counters;
            var part = new Part();
            using var runner = new LifecycleRunner(new object[] { part }, container.Resolve<LifecycleEventHub>(), null, null, () => { }, returnToPool: () => { });
            var resolver = new InjectableResolver(container);
            runner.Run(resolver);
            Assert.That(LifetimeStatistics.Counters.InUse - before.InUse, Is.EqualTo(1));
            runner.EndForOwner();
            part.IsFailing = true;
            Assert.That(() => runner.Run(resolver), Throws.InvalidOperationException);
            Assert.That(LifetimeStatistics.Counters.Started - before.Started, Is.EqualTo(2));
            Assert.That(LifetimeStatistics.Counters.InUse, Is.EqualTo(before.InUse));
        }
    }
}
