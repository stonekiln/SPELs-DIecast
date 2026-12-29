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
using VContainer;

namespace DIecast.Editor
{
    // Factory は引数の入れ物を使い回す。個体が自分の引数を持ち続け、ほかの Spawn で変わらないことを、実際の生成経路で確かめる。
    [Category("UnityEditor")]
    public class FactoryArgumentsUnityTests
    {
        readonly List<GameObject> created = new();

        [UnityTest]
        public IEnumerator PooledFactoryInstancesKeepTheirOwnArgumentsAndReuseTakesTheNewOnes()
        {
            yield return new EnterPlayMode();
            ArgumentSpawner spawner = CreateOwnerWithSpawner();
            ArgumentView first = spawner.Pooled.Spawn(new PoolingUnityTests.Payload("A"));
            ArgumentView second = spawner.Pooled.Spawn(new PoolingUnityTests.Payload("B"));
            Assert.That(second, Is.Not.SameAs(first));
            Assert.That(first.CurrentName, Is.EqualTo("A"), "2つ目の Spawn で、貸出中の1つ目の引数が変わらない");
            Assert.That(second.CurrentName, Is.EqualTo("B"));

            first.Events.End.OnNext(new());
            ArgumentView reused = spawner.Pooled.Spawn(new PoolingUnityTests.Payload("C"));
            Assert.That(reused, Is.SameAs(first));
            Assert.That(reused.CurrentName, Is.EqualTo("C"));
            Assert.That(second.CurrentName, Is.EqualTo("B"));
        }

        [UnityTest]
        public IEnumerator PlainFactoryInstancesKeepTheirOwnArguments()
        {
            yield return new EnterPlayMode();
            ArgumentSpawner spawner = CreateOwnerWithSpawner();
            ArgumentView first = spawner.Plain.Spawn(new PoolingUnityTests.Payload("A"));
            ArgumentView second = spawner.Plain.Spawn(new PoolingUnityTests.Payload("B"));
            Assert.That(first.CurrentName, Is.EqualTo("A"));
            Assert.That(second.CurrentName, Is.EqualTo("B"));
        }

        [UnityTest]
        public IEnumerator SpawnFromInsideTheStartOfTheSameFactoryGivesEachCallItsOwnArguments()
        {
            yield return new EnterPlayMode();
            ArgumentSpawner spawner = CreateOwnerWithSpawner();
            ArgumentView outer = SpawnWithNestedSpawn(spawner, out ArgumentView inner);
            Assert.That(outer.CurrentName, Is.EqualTo("outer"));
            Assert.That(inner, Is.Not.Null);
            Assert.That(inner.CurrentName, Is.EqualTo("inner"));
        }

        // EnterPlayMode のドメイン再読み込みのあと、テストの iterator のラムダが捕まえたローカル変数は null に戻る。
        // ラムダと、それが捕まえる変数は iterator の外に出して、再読み込みの影響を受けないようにする。
        static ArgumentView SpawnWithNestedSpawn(ArgumentSpawner spawner, out ArgumentView inner)
        {
            ArgumentView innerView = null;
            bool entered = false;
            ArgumentView.AfterInjection = () =>
            {
                if (entered) return;
                entered = true;
                innerView = spawner.Plain.Spawn(new PoolingUnityTests.Payload("inner"));
            };
            try
            {
                ArgumentView outerView = spawner.Plain.Spawn(new PoolingUnityTests.Payload("outer"));
                inner = innerView;
                return outerView;
            }
            finally { ArgumentView.AfterInjection = null; }
        }

        ArgumentSpawner CreateOwnerWithSpawner()
        {
            GameObject template = Make("argument template");
            template.SetActive(false);
            ArgumentView templateView = template.AddComponent<ArgumentView>();
            MoldMetadata templateMetadata = template.AddComponent<MoldMetadata>();
            templateMetadata.EditorBake(new MonoBehaviour[] { templateView }, Array.Empty<FactoryBinding>());
            templateMetadata.EditorSetScopeType(typeof(ArgumentScope));
            GameObject ownerObject = Make("argument owner");
            ownerObject.SetActive(false);
            GameObject model = Make("owner model");
            model.transform.SetParent(ownerObject.transform, false);
            ArgumentSpawner spawner = model.AddComponent<ArgumentSpawner>();
            spawner.Template = template;
            MoldMetadata ownerMetadata = model.AddComponent<MoldMetadata>();
            ownerMetadata.EditorBake(new MonoBehaviour[] { spawner }, Array.Empty<FactoryBinding>());
            PoolingUnityTests.OwnerScope owner = ownerObject.AddComponent<PoolingUnityTests.OwnerScope>();
            ownerObject.SetActive(true);
            var initialArguments = LifetimeArguments.Create();
            MoldTestTools.Call(owner, "Prepare", null, ownerMetadata, null, initialArguments, null, null, false);
            MoldTestTools.Call(owner, "BuildPrepared");
            MoldTestTools.Call(owner, "BeginUse", initialArguments);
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
            ArgumentView.AfterInjection = null;
            foreach (GameObject instance in created)
            {
                if (instance) UnityEngine.Object.Destroy(instance);
            }
            created.Clear();
            yield return null;
            yield return new ExitPlayMode();
        }

        public class ArgumentScope : LifetimeObject
        {
            protected override void Install(ContainerInstaller installer) { }
            protected override void Register(ComponentRegister register) => register.ComponentInChild<ArgumentView>();
        }

        public class ArgumentSpawner : MonoBehaviour, ILifetimeSpawner
        {
            public GameObject Template;
            public PooledFactory<Func<PoolingUnityTests.Payload, ArgumentView>> Pooled;
            public Factory<Func<PoolingUnityTests.Payload, ArgumentView>> Plain;
            public void SpawnConfigure(SpawnerBuilder builder)
            {
                builder.Register(Template).Inject(out Pooled, maxRetained: 2);
                builder.Register(Template).Inject(out Plain);
            }
        }

        public class ArgumentView : MonoBehaviour, IInjectable
        {
            public static Action AfterInjection;
            public LifecycleEventHub Events;
            IObjectResolver container;
            // 引数は注入時の値ではなく、いまのコンテナから解決して確かめる（入れ物が書き換わっていないかを見るため）。
            public string CurrentName => container.Resolve<PoolingUnityTests.Payload>().Name;
            public void Injection(InjectableResolver resolver)
            {
                resolver.Inject(out Events);
                resolver.Inject(out container);
                AfterInjection?.Invoke();
            }
        }
    }
}
