#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using DIecast.Events;
using DIecast.Lifetimes;
using DIecast.Prefabs.Catalogs.Entries;
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using DIecast.Testing;
using NUnit.Framework;
using System;
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

namespace DIecast.Editor
{
    // テストの補助（L4）。親のサービスを登録し、Mold を生成して終わらせ、イベントを記録できる。
    public class MoldTestHostUnityTests
    {
        [UnityTest]
        public IEnumerator SpawnsWithParentServicesAndRecordsEvents([Values(false, true)] bool rootIsScope)
        {
            yield return new EnterPlayMode();
            SpawnAndCheck(rootIsScope);
        }

        [Test]
        public void RejectsEditMode()
            => Assert.That(() => new MoldTestHost(), Throws.InvalidOperationException);

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
        }

        // EnterPlayMode の後はラムダの捕捉が使えないので、本体は別のメソッドにする。
        static void SpawnAndCheck(bool rootIsScope)
        {
            GameObject template = new("test host template");
            template.SetActive(false);
            PingView view = template.AddComponent<PingView>();
            MoldMetadata metadata = template.AddComponent<MoldMetadata>();
            metadata.EditorBake(new MonoBehaviour[] { view }, Array.Empty<FactoryBinding>());
            metadata.EditorSetScopeType(typeof(PingScope));
            metadata.EditorSetRootIsScope(rootIsScope);
            try
            {
                SpawnedMold second;
                using (MoldTestHost host = new(builder => builder.RegisterEvent<PingEvent>()))
                using (EventRecorder<PingEvent> pings = new(host.Resolve<EventPort<PingEvent>>()))
                {
                    SpawnedMold first = host.Spawn(template, "first");
                    second = host.Spawn(template, "second");
                    Assert.That(pings.Events.Select(ping => ping.Name), Is.EqualTo(new[] { "first", "second" }));
                    Assert.That(first.IsActive, Is.True);
                    Assert.That(first.GameObject.activeInHierarchy, Is.True);
                    Assert.That(first.Resolve<PingView>().gameObject, Is.SameAs(first.GameObject));
                    first.End();
                    Assert.That(first.IsActive, Is.False);
                    pings.Clear();
                    Assert.That(pings.Events, Is.Empty);
                }
                Assert.That(second.IsActive, Is.False);
                Assert.That(() => second.Resolve<PingView>(), Throws.InstanceOf<ObjectDisposedException>());
            }
            finally { UnityEngine.Object.DestroyImmediate(template); }
        }

        public record PingEvent(string Name) : EventObject;

        public class PingScope : LifetimeObject { }

        public class PingView : MonoBehaviour, ISubscriberComponent
        {
            EventPort<PingEvent> pings;
            string label;

            public void Injection(InjectableResolver resolver)
            {
                resolver.Inject(out pings);
                resolver.Inject(out label);
            }

            public void Subscribe(SubscriptionContext context) => pings.OnNext(new PingEvent(label));
        }
    }
}
