#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using DIecast.Lifetimes;
using DIecast.Lifetimes.Pooling;
using DIecast.Prefabs;
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using NUnit.Framework;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.TestTools;

namespace DIecast.Editor
{
    // 新規生成の Mold は最初から非 active で作り、Awake は最初の表示（使用開始の最後）で1回だけ走る。
    // 以前は「生成直後に Awake・OnEnable → 所有側が非 active → 使用開始で再び active」の二重の有効化だった。
    [Category("UnityEditor")]
    public class SpawnActivationUnityTests
    {
        readonly List<GameObject> created = new();

        [UnityTest]
        public IEnumerator FactoryInstanceRunsAwakeAfterInjectionAndSubscribeAndEnablesOnce()
        {
            yield return new EnterPlayMode();
            RecordingView.Reset();
            ActivationSpawner spawner = CreateOwnerWithSpawner(out _);
            RecordingView view = spawner.Plain.Spawn();
            Assert.That(RecordingView.Record, Is.EqualTo(new[] { "inject", "subscribe", "awake", "enable" }));
            Assert.That(view.gameObject.activeSelf, Is.True);
        }

        [UnityTest]
        public IEnumerator PooledReuseKeepsOneAwakeAndOneDisableEnableRoundTrip()
        {
            yield return new EnterPlayMode();
            RecordingView.Reset();
            ActivationSpawner spawner = CreateOwnerWithSpawner(out _);
            RecordingView first = spawner.Pooled.Spawn();
            first.Events.End.OnNext(new());
            RecordingView reused = spawner.Pooled.Spawn();
            Assert.That(reused, Is.SameAs(first));
            Assert.That(CountOf("awake"), Is.EqualTo(1));
            Assert.That(CountOf("enable"), Is.EqualTo(2));
            Assert.That(CountOf("disable"), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator FailedStartNeverRunsAwakeOrDestroyOfTheComponentsAndLeavesNoObject()
        {
            yield return new EnterPlayMode();
            RecordingView.Reset();
            ActivationSpawner spawner = CreateOwnerWithSpawner(out Transform spawnParent);
            int before = spawnParent.childCount;
            SpawnExpectingFailure(spawner);
            yield return null;
            Assert.That(CountOf("awake"), Is.EqualTo(0));
            Assert.That(CountOf("destroy"), Is.EqualTo(0), "Awake が呼ばれていない個体は OnDestroy も呼ばれない");
            Assert.That(spawnParent.childCount, Is.EqualTo(before), "失敗した生成のスコープの GameObject は残らない");
        }

        // EnterPlayMode のドメイン再読み込みのあと、iterator のラムダが捕まえた変数は null に戻るので、ラムダは iterator の外に置く。
        static void SpawnExpectingFailure(ActivationSpawner spawner)
        {
            RecordingView.ThrowOnInjection = true;
            try { Assert.That(() => spawner.Plain.Spawn(), Throws.Exception); }
            finally { RecordingView.ThrowOnInjection = false; }
        }

        static int CountOf(string entry)
        {
            int count = 0;
            foreach (string recorded in RecordingView.Record)
            {
                if (recorded == entry) count++;
            }
            return count;
        }

        ActivationSpawner CreateOwnerWithSpawner(out Transform spawnParent)
        {
            GameObject template = Make("activation template");
            template.SetActive(false);
            RecordingView templateView = template.AddComponent<RecordingView>();
            MoldMetadata templateMetadata = template.AddComponent<MoldMetadata>();
            templateMetadata.EditorBake(new MonoBehaviour[] { templateView }, Array.Empty<FactoryBinding>());
            templateMetadata.EditorSetScopeType(typeof(ActivationScope));
            GameObject ownerObject = Make("activation owner");
            ownerObject.SetActive(false);
            GameObject model = Make("owner model");
            model.transform.SetParent(ownerObject.transform, false);
            ActivationSpawner spawner = model.AddComponent<ActivationSpawner>();
            spawner.Template = template;
            MoldMetadata ownerMetadata = model.AddComponent<MoldMetadata>();
            ownerMetadata.EditorBake(new MonoBehaviour[] { spawner }, Array.Empty<FactoryBinding>());
            PoolingUnityTests.OwnerScope owner = ownerObject.AddComponent<PoolingUnityTests.OwnerScope>();
            ownerObject.SetActive(true);
            var initialArguments = LifetimeArguments.Create();
            MoldTestTools.Call(owner, "Prepare", null, ownerMetadata, null, initialArguments, null, null, false);
            MoldTestTools.Call(owner, "BuildPrepared");
            MoldTestTools.Call(owner, "BeginUse", initialArguments);
            spawnParent = owner.transform;
            return spawner;
        }

        GameObject Make(string name)
        {
            GameObject instance = new(name);
            created.Add(instance);
            return instance;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            RecordingView.ThrowOnInjection = false;
            foreach (GameObject instance in created)
            {
                if (instance) UnityEngine.Object.Destroy(instance);
            }
            created.Clear();
            yield return null;
            yield return new ExitPlayMode();
        }

        public class ActivationScope : LifetimeObject
        {
            protected override void Install(ContainerInstaller installer) { }
            protected override void Register(ComponentRegister register) => register.ComponentInChild<RecordingView>();
        }

        public class ActivationSpawner : MonoBehaviour, ILifetimeSpawner
        {
            public GameObject Template;
            public PooledFactory<Func<RecordingView>> Pooled;
            public Factory<Func<RecordingView>> Plain;
            public void SpawnConfigure(SpawnerBuilder builder)
            {
                builder.Register(Template).Inject(out Pooled, maxRetained: 2);
                builder.Register(Template).Inject(out Plain);
            }
        }

        public class RecordingView : MonoBehaviour, ISubscriberComponent
        {
            public static List<string> Record = new();
            public static bool ThrowOnInjection;
            public LifecycleEventHub Events;
            public static void Reset() { Record = new(); ThrowOnInjection = false; }
            public void Injection(InjectableResolver resolver)
            {
                resolver.Inject(out Events);
                Record.Add("inject");
                if (ThrowOnInjection) throw new InvalidOperationException("injection failure for test");
            }
            public void Subscribe(SubscriptionContext context) => Record.Add("subscribe");
            void Awake() => Record.Add("awake");
            void OnEnable() => Record.Add("enable");
            void OnDisable() => Record.Add("disable");
            void OnDestroy() => Record.Add("destroy");
        }
    }
}
