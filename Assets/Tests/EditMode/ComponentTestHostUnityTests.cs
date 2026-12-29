using DIecast.Events;
using DIecast.Lifetimes;
using DIecast.Lifetimes.Lifecycle;
using DIecast.Prefabs;
using DIecast.Scopes;
using DIecast.Testing;
using NUnit.Framework;
using R3;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

namespace DIecast.Editor
{
    // Mold を作らずに、部品を使い回すテストの補助（LifecycleRunner と LifetimeArguments の代わり）。
    public class ComponentTestHostUnityTests
    {
        [UnityTest]
        public IEnumerator ReusesComponentsWithNewArguments()
        {
            yield return new EnterPlayMode();
            Reuse();
            yield return null;
        }

        [UnityTest]
        public IEnumerator RejectsSpawnersAndChangedArgumentTypes()
        {
            yield return new EnterPlayMode();
            Reject();
        }

        [Test]
        public void RejectsEditMode()
        {
            GameObject root = new("component host");
            try { Assert.That(() => new ComponentTestHost(root), Throws.InvalidOperationException); }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
        }

        // EnterPlayMode の後はラムダの捕捉が使えないので、本体は別のメソッドにする。
        static void Reuse()
        {
            GameObject root = new("component host");
            Counter counter = root.AddComponent<Counter>();
            GameObject child = new("child");
            child.transform.SetParent(root.transform);
            Plain plain = child.AddComponent<Plain>();
            List<string> log = new();
            using (ComponentTestHost host = new(root, builder =>
            {
                builder.RegisterEvent<PingEvent>();
                builder.RegisterInstance(plain);
                builder.RegisterBuildCallback(container => container.Resolve<EventPort<PingEvent>>().Subscribe(ping => log.Add(ping.Name)));
            }))
            {
                Assert.That(host.State, Is.EqualTo(LifecycleState.Created));
                Assert.That(root.activeSelf, Is.False);
                host.Begin("first");
                Assert.That(host.State, Is.EqualTo(LifecycleState.Active));
                Assert.That(root.activeSelf, Is.True);
                Assert.That(host.Resolve<Counter>(), Is.SameAs(counter));
                Assert.That(counter.Plain, Is.SameAs(plain));
                Assert.That(counter.Label, Is.EqualTo("first"));

                host.End();
                Assert.That(host.State, Is.EqualTo(LifecycleState.Released));
                Assert.That(root.activeSelf, Is.False);
                Assert.That(counter.Releases, Is.EqualTo(1));

                host.Begin("second");
                Assert.That(counter.Label, Is.EqualTo("second"));
                counter.Lifecycle.End.OnNext(new());
                Assert.That(host.State, Is.EqualTo(LifecycleState.Released));
                Assert.That(counter.Releases, Is.EqualTo(2));
                Assert.That(log, Is.EqualTo(new[] { "first", "second" }));

                host.Begin("third");
            }
            Assert.That(counter.Releases, Is.EqualTo(3));
        }

        static void Reject()
        {
            GameObject root = new("component host");
            Counter counter = root.AddComponent<Counter>();
            Plain plain = root.AddComponent<Plain>();
            // register で登録した部品は、自動登録と重ならない。
            using (ComponentTestHost host = new(root, builder =>
            {
                builder.RegisterEvent<PingEvent>();
                builder.RegisterInstance(plain);
                builder.RegisterInstance(counter);
            }))
            {
                Assert.That(() => host.Resolve<Counter>(), Throws.InvalidOperationException);
                host.Begin("first");
                host.End();
                Assert.That(() => host.Begin(1), Throws.ArgumentException);
            }
            GameObject spawnerRoot = new("spawner host");
            spawnerRoot.AddComponent<Spawning>();
            Assert.That(() => new ComponentTestHost(spawnerRoot), Throws.ArgumentException.With.Message.Contains("SPELS0126"));
        }

        public record PingEvent(string Name) : EventObject;

        public class Plain : MonoBehaviour { }

        public class Counter : MonoBehaviour, ISubscriberComponent, IReleasable
        {
            EventPort<PingEvent> pings;

            public string Label { get; private set; }
            public int Releases { get; private set; }
            public Plain Plain { get; private set; }
            public LifecycleEventHub Lifecycle { get; private set; }

            public void Injection(InjectableResolver resolver)
            {
                resolver.Inject(out pings);
                resolver.Inject(out LifecycleEventHub lifecycle);
                Lifecycle = lifecycle;
                resolver.Inject(out Plain plain);
                Plain = plain;
                resolver.Inject(out string label);
                Label = label;
            }

            public void Subscribe(SubscriptionContext context) => pings.OnNext(new PingEvent(Label));

            public void Release() => Releases++;
        }

        public class Spawning : MonoBehaviour, ILifetimeSpawner
        {
            public void SpawnConfigure(SpawnerBuilder builder) { }
        }
    }
}
