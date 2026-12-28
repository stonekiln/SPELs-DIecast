#pragma warning disable 0618 // LifetimePool と LifetimePoolStorage は 2.0.0 で internal にする予告つき。内部と契約の試験では使う。
#pragma warning disable 0618 // 廃止予定の LifetimeOwnership が、2.0.0 まで今の動作を保つことを確かめる。
using DIecast.Lifetimes;
using DIecast.Lifetimes.Pooling;
using DIecast.Prefabs;
using DIecast.Prefabs.Catalogs;
using DIecast.Prefabs.Catalogs.Entries;
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using NUnit.Framework;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Diagnostics;
using VContainer.Unity;

namespace DIecast.Editor
{
    /// <summary>
    /// 最適化計画の「先-6」: J（所有の統合）の前提になる事象を、実際の Unity で再現して記録する。
    /// 現行の挙動を契約として固定するテストではない（欠陥かもしれない挙動を固めないため）。通常の全件実行には含めず、
    /// 明示して実行する。結果はログの「PROBE|名前|...」の行に出す。
    /// </summary>
    [Explicit("先-6 の再現用。結果を記録するだけで、契約は固定しない。-testFilter PreflightProbeUnityTests で実行する。")]
    [Category("PreflightProbe")]
    public class PreflightProbeUnityTests
    {
        readonly List<GameObject> created = new();
        static readonly List<string> ErrorLogs = new();

        // ---- ① SetVisible の列挙中に、未追跡の対象を Track する ----

        [UnityTest]
        public IEnumerator ProbeSetVisibleWhileTracking()
        {
            yield return new EnterPlayMode();
            Begin();
            Emit("J1.SetVisible.OnEnable-untracked", TrackDuringSetVisible("OnEnable", victimAlreadyTracked: false));
            Emit("J1.SetVisible.OnEnable-alreadyTracked", TrackDuringSetVisible("OnEnable", victimAlreadyTracked: true));
            Emit("J1.SetVisible.OnDisable-untracked", TrackDuringSetVisible("OnDisable", victimAlreadyTracked: false));
            Emit("J1.Track.OnDisable-during-Track-of-the-host", TrackFromTheHostsOwnOnDisable());
            yield return null;
            Emit("J1.SetVisible.logs", string.Join(" / ", ErrorLogs));
        }

        [UnityTest]
        public IEnumerator ProbeFirstShowThatTracksANewObjectInOnEnable()
        {
            yield return new EnterPlayMode();
            Begin();
            World world = BuildWorld();
            ProbeChildView.FailAt = "ShowTrack";
            string result = SpawnAndDescribe(world, pooled: false);
            yield return null;
            Emit("J1.FirstShow.plain", result + "; " + Observe(world));
        }

        // ---- ② 表示親を先に Destroy する（scope・子・プール・診断の collector が残るか） ----

        [UnityTest]
        public IEnumerator ProbeDisplayParentDestroyedFirst_PlainActive()
        {
            yield return new EnterPlayMode();
            Begin();
            World world = BuildWorld();
            ProbeChildView child = world.Spawner.Plain.Spawn(new ProbePayload("plain"));
            yield return Destroyed(world, "J2.display-parent-destroyed.plain.active", child.Events);
        }

        [UnityTest]
        public IEnumerator ProbeDisplayParentDestroyedFirst_PooledActive()
        {
            yield return new EnterPlayMode();
            Begin();
            World world = BuildWorld();
            ProbeChildView child = world.Spawner.Pooled.Spawn(new ProbePayload("pooled"));
            yield return Destroyed(world, "J2.display-parent-destroyed.pooled.active", child.Events);
        }

        [UnityTest]
        public IEnumerator ProbeDisplayParentDestroyedFirst_PooledIdle()
        {
            yield return new EnterPlayMode();
            Begin();
            World world = BuildWorld();
            ProbeChildView child = world.Spawner.Pooled.Spawn(new ProbePayload("pooled"));
            child.Events.End.OnNext(new());
            yield return null;
            yield return Destroyed(world, "J2.display-parent-destroyed.pooled.idle", child.Events);
        }

        [UnityTest]
        public IEnumerator ProbeDisplayParentDestroyedFirst_NestedPlain()
        {
            yield return new EnterPlayMode();
            Begin();
            World world = BuildWorld();
            ProbeParentView parent = world.Spawner.ParentPlain.Spawn(new ProbePayload("parent"));
            parent.Child.Spawn(new ProbePayload("nested"));
            yield return Destroyed(world, "J2.display-parent-destroyed.nested.plain", parent.Events);
        }

        [UnityTest]
        public IEnumerator ProbeDisplayParentDestroyedFirst_ThenOwnerDestroyed()
        {
            yield return new EnterPlayMode();
            Begin();
            World world = BuildWorld();
            world.Spawner.Plain.Spawn(new ProbePayload("plain"));
            world.Spawner.Pooled.Spawn(new ProbePayload("pooled"));
            UnityEngine.Object.Destroy(world.UiRoot);
            yield return null;
            string afterParent = Observe(world);
            UnityEngine.Object.Destroy(world.OwnerRoot);
            yield return null;
            yield return null;
            Emit("J2.display-parent-then-owner-destroyed", "afterDisplayParent{" + afterParent + "} afterOwner{" + Observe(world) + "}");
        }

        IEnumerator Destroyed(World world, string name, LifecycleEventHub events)
        {
            string before = Observe(world);
            UnityEngine.Object.Destroy(world.UiRoot);
            yield return null;
            yield return null;
            string afterDestroy = Observe(world);
            string endResult = "n/a";
            if (events != null)
            {
                try
                {
                    events.End.OnNext(new());
                    endResult = "ok";
                }
                catch (Exception exception) { endResult = exception.GetType().Name + ": " + exception.Message; }
            }
            yield return null;
            Emit(name, "before{" + before + "} afterDestroy{" + afterDestroy + "} endRequest=" + endResult + " afterEnd{" + Observe(world) + "}");
        }

        // ---- ③ 失敗注入（Instantiate・Prepare・BuildCallback・Injection・UpdateView・Subscribe・Subscribed コールバック・表示） ----

        [UnityTest]
        public IEnumerator ProbeFailureInjection(
            [Values("None", "Instantiate", "Prepare", "BuildCallback", "Injection", "UpdateView", "Subscribe", "SubscribedCallback", "ShowTrack")] string stage,
            [Values(false, true)] bool pooled)
        {
            yield return new EnterPlayMode();
            Begin();
            World world = BuildWorld();
            string result = Inject(world, stage, pooled);
            yield return null;
            yield return null;
            Emit("J3.failure." + stage + "." + (pooled ? "pooled" : "plain"), result + "; " + Observe(world));
        }

        static string Inject(World world, string stage, bool pooled)
        {
            switch (stage)
            {
                case "Instantiate":
                    UnityEngine.Object.DestroyImmediate(world.ChildMold.gameObject);
                    break;
                case "Prepare":
                    typeof(MoldMetadata).GetField("format", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(world.ChildMold, 0);
                    break;
                case "BuildCallback":
                    ProbeBrokenSpawner.FailBuild = true;
                    break;
                case "None":
                    break;
                default:
                    ProbeChildView.FailAt = stage;
                    break;
            }
            return SpawnAndDescribe(world, pooled);
        }

        static string SpawnAndDescribe(World world, bool pooled)
        {
            try
            {
                ProbeChildView child = pooled
                    ? world.Spawner.Pooled.Spawn(new ProbePayload("probe"))
                    : world.Spawner.Plain.Spawn(new ProbePayload("probe"));
                return "spawned=" + (child ? "alive" : "null");
            }
            catch (Exception exception)
            {
                Exception inner = exception;
                while (inner.InnerException != null) inner = inner.InnerException;
                return "threw=" + exception.GetType().Name + (inner != exception ? "<" + inner.GetType().Name : "") + ":" + Shorten(inner.Message);
            }
        }

        // ---- 観測 ----

        static string Observe(World world)
        {
            ProbeChildScope[] childScopes = UnityEngine.Object.FindObjectsByType<ProbeChildScope>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            ProbeParentScope[] parentScopes = UnityEngine.Object.FindObjectsByType<ProbeParentScope>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int usableChildScopes = childScopes.Count(scope => scope.IsUsable);
            FieldInfo childrenField = typeof(LifetimeObject).GetField("children", BindingFlags.Instance | BindingFlags.NonPublic);
            int ownerChildren = world.OwnerScope ? ((System.Collections.ICollection)childrenField.GetValue(world.OwnerScope)).Count : -1;
            FieldInfo poolsField = typeof(LifetimeObject).GetField("pools", BindingFlags.Instance | BindingFlags.NonPublic);
            int trackedPools = world.OwnerScope ? ((System.Collections.ICollection)poolsField.GetValue(world.OwnerScope)).Count : -1;
            LifetimePool pool = world.UiRoot ? world.UiRoot.GetComponent<LifetimePool>() : null;
            int uiChildren = world.UiRoot ? world.UiRoot.transform.childCount : -1;
            int collectors = DiagnositcsContext.GetDiagnosticsInfos()
                .Where(info => info.ScopeName.Contains(nameof(ProbeChildScope)) || info.ScopeName.Contains(nameof(ProbeParentScope)))
                .Select(info => info.ScopeName).Distinct().Count();
            return $"childScopes={childScopes.Length}(usable {usableChildScopes}) parentScopes={parentScopes.Length} ownerChildren={ownerChildren} trackedPools={trackedPools}"
                + $" uiRoot={(world.UiRoot ? "alive" : "destroyed")} uiRootChildren={uiChildren}"
                + $" pool={(pool ? $"alive(active {pool.ActiveCount}, idle {pool.InactiveCount})" : "gone")} diagCollectors={collectors} errorLogs={ErrorLogs.Count}";
        }

        static string Shorten(string text) => text.Length <= 90 ? text : text.Substring(0, 90) + "...";
        static void Emit(string name, string text) => Debug.Log("PROBE|" + name + "|" + text);

        // ---- 組み立て ----

        sealed class World
        {
            internal GameObject OwnerRoot, UiRoot;
            internal LifetimeObject OwnerScope;
            internal ProbeSpawner Spawner;
            internal MoldMetadata ChildMold;
            internal PrefabCatalog Catalog;
        }

        void Begin()
        {
            LogAssert.ignoreFailingMessages = true;
            ErrorLogs.Clear();
            Application.logMessageReceived -= OnLog;
            Application.logMessageReceived += OnLog;
            ProbeChildView.FailAt = null;
            ProbeBrokenSpawner.FailBuild = false;
            // 診断（collector）を有効にして、残りを数える。OnEnable が Instance を設定する。
            VContainerSettings settings = ScriptableObject.CreateInstance<VContainerSettings>();
            settings.EnableDiagnostics = true;
            diagnostics = settings;
        }

        VContainerSettings diagnostics;

        static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) ErrorLogs.Add(Shorten(condition.Replace('\n', ' ')));
        }

        World BuildWorld()
        {
            World world = new();
            world.ChildMold = ChildMold();
            MoldMetadata parentMold = ParentMold();
            world.Catalog = ScriptableObject.CreateInstance<PrefabCatalog>();
            world.Catalog.EditorSetEntries(new[] { new MoldEntry("Child", world.ChildMold), new MoldEntry("Parent", parentMold) });

            // 表示親（Canvas）は、DI の親（OwnerScope）とは別の GameObject にする。
            world.UiRoot = Make("ui root (display parent)");
            world.UiRoot.AddComponent<Canvas>();
            world.Spawner = world.UiRoot.AddComponent<ProbeSpawner>();
            world.OwnerRoot = Make("owner root (DI parent)");
            MoldMetadata metadata = world.OwnerRoot.AddComponent<MoldMetadata>();
            metadata.EditorBake(new MonoBehaviour[] { world.Spawner }, new[]
            {
                new FactoryBinding(world.Spawner, "plain", typeof(Factory<Func<ProbePayload, ProbeChildView>>).AssemblyQualifiedName, "Child"),
                new FactoryBinding(world.Spawner, "pooled", typeof(PooledFactory<Func<ProbePayload, ProbeChildView>>).AssemblyQualifiedName, "Child"),
                new FactoryBinding(world.Spawner, "parentPlain", typeof(Factory<Func<ProbePayload, ProbeParentView>>).AssemblyQualifiedName, "Parent"),
            });
            ProbeOwnerScope scope = world.OwnerRoot.AddComponent<ProbeOwnerScope>();
            world.OwnerScope = scope;
            LifetimeArguments arguments = LifetimeArguments.Create();
            MoldTestTools.Call(scope, "Prepare", null, metadata, world.Catalog, arguments, null, null, true);
            MoldTestTools.Call(scope, "BuildPrepared");
            MoldTestTools.Call(scope, "BeginUse", arguments);
            return world;
        }

        MoldMetadata ChildMold()
        {
            GameObject root = Make("child mold");
            root.SetActive(false);
            ProbeChildView view = root.AddComponent<ProbeChildView>();
            ProbeBrokenSpawner broken = root.AddComponent<ProbeBrokenSpawner>();
            MoldMetadata metadata = root.AddComponent<MoldMetadata>();
            metadata.EditorBake(new MonoBehaviour[] { view, broken }, Array.Empty<FactoryBinding>());
            metadata.EditorSetScopeType(typeof(ProbeChildScope));
            return metadata;
        }

        MoldMetadata ParentMold()
        {
            GameObject root = Make("parent mold");
            root.SetActive(false);
            ProbeParentView view = root.AddComponent<ProbeParentView>();
            MoldMetadata metadata = root.AddComponent<MoldMetadata>();
            metadata.EditorBake(new MonoBehaviour[] { view }, new[]
            {
                new FactoryBinding(view, "child", typeof(Factory<Func<ProbePayload, ProbeChildView>>).AssemblyQualifiedName, "Child"),
            });
            metadata.EditorSetScopeType(typeof(ProbeParentScope));
            return metadata;
        }

        GameObject Make(string name)
        {
            GameObject instance = new(name);
            created.Add(instance);
            return instance;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Application.logMessageReceived -= OnLog;
            ProbeChildView.FailAt = null;
            ProbeBrokenSpawner.FailBuild = false;
            foreach (GameObject instance in created)
            {
                if (instance) UnityEngine.Object.Destroy(instance);
            }
            created.Clear();
            if (diagnostics) UnityEngine.Object.DestroyImmediate(diagnostics);
            yield return null;
            LogAssert.ignoreFailingMessages = false;
            yield return new ExitPlayMode();
        }

        // ---- ① の素の再現（Mold を介さず、LifetimeOwnership だけで） ----

        static string TrackDuringSetVisible(string phase, bool victimAlreadyTracked)
        {
            LifetimeOwnership ownership = new();
            GameObject host = new("host");
            GameObject victim = new("victim");
            TrackOnToggle toggle = host.AddComponent<TrackOnToggle>();
            toggle.Owner = ownership;
            toggle.Victim = victim;
            toggle.Phase = phase;
            try
            {
                if (phase == "OnDisable")
                {
                    // 追跡すると非 active になる。いったん表示して active にしてから、非表示の列挙中に OnDisable で Track させる。
                    toggle.Phase = null;
                    ownership.Track(host);
                    ownership.SetVisible(true);
                    toggle.Phase = phase;
                }
                else
                {
                    host.SetActive(false);
                    ownership.Track(host);
                }
                if (victimAlreadyTracked) ownership.Track(victim);
                string result;
                try
                {
                    ownership.SetVisible(phase != "OnDisable");
                    result = "no exception";
                }
                catch (Exception exception) { result = exception.GetType().Name + ": " + Shorten(exception.Message); }
                return $"{result}; tracked={ownership.Objects.Count} hostActive={host.activeSelf} victimActive={victim.activeSelf}";
            }
            finally
            {
                UnityEngine.Object.Destroy(host);
                UnityEngine.Object.Destroy(victim);
            }
        }

        // 追跡する対象（active）自身の OnDisable から、別の対象を Track する。Track は SetActive(false) してから Add するので、
        // OnDisable がその間に再入し、後から Track された対象が先に一覧へ入る。
        static string TrackFromTheHostsOwnOnDisable()
        {
            LifetimeOwnership ownership = new();
            GameObject host = new("host");
            GameObject victim = new("victim");
            TrackOnToggle toggle = host.AddComponent<TrackOnToggle>();
            toggle.Owner = ownership;
            toggle.Victim = victim;
            toggle.Phase = "OnDisable";
            try
            {
                string result;
                try
                {
                    ownership.Track(host);
                    result = "no exception";
                }
                catch (Exception exception) { result = exception.GetType().Name + ": " + Shorten(exception.Message); }
                string order = string.Join(",", ownership.Objects.Select(item => item.name));
                return $"{result}; order=[{order}] hostActive={host.activeSelf} victimActive={victim.activeSelf}";
            }
            finally
            {
                UnityEngine.Object.Destroy(host);
                UnityEngine.Object.Destroy(victim);
            }
        }

        // ---- 補助型 ----

        public record ProbePayload(string Name);

        public sealed class TrackOnToggle : MonoBehaviour
        {
            public LifetimeOwnership Owner;
            public GameObject Victim;
            public string Phase;
            void OnEnable() { if (Phase == "OnEnable") Owner.Track(Victim); }
            void OnDisable() { if (Phase == "OnDisable") Owner.Track(Victim); }
        }

        public class ProbeOwnerScope : LifetimeObject
        {
            protected override void Install(ContainerInstaller installer) { }
            protected override void Register(ComponentRegister register) { }
        }

        public class ProbeChildScope : LifetimeObject
        {
            protected override void Install(ContainerInstaller installer) { }
            protected override void Register(ComponentRegister register) => register.ComponentInChild<ProbeChildView>();
        }

        public class ProbeParentScope : LifetimeObject
        {
            protected override void Install(ContainerInstaller installer) { }
            protected override void Register(ComponentRegister register) => register.ComponentInChild<ProbeParentView>();
        }

        public class ProbeSpawner : MonoBehaviour, ILifetimeSpawner
        {
            [Mold("Child")] Factory<Func<ProbePayload, ProbeChildView>> plain;
            [Mold("Child")] PooledFactory<Func<ProbePayload, ProbeChildView>> pooled;
            [Mold("Parent")] Factory<Func<ProbePayload, ProbeParentView>> parentPlain;
            public Factory<Func<ProbePayload, ProbeChildView>> Plain => plain;
            public PooledFactory<Func<ProbePayload, ProbeChildView>> Pooled => pooled;
            public Factory<Func<ProbePayload, ProbeParentView>> ParentPlain => parentPlain;
            public void SpawnConfigure(SpawnerBuilder builder)
            {
                builder.Register().Inject(out plain, nameof(plain));
                builder.Register().Inject(out pooled, nameof(pooled), 4);
                builder.Register().Inject(out parentPlain, nameof(parentPlain));
            }
        }

        public class ProbeBrokenSpawner : MonoBehaviour, ILifetimeSpawner
        {
            public static bool FailBuild;
            public void SpawnConfigure(SpawnerBuilder builder)
            {
                if (FailBuild) throw new InvalidOperationException("injected BuildCallback failure");
            }
        }

        public class ProbeParentView : MonoBehaviour, IInjectable, ILifetimeSpawner
        {
            [Mold("Child")] Factory<Func<ProbePayload, ProbeChildView>> child;
            public Factory<Func<ProbePayload, ProbeChildView>> Child => child;
            public LifecycleEventHub Events;
            public void Injection(InjectableResolver resolver) => resolver.Inject(out Events);
            public void SpawnConfigure(SpawnerBuilder builder) => builder.Register().Inject(out child, nameof(child));
        }

        public class ProbeChildView : MonoBehaviour, ISubscribingViewUpdater
        {
            public static string FailAt;
            public ProbePayload Argument;
            public LifecycleEventHub Events;
            LifetimeOwnership ownership;

            public void Injection(InjectableResolver resolver)
            {
                resolver.Inject(out Argument);
                resolver.Inject(out Events);
                resolver.Inject(out ownership);
                // 返却時の再注入では引数が default になるので、実際の使用開始のときだけ失敗させる。
                if (FailAt == "Injection" && Argument != null) throw new InvalidOperationException("injected Injection failure");
            }

            public void UpdateView(ViewContext context)
            {
                if (FailAt == "UpdateView") throw new InvalidOperationException("injected UpdateView failure");
            }

            public void Subscribe(SubscriptionContext context)
            {
                if (FailAt == "Subscribe") throw new InvalidOperationException("injected Subscribe failure");
                context.Subscribed.Subscribe(() =>
                {
                    if (FailAt == "SubscribedCallback") throw new InvalidOperationException("injected Subscribed callback failure");
                });
            }

            // 最初の表示（所有側の SetVisible による有効化）の中で、新しい対象を Track する。
            void OnEnable()
            {
                if (FailAt == "ShowTrack" && ownership != null) ownership.Track(new GameObject("tracked during show"));
            }
        }
    }
}
