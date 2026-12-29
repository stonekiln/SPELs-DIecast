#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using DIecast.Lifetimes;
using DIecast.Lifetimes.Pooling;
using DIecast.Prefabs;
using DIecast.Prefabs.Spawning;
using DIecast.Scopes;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Reflection;
using VContainer;

namespace DIecast.Editor
{
    public class FactoryTests
    {
        [Test]
        public void TypedFactoryPassesThreeArgumentsAndResolvesTheResult()
        {
            IObjectResolver container = null;
            Type boundFactory = null;
            string selectedField = null;
            int boundRetained = -1;
            SpawnerInjector injector = Injector((factoryType, fieldName, maxRetained) =>
            {
                boundFactory = factoryType;
                selectedField = fieldName;
                boundRetained = maxRetained;
                return arguments =>
                {
                    ContainerBuilder builder = new();
                    // 本物の個体と同じく、使い回しの入れ物は複製して持つ（元は呼び出しの後に空になる）。
                    arguments.Own().Register(builder);
                    builder.Register<Result>(VContainer.Lifetime.Singleton);
                    return container = builder.Build();
                };
            });
            injector.Inject(out Factory<Func<string, int, double, Result>> factory, "threeArguments");
            try
            {
                Result result = factory.Spawn("test", 42, 1.5);
                Assert.That((result.Text, result.Count, result.Scale), Is.EqualTo(("test", 42, 1.5)));
                Assert.That(boundFactory, Is.EqualTo(typeof(Factory<Func<string, int, double, Result>>)));
                Assert.That(selectedField, Is.EqualTo("threeArguments"));
                Assert.That(boundRetained, Is.EqualTo(0), "Factoryはプールしない");
            }
            finally { container?.Dispose(); }
        }

        [Test]
        public void VoidFactoryAcquiresExactlyOnceWithoutResolvingAResult()
        {
            int calls = 0;
            SpawnerInjector injector = Injector((_, _, _) => arguments => { calls++; return null; });
            injector.Inject(out Factory<Action> factory);
            factory.Spawn();
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void PooledFactoryBindsItsTypeAndTheRetainedCountAndPassesArguments()
        {
            Type boundFactory = null;
            string selectedField = null;
            int boundRetained = -1;
            IObjectResolver container = null;
            SpawnerInjector injector = Injector((factoryType, fieldName, maxRetained) =>
            {
                boundFactory = factoryType;
                selectedField = fieldName;
                boundRetained = maxRetained;
                return arguments =>
                {
                    ContainerBuilder builder = new();
                    // 本物の個体と同じく、使い回しの入れ物は複製して持つ（元は呼び出しの後に空になる）。
                    arguments.Own().Register(builder);
                    builder.Register<Result>(VContainer.Lifetime.Singleton);
                    return container = builder.Build();
                };
            });
            injector.Inject(out PooledFactory<Func<string, int, double, Result>> factory, "pooled", maxRetained: 8);
            try
            {
                Result result = factory.Spawn("pooled", 7, 0.5);
                Assert.That((result.Text, result.Count, result.Scale), Is.EqualTo(("pooled", 7, 0.5)));
                Assert.That(boundFactory, Is.EqualTo(typeof(PooledFactory<Func<string, int, double, Result>>)));
                Assert.That(selectedField, Is.EqualTo("pooled"));
                Assert.That(boundRetained, Is.EqualTo(8));
            }
            finally { container?.Dispose(); }
        }

        [Test]
        public void PooledFactoryUsesTheDefaultRetainedCountAndRejectsNonPositiveCounts()
        {
            int boundRetained = -1;
            SpawnerInjector injector = Injector((_, _, maxRetained) => { boundRetained = maxRetained; return arguments => null; });
            injector.Inject(out PooledFactory<Action<int>> _);
            Assert.That(boundRetained, Is.EqualTo(SpawnerInjector.DefaultMaxRetained));
            boundRetained = -1;
            Assert.Throws<ArgumentOutOfRangeException>(() => injector.Inject(out PooledFactory<Action<int>> _, maxRetained: 0));
            Assert.That(boundRetained, Is.EqualTo(-1), "不正な保持数では束縛しない");
        }

        [Test]
        public void ActionFactoryPassesItsArgumentsWithoutResolvingAResult()
        {
            LifetimeArguments received = null;
            SpawnerInjector injector = Injector((_, _, _) => arguments => { received = arguments.Own(); return null; });
            injector.Inject(out Factory<Action<string, int>> factory);
            factory.Spawn("value", 3);
            ContainerBuilder builder = new();
            received.Register(builder);
            using IObjectResolver container = builder.Build();
            Assert.That((container.Resolve<string>(), container.Resolve<int>()), Is.EqualTo(("value", 3)));
        }

        [Test]
        public void PlainDelegatesAreNotPooledAndNeedNoFieldName()
        {
            Type plain = null;
            int plainRetained = -1;
            Injector((factoryType, _, maxRetained) => { plain = factoryType; plainRetained = maxRetained; return arguments => null; })
                .Inject(out Func<int, string> _);
            Assert.That(plain, Is.EqualTo(typeof(Func<int, string>)));
            Assert.That(plainRetained, Is.EqualTo(0));
        }

        [Test]
        public void DuplicateArgumentTypesStillThrowAtTheCallWhenTheFactoryIsReused()
        {
            SpawnerInjector injector = Injector((_, _, _) => arguments => null);
            injector.Inject(out Factory<Action<int, int>> factory);
            Assert.Throws<ArgumentException>(() => factory.Spawn(1, 2));
            Assert.Throws<ArgumentException>(() => factory.Spawn(3, 4));
        }

        [Test]
        public void ReusedArgumentContainerIsEmptyAfterTheCallAndEachCallSeesItsOwnValues()
        {
            List<int> seen = new();
            LifetimeArguments shared = null;
            SpawnerInjector injector = Injector((_, _, _) => arguments =>
            {
                shared ??= arguments;
                Assert.That(arguments, Is.SameAs(shared), "再入しなければ同じ入れ物を使い回す");
                ContainerBuilder owned = new();
                arguments.Own().Register(owned);
                using IObjectResolver ownedContainer = owned.Build();
                seen.Add(ownedContainer.Resolve<int>());
                return null;
            });
            injector.Inject(out Factory<Action<int>> factory);
            factory.Spawn(11);
            factory.Spawn(22);
            Assert.That(seen, Is.EqualTo(new[] { 11, 22 }));
            ContainerBuilder builder = new();
            shared.Register(builder);
            using IObjectResolver container = builder.Build();
            Assert.That(container.Resolve<int>(), Is.Zero, "呼び出しのあとに値を持ち続けない");
        }

        static SpawnerInjector Injector(Func<Type, string, int, Func<LifetimeArguments, IObjectResolver>> bind)
            => (SpawnerInjector)Activator.CreateInstance(typeof(SpawnerInjector),
                BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { bind }, null);

        public class Result
        {
            public string Text { get; }
            public int Count { get; }
            public double Scale { get; }
            public Result(string text, int count, double scale) { Text = text; Count = count; Scale = scale; }
        }
    }
}
