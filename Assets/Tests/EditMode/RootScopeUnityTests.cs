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
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Diagnostics;
using VContainer.Unity;

namespace DIecast.Editor
{
    // Mold のルートがスコープになる形（J3）と、表示親が先に壊れるときの後始末（J-R5）。
    // 従来の形は、同じ手順で流して、表示親の見張りが今の振る舞いを壊していないことを確かめる。
    [Category("UnityEditor")]
    public class RootScopeUnityTests
    {
        readonly List<GameObject> created = new();

        [UnityTest]
        public IEnumerator RootScopeKeepsActivationOrderAndSiblingNumbers()
        {
            yield return new EnterPlayMode();
            Probe.Reset();
            World world = BuildWorld(rootIsScope: true, displayActive: true);
            RootView first = world.Spawner.Plain.Spawn();
            Assert.That(Probe.Record, Is.EqualTo(new[] { "inject", "subscribe", "awake", "enable" }));
            RootView second = world.Spawner.Plain.Spawn();
            RootView pooled = world.Spawner.Pooled.Spawn();
            Assert.That(first.GetComponent<RootScope>(), Is.Not.Null);
            Assert.That(first.transform.parent, Is.SameAs(world.Display.transform));
            Assert.That((first.transform.GetSiblingIndex(), second.transform.GetSiblingIndex(), pooled.transform.GetSiblingIndex()),
                Is.EqualTo((0, 1, 2)));
            Assert.That(ChildScopesOf(world.Owner), Is.EqualTo(3));
            pooled.Events.End.OnNext(new());
            Assert.That(pooled.gameObject.activeSelf, Is.False);
            Assert.That(world.Spawner.Pooled.Spawn(), Is.SameAs(pooled));
            Assert.That(Probe.Count("awake"), Is.EqualTo(3));
            first.Events.End.OnNext(new());
            yield return null;
            Assert.That((bool)first, Is.False);
            Assert.That(ChildScopesOf(world.Owner), Is.EqualTo(2));
            Assert.That(Probe.Disposed, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator DestroyingTheDisplayParentReleasesEverything([Values(false, true)] bool rootIsScope, [Values(false, true)] bool diagnostics)
        {
            yield return new EnterPlayMode();
            Probe.Reset();
            if (diagnostics) EnableDiagnostics();
            World world = BuildWorld(rootIsScope, displayActive: true);
            int collectors = Collectors();
            world.Spawner.Plain.Spawn();
            world.Spawner.Pooled.Spawn();
            world.Spawner.Pooled.Spawn().Events.End.OnNext(new());
            if (diagnostics) Assert.That(Collectors(), Is.EqualTo(collectors + 3));
            UnityEngine.Object.Destroy(world.Display);
            yield return null;
            yield return null;
            AssertAllReleased(world, spawned: 3, collectors);
        }

        // 一度も active にならない表示親には OnDestroy が届かない。ルートがスコープになる形は置き場が知らせ、
        // 従来の形は DI の親の終了で回収する（今と同じ）。
        [UnityTest]
        public IEnumerator DestroyingANeverActiveDisplayParentReleasesEverything([Values(false, true)] bool rootIsScope, [Values(false, true)] bool diagnostics)
        {
            yield return new EnterPlayMode();
            Probe.Reset();
            if (diagnostics) EnableDiagnostics();
            World world = BuildWorld(rootIsScope, displayActive: false);
            int collectors = Collectors();
            world.Spawner.Plain.Spawn();
            world.Spawner.Pooled.Spawn();
            world.Spawner.Pooled.Spawn().Events.End.OnNext(new());
            UnityEngine.Object.Destroy(world.Display);
            yield return null;
            yield return null;
            if (!rootIsScope)
            {
                EndOwner(world);
                yield return null;
                yield return null;
            }
            AssertAllReleased(world, spawned: 3, collectors);
        }

        [UnityTest]
        public IEnumerator ReleaseThatTouchesADestroyedObjectIsOnlyAWarning([Values(false, true)] bool displayActive)
        {
            yield return new EnterPlayMode();
            Probe.Reset();
            Probe.TouchInRelease = true;
            World world = BuildWorld(rootIsScope: true, displayActive);
            world.Spawner.Plain.Spawn();
            world.Spawner.Pooled.Spawn();
            UnityEngine.Object.Destroy(world.Display);
            yield return null;
            yield return null;
            AssertAllReleased(world, spawned: 2, Collectors());
        }

        [UnityTest]
        public IEnumerator EndingTheOwnerDestroysRootScopesInUseAndIdle([Values(false, true)] bool displayActive)
        {
            yield return new EnterPlayMode();
            Probe.Reset();
            World world = BuildWorld(rootIsScope: true, displayActive);
            RootView plain = world.Spawner.Plain.Spawn();
            RootView pooled = world.Spawner.Pooled.Spawn();
            RootView idle = world.Spawner.Pooled.Spawn();
            idle.Events.End.OnNext(new());
            GameObject[] instances = { plain.gameObject, pooled.gameObject, idle.gameObject };
            EndOwner(world);
            yield return null;
            yield return null;
            Assert.That(instances.Count(instance => (bool)instance), Is.Zero);
            AssertAllReleased(world, spawned: 3, Collectors());
        }

        // 表示の前に外から壊した個体には OnDestroy が届かないので、DI の親の終了で回収する。
        [UnityTest]
        public IEnumerator InstanceDestroyedBeforeItsFirstShowIsReleasedByTheOwner([Values(false, true)] bool pooled)
        {
            yield return new EnterPlayMode();
            Probe.Reset();
            World world = BuildWorld(rootIsScope: true, displayActive: false);
            RootView view = pooled ? world.Spawner.Pooled.Spawn() : world.Spawner.Plain.Spawn();
            UnityEngine.Object.Destroy(view.gameObject);
            yield return null;
            EndOwner(world);
            yield return null;
            yield return null;
            AssertAllReleased(world, spawned: 1, Collectors());
        }

        [UnityTest]
        public IEnumerator InstanceDestroyedWhileShownIsReleasedAtOnce([Values(false, true)] bool pooled)
        {
            yield return new EnterPlayMode();
            Probe.Reset();
            World world = BuildWorld(rootIsScope: true, displayActive: true);
            RootView view = pooled ? world.Spawner.Pooled.Spawn() : world.Spawner.Plain.Spawn();
            UnityEngine.Object.Destroy(view.gameObject);
            yield return null;
            yield return null;
            AssertAllReleased(world, spawned: 1, Collectors());
        }

        [UnityTest]
        public IEnumerator DestroyingAllChildrenOfTheDisplayParentKeepsTheFactoriesUsable()
        {
            yield return new EnterPlayMode();
            Probe.Reset();
            World world = BuildWorld(rootIsScope: true, displayActive: true);
            world.Spawner.Plain.Spawn();
            world.Spawner.Pooled.Spawn();
            foreach (Transform child in world.Display.transform) UnityEngine.Object.Destroy(child.gameObject);
            yield return null;
            yield return null;
            AssertAllReleased(world, spawned: 2, Collectors());
            RootView plain = world.Spawner.Plain.Spawn();
            RootView pooled = world.Spawner.Pooled.Spawn();
            Assert.That(plain.transform.parent, Is.SameAs(world.Display.transform));
            Assert.That(pooled.transform.parent, Is.SameAs(world.Display.transform));
        }

        [UnityTest]
        public IEnumerator UnloadingTheSceneOfTheDisplayParentReleasesEverything([Values(false, true)] bool rootIsScope, [Values(false, true)] bool ownerInTheScene)
        {
            yield return new EnterPlayMode();
            Probe.Reset();
            Scene scene = SceneManager.CreateScene("root scope unload");
            World world = BuildWorld(rootIsScope, displayActive: true);
            SceneManager.MoveGameObjectToScene(world.Display, scene);
            if (ownerInTheScene) SceneManager.MoveGameObjectToScene(world.Owner.gameObject, scene);
            world.Spawner.Plain.Spawn();
            world.Spawner.Pooled.Spawn();
            yield return SceneManager.UnloadSceneAsync(scene);
            yield return null;
            AssertAllReleased(world, spawned: 2, Collectors(), ownerDestroyed: ownerInTheScene);
        }

        [UnityTest]
        public IEnumerator FailedBuildOrStartLeavesNothing([Values("Register", "Injection", "Subscribe")] string stage,
            [Values(false, true)] bool pooled, [Values(false, true)] bool diagnostics)
        {
            yield return new EnterPlayMode();
            Probe.Reset();
            if (diagnostics) EnableDiagnostics();
            World world = BuildWorld(rootIsScope: true, displayActive: true);
            int collectors = Collectors();
            SpawnExpectingFailure(world, stage, pooled);
            yield return null;
            yield return null;
            Assert.That(Probe.Count("awake"), Is.Zero);
            Assert.That(world.Display.transform.childCount, Is.EqualTo(1), "置き場だけが残る");
            Assert.That(ChildScopesOf(world.Owner), Is.Zero);
            Assert.That(Collectors(), Is.EqualTo(collectors));
        }

        // 生成した個体が自分の下へ生成する入れ子でも、外側の表示親が壊れれば内側まで回収する。
        [UnityTest]
        public IEnumerator DestroyingTheDisplayParentReleasesNestedInstances([Values(false, true)] bool rootIsScope, [Values(false, true)] bool displayActive)
        {
            yield return new EnterPlayMode();
            Probe.Reset();
            World world = BuildWorld(rootIsScope, displayActive, nested: true);
            RootView card = world.Spawner.Plain.Spawn();
            RootSpawner inner = card.GetComponent<RootSpawner>();
            inner.Plain.Spawn();
            inner.Pooled.Spawn();
            UnityEngine.Object.Destroy(world.Display);
            yield return null;
            yield return null;
            if (!rootIsScope && !displayActive)
            {
                EndOwner(world);
                yield return null;
                yield return null;
            }
            AssertAllReleased(world, spawned: 3, Collectors());
        }

        // UI の Mold を置き場の下で作ってから表示親へ移しても、配置は従来の形と変わらない。
        [UnityTest]
        public IEnumerator UiLayoutOfTheSpawnedInstanceMatchesTheSeparateScopeForm()
        {
            yield return new EnterPlayMode();
            Probe.Reset();
            var legacy = SpawnUi(rootIsScope: false);
            var unified = SpawnUi(rootIsScope: true);
            Assert.That(unified, Is.EqualTo(legacy));
        }

        (Vector2, Vector2, Vector2, Vector2, Vector2, Vector3, Quaternion, Vector3, int) SpawnUi(bool rootIsScope)
        {
            World world = BuildWorld(rootIsScope, displayActive: true, userInterface: true);
            RectTransform rect = (RectTransform)world.Spawner.Plain.Spawn().transform;
            return (rect.anchorMin, rect.anchorMax, rect.pivot, rect.anchoredPosition, rect.sizeDelta,
                rect.localPosition, rect.localRotation, rect.localScale, rect.gameObject.layer);
        }

        // 生きた個体を残したまま Play を抜けても、例外やエラーが出ないこと。
        [UnityTest]
        public IEnumerator LeavingPlayModeWithLiveInstancesLogsNothing([Values(false, true)] bool rootIsScope, [Values(false, true)] bool displayActive)
        {
            yield return new EnterPlayMode();
            Probe.Reset();
            World world = BuildWorld(rootIsScope, displayActive);
            world.Spawner.Plain.Spawn();
            world.Spawner.Pooled.Spawn();
            world.Spawner.Pooled.Spawn().Events.End.OnNext(new());
            created.Clear();
        }

        // PooledFactory の数・まとめて終える操作・先に作る操作（E2）。両方の形で同じに働く。
        [UnityTest]
        public IEnumerator PooledFactoryCountsAndEndsAllInUse([Values(false, true)] bool rootIsScope)
        {
            yield return new EnterPlayMode();
            Probe.Reset();
            World world = BuildWorld(rootIsScope, displayActive: true);
            PooledFactory<Func<RootView>> pooled = world.Spawner.Pooled;
            Assert.That((pooled.ActiveCount, pooled.IdleCount), Is.EqualTo((0, 0)));
            pooled.EndAll();
            RootView first = pooled.Spawn();
            pooled.Spawn();
            pooled.Spawn();
            Assert.That((pooled.ActiveCount, pooled.IdleCount), Is.EqualTo((3, 0)));
            pooled.EndAll();
            Assert.That((pooled.ActiveCount, pooled.IdleCount), Is.EqualTo((0, 2)), "保持数を超えた個体は破棄する");
            Assert.That(Probe.Count("release"), Is.EqualTo(3));
            Assert.That(pooled.Spawn(), Is.Not.Null);
            Assert.That((pooled.ActiveCount, pooled.IdleCount), Is.EqualTo((1, 1)));
            AssertStateText();
            EndOwner(world);
            Assert.That((pooled.ActiveCount, pooled.IdleCount), Is.EqualTo((0, 0)));
            pooled.EndAll();
        }

        static void AssertStateText()
        {
            string text = LifetimeStatistics.Describe();
            Assert.That(text, Does.Contain("RootScope").And.Contain("active 1, idle 1"));
            var json = (DIecast.Editor.Json.JsonObject)DIecast.Editor.Json.JsonText.Parse(LifetimeStatistics.DescribeJson());
            Assert.That(json.TryGetValue("scopes", out object scopes) && ((DIecast.Editor.Json.JsonArray)scopes).Count > 0, Is.True);
            Assert.That(json.TryGetValue("pools", out object pools) && ((DIecast.Editor.Json.JsonArray)pools).Count > 0, Is.True);
        }

        // 終える途中で生成した個体は、そのまま残す。
        [UnityTest]
        public IEnumerator EndAllKeepsInstancesSpawnedWhileEnding()
        {
            yield return new EnterPlayMode();
            Probe.Reset();
            World world = BuildWorld(rootIsScope: false, displayActive: true);
            SpawnWhileEnding(world);
            Assert.That(world.Spawner.Pooled.ActiveCount, Is.EqualTo(1));
        }

        static void SpawnWhileEnding(World world)
        {
            world.Spawner.Pooled.Spawn();
            bool spawned = false;
            Probe.OnRelease = () =>
            {
                if (spawned) return;
                spawned = true;
                world.Spawner.Pooled.Spawn();
            };
            try { world.Spawner.Pooled.EndAll(); }
            finally { Probe.OnRelease = null; }
        }

        [UnityTest]
        public IEnumerator PrewarmBuildsIdleInstancesWithoutStartingThem([Values(false, true)] bool rootIsScope, [Values(false, true)] bool diagnostics)
        {
            yield return new EnterPlayMode();
            Probe.Reset();
            if (diagnostics) EnableDiagnostics();
            World world = BuildWorld(rootIsScope, displayActive: true);
            PooledFactory<Func<RootView>> pooled = world.Spawner.Pooled;
            pooled.Prewarm(2);
            pooled.Prewarm(1);
            Assert.That((pooled.ActiveCount, pooled.IdleCount), Is.EqualTo((0, 2)));
            Assert.That(ChildScopesOf(world.Owner), Is.EqualTo(2));
            Assert.That(Probe.Record, Is.Empty, "Injection・Subscribe・Awake は使うときに行う");
            RootView view = pooled.Spawn();
            Assert.That(Probe.Record, Is.EqualTo(new[] { "inject", "subscribe", "awake", "enable" }));
            Assert.That((pooled.ActiveCount, pooled.IdleCount), Is.EqualTo((1, 1)));
            pooled.Prewarm(2);
            Assert.That(ChildScopesOf(world.Owner), Is.EqualTo(2));
            EndOwner(world);
            yield return null;
            yield return null;
            Assert.That((bool)view, Is.False);
            Assert.That(Probe.Count("release"), Is.EqualTo(1), "使っていない個体は Release しない");
            Assert.That(Probe.Disposed, Is.EqualTo(1), "解決していないサービスは作られないので解放もない");
            Assert.That(UnityEngine.Object.FindObjectsByType<RootScope>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
        }

        // 親の使用が終わるだけ（プールへ戻る親）のときは、先に作った個体を残す。
        [UnityTest]
        public IEnumerator EndingTheUsageOfAPooledParentKeepsPrewarmedInstances([Values(false, true)] bool rootIsScope)
        {
            yield return new EnterPlayMode();
            Probe.Reset();
            World world = BuildWorld(rootIsScope, displayActive: true, nested: true);
            RootView card = world.Spawner.Pooled.Spawn();
            RootSpawner inner = card.GetComponent<RootSpawner>();
            inner.Pooled.Prewarm(2);
            card.Events.End.OnNext(new());
            Assert.That(inner.Pooled.IdleCount, Is.EqualTo(2));
            Assert.That(world.Spawner.Pooled.Spawn(), Is.SameAs(card));
            inner.Pooled.Spawn();
            Assert.That((inner.Pooled.ActiveCount, inner.Pooled.IdleCount), Is.EqualTo((1, 1)));
        }

        [UnityTest]
        public IEnumerator PrewarmRejectsCountsThePoolCannotKeep()
        {
            yield return new EnterPlayMode();
            Probe.Reset();
            World world = BuildWorld(rootIsScope: false, displayActive: true);
            AssertPrewarmRejects(world, 3, "SPELS0118");
            AssertPrewarmRejects(world, -1, "count");
            EndOwner(world);
            AssertPrewarmRejects(world, 1, "SPELS0014");
        }

        static void AssertPrewarmRejects(World world, int count, string message)
            => Assert.That(() => world.Spawner.Pooled.Prewarm(count), Throws.Exception.With.Message.Contains(message));

        static void SpawnExpectingFailure(World world, string stage, bool pooled)
        {
            Probe.FailAt = stage;
            try
            {
                Assert.That(() => pooled ? world.Spawner.Pooled.Spawn() : world.Spawner.Plain.Spawn(), Throws.Exception);
            }
            finally { Probe.FailAt = null; }
        }

        static void AssertAllReleased(World world, int spawned, int collectors, bool ownerDestroyed = false)
        {
            Assert.That(Probe.Count("release"), Is.EqualTo(spawned), "Release は使用ごとに1回");
            Assert.That(Probe.Disposed, Is.EqualTo(spawned), "コンテナは個体ごとに1回だけ解放する");
            Assert.That(UnityEngine.Object.FindObjectsByType<RootScope>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
            if (!ownerDestroyed && world.Owner) Assert.That(ChildScopesOf(world.Owner), Is.Zero);
            Assert.That(Collectors(), Is.LessThanOrEqualTo(collectors));
        }

        static int ChildScopesOf(LifetimeObject owner)
            => ((ICollection)typeof(LifetimeObject).GetField("children", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(owner)).Count;

        // ルートがスコープになる個体の収集器は個体の名前になるので、型名で絞らず全部を数える。
        static int Collectors()
            => DiagnositcsContext.GetDiagnosticsInfos().Select(info => info.ScopeName).Distinct().Count();

        static void EndOwner(World world) => world.Owner.Container.Resolve<LifecycleEventHub>().Destroy.OnNext(new());

        static void EnableDiagnostics()
        {
            VContainerSettings settings = ScriptableObject.CreateInstance<VContainerSettings>();
            settings.EnableDiagnostics = true;
        }

        sealed class World
        {
            internal GameObject Display;
            internal LifetimeObject Owner;
            internal RootSpawner Spawner;
        }

        World BuildWorld(bool rootIsScope, bool displayActive, bool userInterface = false, bool nested = false)
        {
            GameObject template = Make("root scope template");
            if (userInterface)
            {
                RectTransform rect = template.AddComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.25f, 0f);
                rect.anchorMax = new Vector2(0.75f, 1f);
                rect.pivot = new Vector2(0.2f, 0.8f);
                rect.anchoredPosition = new Vector2(13f, -7f);
                rect.sizeDelta = new Vector2(40f, -20f);
                rect.localScale = new Vector3(1.5f, 0.5f, 1f);
                rect.localRotation = Quaternion.Euler(0f, 0f, 30f);
            }
            template.SetActive(false);
            RootView templateView = template.AddComponent<RootView>();
            MoldMetadata templateMetadata = template.AddComponent<MoldMetadata>();
            List<MonoBehaviour> parts = new() { templateView };
            if (nested)
            {
                RootSpawner inner = template.AddComponent<RootSpawner>();
                inner.Template = LeafTemplate(rootIsScope);
                parts.Add(inner);
            }
            templateMetadata.EditorBake(parts.ToArray(), Array.Empty<FactoryBinding>());
            templateMetadata.EditorSetScopeType(typeof(RootScope));
            templateMetadata.EditorSetRootIsScope(rootIsScope);

            // 表示親は、DI の親とは別の GameObject にする。
            World world = new() { Display = Make("root scope display parent") };
            if (userInterface)
            {
                world.Display.AddComponent<Canvas>();
                RectTransform panel = Make("root scope panel").AddComponent<RectTransform>();
                panel.SetParent(world.Display.transform, false);
                panel.sizeDelta = new Vector2(400f, 300f);
                world.Display = panel.gameObject;
            }
            world.Display.SetActive(displayActive);
            world.Spawner = world.Display.AddComponent<RootSpawner>();
            world.Spawner.Template = template;

            GameObject ownerObject = Make("root scope owner");
            ownerObject.SetActive(false);
            GameObject model = Make("root scope owner model");
            model.transform.SetParent(ownerObject.transform, false);
            MoldMetadata ownerMetadata = model.AddComponent<MoldMetadata>();
            ownerMetadata.EditorBake(new MonoBehaviour[] { world.Spawner }, Array.Empty<FactoryBinding>());
            PoolingUnityTests.OwnerScope owner = ownerObject.AddComponent<PoolingUnityTests.OwnerScope>();
            ownerObject.SetActive(true);
            var arguments = LifetimeArguments.Create();
            MoldTestTools.Call(owner, "Prepare", null, ownerMetadata, null, arguments, null, null, false);
            MoldTestTools.Call(owner, "BuildPrepared");
            MoldTestTools.Call(owner, "BeginUse", arguments);
            world.Owner = owner;
            return world;
        }

        GameObject LeafTemplate(bool rootIsScope)
        {
            GameObject leaf = Make("root scope leaf template");
            leaf.SetActive(false);
            RootView view = leaf.AddComponent<RootView>();
            MoldMetadata metadata = leaf.AddComponent<MoldMetadata>();
            metadata.EditorBake(new MonoBehaviour[] { view }, Array.Empty<FactoryBinding>());
            metadata.EditorSetScopeType(typeof(RootScope));
            metadata.EditorSetRootIsScope(rootIsScope);
            return leaf;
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
            Probe.Reset();
            foreach (GameObject instance in created)
            {
                if (instance) UnityEngine.Object.Destroy(instance);
            }
            created.Clear();
            yield return null;
            yield return new ExitPlayMode();
        }

        static class Probe
        {
            public static List<string> Record = new();
            public static int Disposed;
            public static string FailAt;
            public static bool TouchInRelease;
            public static Action OnRelease;

            public static void Reset()
            {
                Record = new();
                Disposed = 0;
                FailAt = null;
                TouchInRelease = false;
                OnRelease = null;
            }

            public static int Count(string entry) => Record.Count(recorded => recorded == entry);

            public static void Add(string entry)
            {
                Record.Add(entry);
            }

            public static void FailIf(string stage)
            {
                if (FailAt == stage) throw new InvalidOperationException(stage + " failure for test");
            }
        }

        public sealed class DisposeProbe : IDisposable
        {
            public void Dispose() => Probe.Disposed++;
        }

        public sealed class ProbeInstaller : IInstaller
        {
            public void Install(IContainerBuilder builder) => builder.Register<DisposeProbe>(VContainer.Lifetime.Singleton);
        }

        public class RootScope : LifetimeObject
        {
            protected override void Install(ContainerInstaller installer) => installer.Install<ProbeInstaller>();
            protected override void Register(ComponentRegister register)
            {
                Probe.FailIf("Register");
                register.ComponentInChild<RootView>();
            }
        }

        public class RootSpawner : MonoBehaviour, ILifetimeSpawner
        {
            public GameObject Template;
            public Factory<Func<RootView>> Plain;
            public PooledFactory<Func<RootView>> Pooled;
            public void SpawnConfigure(SpawnerBuilder builder)
            {
                builder.Register(Template).Inject(out Plain);
                builder.Register(Template).Inject(out Pooled, maxRetained: 2);
            }
        }

        public class RootView : MonoBehaviour, ISubscriberComponent, IReleasable
        {
            public LifecycleEventHub Events;
            public void Injection(InjectableResolver resolver)
            {
                resolver.Inject(out Events);
                resolver.Inject(out DisposeProbe _);
                Probe.Add("inject");
                Probe.FailIf("Injection");
            }
            public void Subscribe(SubscriptionContext context)
            {
                Probe.Add("subscribe");
                Probe.FailIf("Subscribe");
            }
            public void Release()
            {
                Probe.Add("release");
                if (Probe.TouchInRelease) gameObject.name = "released";
                Probe.OnRelease?.Invoke();
            }
            void Awake() => Probe.Add("awake");
            void OnEnable() => Probe.Add("enable");
        }
    }
}
