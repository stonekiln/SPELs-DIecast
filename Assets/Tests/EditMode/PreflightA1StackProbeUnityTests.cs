#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using DIecast.Lifetimes;
using DIecast.Lifetimes.Pooling;
using DIecast.Prefabs;
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using NUnit.Framework;
using R3;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using Debug = UnityEngine.Debug;

namespace DIecast.Editor
{
    /// <summary>
    /// 1.1.4 A1 の実装後のフレーム数と割当を、実際の Factory／PooledFactory を通して数える。
    /// 経路ごとの予測は docs/spels-optimization-plan/B0-a1-impl-predictions.md に、測定の前に固定してある。
    /// 測る場所: R = スコープの Register（登録時）、I = Injection（完了通知以外）、C = Injected.Subscribe(Action)、O = Injected.AsObservable().Subscribe。
    /// 結果はログの「PROBE|A1FRAMES|経路|場所|フレーム数」の行に出す。
    /// 割当は、Editor（Mono）の管理ヒープの増分では若い世代の割当が反映されず数えられないので、ここでは測らない（B5 の GC 計測で見る）。
    /// 契約を固定するテストではないので通常の全件実行には含めない（-testFilter PreflightA1StackProbeUnityTests）。
    /// </summary>
    [Explicit("1.1.4 A1 の経路ごとのフレーム数用。-testFilter PreflightA1StackProbeUnityTests で実行する。")]
    [Category("PreflightProbe")]
    public class PreflightA1StackProbeUnityTests
    {
        readonly List<GameObject> created = new();

        // 測定中の経路名。入れ子の内側は、外側の完了通知の中で一時的に差し替える。
        static string path = "";
        static bool nestOnce;
        static ProbeSpawner current;
        static readonly List<(string path, string place, int frames)> Frames = new();

        static void Record(string place)
        {
            Frames.Add((path, place, new StackTrace().FrameCount));
        }

        [UnityTest]
        public IEnumerator FramesByPath()
        {
            yield return new EnterPlayMode();
            Frames.Clear();
            nestOnce = false;
            ProbeSpawner spawner = CreateOwnerWithSpawner();
            current = spawner;

            path = "plain-cold";
            spawner.Plain.Spawn(new PoolingUnityTests.Payload("a"));

            path = "pooled-cold";
            ProbeView pooled = spawner.Pooled.Spawn(new PoolingUnityTests.Payload("b"));

            // 返却して再貸出（hit）。
            pooled.Events.End.OnNext(new());
            path = "pooled-hit";
            ProbeView again = spawner.Pooled.Spawn(new PoolingUnityTests.Payload("c"));
            Assert.That(again, Is.SameAs(pooled), "hit のはずが新規に作られた");

            path = "plain-cold-action";
            spawner.PlainAction.Spawn();

            // 外側の完了通知（C）の中から、非プールの別の使用を開始する。
            path = "nested-outer";
            nestOnce = true;
            spawner.Plain.Spawn(new PoolingUnityTests.Payload("outer"));
            nestOnce = false;

            foreach ((string name, string place, int frames) in Frames) Debug.Log("PROBE|A1FRAMES|" + name + "|" + place + "|" + frames);
        }

        ProbeSpawner CreateOwnerWithSpawner()
        {
            GameObject template = Make("a1 probe template");
            template.SetActive(false);
            ProbeView templateView = template.AddComponent<ProbeView>();
            MoldMetadata templateMetadata = template.AddComponent<MoldMetadata>();
            templateMetadata.EditorBake(new MonoBehaviour[] { templateView }, Array.Empty<FactoryBinding>());
            templateMetadata.EditorSetScopeType(typeof(ProbeScope));
            GameObject ownerObject = Make("a1 probe owner");
            ownerObject.SetActive(false);
            GameObject model = Make("a1 owner model");
            model.transform.SetParent(ownerObject.transform, false);
            ProbeSpawner spawner = model.AddComponent<ProbeSpawner>();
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
            nestOnce = false;
            foreach (GameObject instance in created)
            {
                if (instance) UnityEngine.Object.Destroy(instance);
            }
            created.Clear();
            yield return null;
            yield return new ExitPlayMode();
        }

        public class ProbeScope : LifetimeObject
        {
            protected override void Install(ContainerInstaller installer) { }

            protected override void Register(ComponentRegister register)
            {
                Record("R");
                register.ComponentInChild<ProbeView>();
            }
        }

        public class ProbeSpawner : MonoBehaviour, ILifetimeSpawner
        {
            public GameObject Template;
            public PooledFactory<Func<PoolingUnityTests.Payload, ProbeView>> Pooled;
            public Factory<Func<PoolingUnityTests.Payload, ProbeView>> Plain;
            public Factory<Action> PlainAction;

            public void SpawnConfigure(SpawnerBuilder builder)
            {
                builder.Register(Template).Inject(out Pooled, maxRetained: 2);
                builder.Register(Template).Inject(out Plain);
                builder.Register(Template).Inject(out PlainAction);
            }
        }

        public class ProbeView : MonoBehaviour, IInjectable
        {
            public LifecycleEventHub Events;

            public void Injection(InjectableResolver resolver)
            {
                resolver.Inject(out Events);
                Record("I");
                string owner = path;
                resolver.Injected.Subscribe(() =>
                {
                    Record("C");
                    if (nestOnce && owner == "nested-outer")
                    {
                        nestOnce = false;
                        path = "nested-inner";
                        try { current.Plain.Spawn(new PoolingUnityTests.Payload("inner")); }
                        finally { path = owner; }
                    }
                });
                resolver.Injected.AsObservable().Subscribe(_ => Record("O"));
            }
        }
    }
}
