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
    /// <summary>IOwnershipTracker を、DI で受け取ってプールの貸し出しと返却をまたいで使う。規則そのものの試験は OwnedObjectsTests。</summary>
    [Category("UnityEditor")]
    public class OwnershipTrackerUnityTests
    {
        readonly List<GameObject> created = new();

        [UnityTest]
        public IEnumerator InjectedTrackerFollowsThePooledUseAndTheScope()
        {
            yield return new EnterPlayMode();
            GameObject template = Make("tracker template");
            template.SetActive(false);
            TrackerView templateView = template.AddComponent<TrackerView>();
            MoldMetadata templateMetadata = template.AddComponent<MoldMetadata>();
            templateMetadata.EditorBake(new MonoBehaviour[] { templateView }, Array.Empty<FactoryBinding>());
            templateMetadata.EditorSetScopeType(typeof(TrackerScope));
            GameObject ownerObject = Make("tracker owner");
            ownerObject.SetActive(false);
            GameObject model = Make("tracker owner model");
            model.transform.SetParent(ownerObject.transform, false);
            TrackerSpawner spawner = model.AddComponent<TrackerSpawner>();
            spawner.Template = template;
            MoldMetadata ownerMetadata = model.AddComponent<MoldMetadata>();
            ownerMetadata.EditorBake(new MonoBehaviour[] { spawner }, Array.Empty<FactoryBinding>());
            OwnerScope owner = ownerObject.AddComponent<OwnerScope>();
            ownerObject.SetActive(true);
            var initialArguments = LifetimeArguments.Create();
            MoldTestTools.Call(owner, "Prepare", null, ownerMetadata, null, initialArguments, null, null, false);
            MoldTestTools.Call(owner, "BuildPrepared");
            MoldTestTools.Call(owner, "BeginUse", initialArguments);

            TrackerView view = spawner.Factory.Spawn(new Payload("first"));
            IOwnershipTracker tracker = view.Tracker;
#pragma warning disable 0618 // 以前の型で受け取っても、同じ持ち主につながる。
            Assert.That(view.Legacy, Is.SameAs(tracker));
#pragma warning restore 0618
            GameObject forUse = Make("for use");
            GameObject forScope = Make("for scope");
            GameObject closedPopup = Make("closed popup");
            closedPopup.SetActive(false);
            tracker.Track(forUse, OwnedLifetime.Usage);
            tracker.Track(forScope);
            tracker.Track(closedPopup, OwnedLifetime.Scope, OwnedVisibility.Restore);
            Assert.That((forUse.activeSelf, forScope.activeSelf, closedPopup.activeSelf), Is.EqualTo((true, true, false)));
            closedPopup.SetActive(true);

            view.Events.End.OnNext(new());
            Assert.That((forScope.activeSelf, closedPopup.activeSelf), Is.EqualTo((false, false)));
            AssertUsageIsRejected(tracker, Make("late"));
            yield return null;
            Assert.That((bool)forUse, Is.False, "この使用だけの対象は、返却で破棄する");
            Assert.That((bool)forScope, Is.True, "スコープの対象は、プールへ返っても残る");

            TrackerView reused = spawner.Factory.Spawn(new Payload("second"));
            Assert.That(reused, Is.SameAs(view));
            Assert.That((forScope.activeSelf, closedPopup.activeSelf), Is.EqualTo((true, false)));

            owner.Container.Resolve<LifecycleEventHub>().Destroy.OnNext(new());
            yield return null;
            Assert.That((bool)forScope, Is.False);
            Assert.That((bool)closedPopup, Is.False);
        }

        // ラムダは引数だけを捕まえる。テスト本体の局所変数を捕まえると、入れ物が EnterPlayMode の前に作られ、再読み込みで失われる。
        static void AssertUsageIsRejected(IOwnershipTracker tracker, GameObject target)
            => Assert.That(() => tracker.Track(target, OwnedLifetime.Usage), Throws.InvalidOperationException.With.Message.Contains("SPELS0109"));

        GameObject Make(string name)
        {
            GameObject instance = new(name);
            created.Add(instance);
            return instance;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (GameObject instance in created)
            {
                if (instance) UnityEngine.Object.Destroy(instance);
            }
            created.Clear();
            yield return null;
            yield return new ExitPlayMode();
        }

        public record Payload(string Name);
        public class OwnerScope : LifetimeObject
        {
            protected override void Install(ContainerInstaller installer) { }
            protected override void Register(ComponentRegister register) { }
        }
        public class TrackerScope : LifetimeObject
        {
            protected override void Install(ContainerInstaller installer) { }
            protected override void Register(ComponentRegister register) => register.ComponentInChild<TrackerView>();
        }
        public class TrackerSpawner : MonoBehaviour, ILifetimeSpawner
        {
            public GameObject Template;
            public PooledFactory<Func<Payload, TrackerView>> Factory;
            public void SpawnConfigure(SpawnerBuilder builder) => builder.Register(Template).Inject(out Factory, maxRetained: 1);
        }
        public class TrackerView : MonoBehaviour, IInjectable
        {
            public IOwnershipTracker Tracker;
#pragma warning disable 0618
            public LifetimeOwnership Legacy;
#pragma warning restore 0618
            public LifecycleEventHub Events;

            public void Injection(InjectableResolver resolver)
            {
                resolver.Inject(out Tracker);
                resolver.Inject(out Legacy);
                resolver.Inject(out Events);
            }
        }
    }
}
