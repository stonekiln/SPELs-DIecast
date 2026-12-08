using DIecast.Lifetimes;
using DIecast.Lifetimes.Pooling;
using DIecast.Prefabs;
using DIecast.Prefabs.Spawning;
using DIecast.Scopes;
using NUnit.Framework;
using System;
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
            SpawnerInjector injector = Injector((factoryType, fieldName) =>
            {
                boundFactory = factoryType;
                selectedField = fieldName;
                return arguments =>
                {
                    ContainerBuilder builder = new();
                    arguments.Register(builder);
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
            }
            finally { container?.Dispose(); }
        }

        [Test]
        public void VoidFactoryAcquiresExactlyOnceWithoutResolvingAResult()
        {
            int calls = 0;
            SpawnerInjector injector = Injector((_, _) => arguments => { calls++; return null; });
            injector.Inject(out Factory<Action> factory);
            factory.Spawn();
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void PooledInjectorBindsThePooledFactoryTypeAndPassesArguments()
        {
            Type boundFactory = null;
            string selectedField = null;
            IObjectResolver container = null;
            PooledSpawnerInjector injector = PooledInjector((factoryType, fieldName) =>
            {
                boundFactory = factoryType;
                selectedField = fieldName;
                return arguments =>
                {
                    ContainerBuilder builder = new();
                    arguments.Register(builder);
                    builder.Register<Result>(VContainer.Lifetime.Singleton);
                    return container = builder.Build();
                };
            });
            injector.Inject(out PooledFactory<Func<string, int, double, Result>> factory, "pooled");
            try
            {
                Result result = factory.Spawn("pooled", 7, 0.5);
                Assert.That((result.Text, result.Count, result.Scale), Is.EqualTo(("pooled", 7, 0.5)));
                Assert.That(boundFactory, Is.EqualTo(typeof(PooledFactory<Func<string, int, double, Result>>)));
                Assert.That(selectedField, Is.EqualTo("pooled"));
            }
            finally { container?.Dispose(); }
        }

        [Test]
        public void ActionFactoryPassesItsArgumentsWithoutResolvingAResult()
        {
            LifetimeArguments received = null;
            SpawnerInjector injector = Injector((_, _) => arguments => { received = arguments; return null; });
            injector.Inject(out Factory<Action<string, int>> factory);
            factory.Spawn("value", 3);
            ContainerBuilder builder = new();
            received.Register(builder);
            using IObjectResolver container = builder.Build();
            Assert.That((container.Resolve<string>(), container.Resolve<int>()), Is.EqualTo(("value", 3)));
        }

        [Test]
        public void PlainDelegatesAreStillAvailableFromBothInjectorsWithoutAFieldName()
        {
            Type plain = null;
            Type pooledPlain = null;
            Injector((factoryType, _) => { plain = factoryType; return arguments => null; }).Inject(out Func<int, string> _);
            PooledInjector((factoryType, _) => { pooledPlain = factoryType; return arguments => null; }).Inject(out Action<int> _);
            Assert.That(plain, Is.EqualTo(typeof(Func<int, string>)));
            Assert.That(pooledPlain, Is.EqualTo(typeof(Action<int>)));
        }

        static PooledSpawnerInjector PooledInjector(Func<Type, string, Func<LifetimeArguments, IObjectResolver>> bind)
            => (PooledSpawnerInjector)Activator.CreateInstance(typeof(PooledSpawnerInjector),
                BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { bind }, null);

        static SpawnerInjector Injector(Func<Type, string, Func<LifetimeArguments, IObjectResolver>> bind)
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
