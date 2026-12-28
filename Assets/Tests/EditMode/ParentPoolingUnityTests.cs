#pragma warning disable 0618 // LifetimePool と LifetimePoolStorage は 2.0.0 で internal にする予告つき。内部と契約の試験では使う。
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
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

namespace DIecast.Editor
{
    /// <summary>
    /// 親がプール対象のときの、子の扱いの契約を固定するテスト（Issue 97、案1）。
    /// 親の返却で、PooledFactory の子は自分のプールへ返り、Factory の子は破棄される。再開は手動で、親が使用ごとに Spawn を呼ぶ。
    /// </summary>
    [Category("UnityEditor")]
    public class ParentPoolingUnityTests
    {
        readonly List<GameObject> created = new();
        PrefabCatalog catalog;
        GameObject ownerRoot;
        TopSpawner top;

        [UnityTest]
        public IEnumerator PooledChildReturnsToItsPoolWhenTheParentReturnsAndIsReusedWithNewArguments()
        {
            yield return new EnterPlayMode();
            Setup(parentRetained: 2);
            ParentView parent = top.Parent.Spawn(new Payload("parent one"));
            ChildView child = parent.PooledChild.Spawn(new Payload("child one"));
            LifetimePool childPool = parent.GetComponent<LifetimePool>();
            Assert.That((childPool.ActiveCount, childPool.InactiveCount), Is.EqualTo((1, 0)));

            parent.Events.End.OnNext(new());

            Assert.That((childPool.ActiveCount, childPool.InactiveCount), Is.EqualTo((0, 1)), "子はプールへ戻る");
            Assert.That(child.gameObject.activeSelf, Is.False, "子は非表示で待機する");
            Assert.That(child.Argument, Is.Null, "返却で引数は消える");

            ParentView reborrowed = top.Parent.Spawn(new Payload("parent two"));
            Assert.That(reborrowed, Is.SameAs(parent), "親は同じ個体が再貸出される");
            ChildView reused = reborrowed.PooledChild.Spawn(new Payload("child two"));
            Assert.That(reused, Is.SameAs(child), "子も、待機していた個体が新しい引数で再利用される");
            Assert.That(reused.Argument.Name, Is.EqualTo("child two"));
            Assert.That((childPool.ActiveCount, childPool.InactiveCount), Is.EqualTo((1, 0)));
            Assert.That((ParentScope.Builds, ChildScope.Builds), Is.EqualTo((1, 1)), "どちらも作り直さない");
        }

        [UnityTest]
        public IEnumerator PlainChildIsDestroyedWhenTheParentReturnsAndDoesNotAccumulate()
        {
            yield return new EnterPlayMode();
            Setup(parentRetained: 2);
            ParentView parent = top.Parent.Spawn(new Payload("parent"));
            for (int cycle = 1; cycle <= 3; cycle++)
            {
                ChildView plain = parent.PlainChild.Spawn(new Payload("plain " + cycle));
                Assert.That(CountChildScopes(), Is.EqualTo(1), "貸出のたびに増えない");

                parent.Events.End.OnNext(new());
                yield return null;
                Assert.That((bool)plain, Is.False, "親の返却で、非プールの子は破棄される");
                Assert.That(CountChildScopes(), Is.EqualTo(0));

                parent = top.Parent.Spawn(new Payload("parent again"));
            }
            Assert.That(ChildScope.Builds, Is.EqualTo(3), "非プールの子は、使用のたびに作り直される");
            Assert.That(ParentScope.Builds, Is.EqualTo(1), "親は同じ個体を使い回す");
        }

        [UnityTest]
        public IEnumerator RequestsToAReturnedChildAreIgnoredExceptDestroy()
        {
            yield return new EnterPlayMode();
            Setup(parentRetained: 2);
            ParentView parent = top.Parent.Spawn(new Payload("parent"));
            ChildView child = parent.PooledChild.Spawn(new Payload("child"));
            LifecycleEventHub staleEvents = child.Events;
            LifetimePool childPool = parent.GetComponent<LifetimePool>();
            parent.Events.End.OnNext(new());
            LifecycleEventHub admin = FindChildScope().Container.Resolve<LifecycleEventHub>();
            int spawned = SendRequestsToTheReturnedChild(admin, staleEvents);
            yield return null;

            Assert.That(spawned, Is.EqualTo(0), "返却済みの個体は、Spawn要求を実行しない");
            Assert.That((bool)child, Is.True, "終了した期間のHubからの要求は、次の使用へ届かない");
            Assert.That((childPool.ActiveCount, childPool.InactiveCount), Is.EqualTo((0, 1)));

            admin.Destroy.OnNext(new());
            yield return null;
            Assert.That((bool)child, Is.False, "管理用のHubからのDestroyは、待機中の個体を破棄する");
            Assert.That((childPool.ActiveCount, childPool.InactiveCount), Is.EqualTo((0, 0)));

            ParentView reborrowed = top.Parent.Spawn(new Payload("parent two"));
            ChildView replacement = reborrowed.PooledChild.Spawn(new Payload("child two"));
            Assert.That(replacement.Argument.Name, Is.EqualTo("child two"), "破棄された待機個体は、次の取得で作り直される");
            Assert.That(ChildScope.Builds, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator ParentReturningWhileAChildIsStartingDestroysTheChildAndKeepsThePoolUsable()
        {
            yield return new EnterPlayMode();
            Setup(parentRetained: 2);
            ParentView parent = top.Parent.Spawn(new Payload("parent"));
            SpawnAChildWhoseStartEndsTheParent(parent);
            yield return null;

            Assert.That(CountChildScopes(), Is.EqualTo(0), "開始を終えていない子は、プールへ戻さず破棄する");
            LifetimePool parentPool = ownerRoot.GetComponent<LifetimePool>();
            Assert.That((parentPool.ActiveCount, parentPool.InactiveCount), Is.EqualTo((0, 1)), "親は返却される");

            ParentView reborrowed = top.Parent.Spawn(new Payload("parent two"));
            ChildView child = reborrowed.PooledChild.Spawn(new Payload("child"));
            Assert.That(child.Argument.Name, Is.EqualTo("child"), "その後の取得は、通常どおり成功する");
            Assert.That(CountChildScopes(), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator DestroyingTheParentDestroysBorrowedAndWaitingChildrenOfBothKinds()
        {
            yield return new EnterPlayMode();
            Setup(parentRetained: 2);
            ParentView parent = top.Parent.Spawn(new Payload("parent"));
            ChildView borrowed = parent.PooledChild.Spawn(new Payload("borrowed"));
            ChildView waiting = parent.PooledChild.Spawn(new Payload("waiting"));
            ChildView plain = parent.PlainChild.Spawn(new Payload("plain"));
            waiting.Events.End.OnNext(new());
            Assert.That(CountChildScopes(), Is.EqualTo(3));

            parent.Events.Destroy.OnNext(new());
            yield return null;
            yield return null;

            Assert.That((bool)borrowed, Is.False);
            Assert.That((bool)waiting, Is.False);
            Assert.That((bool)plain, Is.False);
            Assert.That(CountChildScopes(), Is.EqualTo(0), "貸出中・待機中・非プールのどの子も残らない");
            Assert.That((bool)parent, Is.False);
        }

        [UnityTest]
        public IEnumerator ParentDiscardedByTheRetainedLimitTakesItsWaitingChildrenWithIt()
        {
            yield return new EnterPlayMode();
            Setup(parentRetained: 1);
            ParentView kept = top.Parent.Spawn(new Payload("kept"));
            ParentView discarded = top.Parent.Spawn(new Payload("discarded"));
            ChildView keptChild = kept.PooledChild.Spawn(new Payload("kept child"));
            ChildView discardedChild = discarded.PooledChild.Spawn(new Payload("discarded child"));
            Assert.That(CountChildScopes(), Is.EqualTo(2));

            kept.Events.End.OnNext(new());
            discarded.Events.End.OnNext(new());
            yield return null;
            yield return null;

            LifetimePool parentPool = ownerRoot.GetComponent<LifetimePool>();
            Assert.That((parentPool.ActiveCount, parentPool.InactiveCount), Is.EqualTo((0, 1)), "保持上限を超えた親は破棄される");
            Assert.That((bool)kept, Is.True);
            Assert.That((bool)keptChild, Is.True, "保持された親の待機中の子は残る");
            Assert.That((bool)discarded, Is.False);
            Assert.That((bool)discardedChild, Is.False, "破棄された親の子は、待機中でも破棄される");
            Assert.That(CountChildScopes(), Is.EqualTo(1));
        }

        // EnterPlayMode は、テスト本体の iterator が直接 yield したときだけ Unity が扱う。入れ子の iterator の中で yield すると、
        // Play モードへ入らないまま進む。そのため、各テストが先に EnterPlayMode を yield し、この準備は通常のメソッドにしている。
        void Setup(int parentRetained)
        {
            ParentScope.Builds = 0;
            ChildScope.Builds = 0;
            ChildView.Starting = null;
            TopSpawner.ParentRetained = parentRetained;

            MoldMetadata childMold = ChildMold();
            MoldMetadata parentMold = ParentMold();
            catalog = ScriptableObject.CreateInstance<PrefabCatalog>();
            catalog.EditorSetEntries(new[] { new MoldEntry("Child", childMold), new MoldEntry("Parent", parentMold) });

            ownerRoot = Make("owner");
            top = ownerRoot.AddComponent<TopSpawner>();
            MoldMetadata metadata = ownerRoot.AddComponent<MoldMetadata>();
            metadata.EditorBake(new MonoBehaviour[] { top }, new[]
            {
                new FactoryBinding(top, "parent", typeof(PooledFactory<Func<Payload, ParentView>>).AssemblyQualifiedName, "Parent")
            });
            OwnerScope scope = ownerRoot.AddComponent<OwnerScope>();
            var arguments = LifetimeArguments.Create();
            MoldTestTools.Call(scope, "Prepare", null, metadata, catalog, arguments, null, null, true);
            MoldTestTools.Call(scope, "BuildPrepared");
            MoldTestTools.Call(scope, "BeginUse", arguments);
        }

        // EnterPlayMode のドメイン再読み込みのあと、iterator のラムダが捕まえたローカル変数は null に戻る。
        // ラムダと、それが捕まえる変数は iterator の外に出して、再読み込みの影響を受けないようにする。
        static int SendRequestsToTheReturnedChild(LifecycleEventHub admin, LifecycleEventHub staleEvents)
        {
            int spawned = 0;
            admin.End.OnNext(new());
            admin.Spawn.OnNext(new SpawnRequest(() => spawned++));
            staleEvents.End.OnNext(new());
            staleEvents.Spawn.OnNext(new SpawnRequest(() => spawned++));
            staleEvents.Destroy.OnNext(new());
            return spawned;
        }

        static void SpawnAChildWhoseStartEndsTheParent(ParentView parent)
        {
            LifecycleEventHub parentEvents = parent.Events;
            ChildView.Starting = _ =>
            {
                ChildView.Starting = null;
                parentEvents.End.OnNext(new());
            };
            try
            {
                Assert.Throws<InvalidOperationException>(() => parent.PooledChild.Spawn(new Payload("starting")),
                    "開始中に親が終了した子は、成功した個体として返さない");
            }
            finally { ChildView.Starting = null; }
        }

        MoldMetadata ChildMold()
        {
            GameObject root = Make("child mold");
            root.SetActive(false);
            ChildView view = root.AddComponent<ChildView>();
            MoldMetadata metadata = root.AddComponent<MoldMetadata>();
            metadata.EditorBake(new MonoBehaviour[] { view }, Array.Empty<FactoryBinding>());
            metadata.EditorSetScopeType(typeof(ChildScope));
            return metadata;
        }

        MoldMetadata ParentMold()
        {
            GameObject root = Make("parent mold");
            root.SetActive(false);
            ParentView view = root.AddComponent<ParentView>();
            MoldMetadata metadata = root.AddComponent<MoldMetadata>();
            metadata.EditorBake(new MonoBehaviour[] { view }, new[]
            {
                new FactoryBinding(view, "pooledChild", typeof(PooledFactory<Func<Payload, ChildView>>).AssemblyQualifiedName, "Child"),
                new FactoryBinding(view, "plainChild", typeof(Factory<Func<Payload, ChildView>>).AssemblyQualifiedName, "Child")
            });
            metadata.EditorSetScopeType(typeof(ParentScope));
            return metadata;
        }

        static int CountChildScopes() => UnityEngine.Object.FindObjectsByType<ChildScope>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;

        static ChildScope FindChildScope()
        {
            ChildScope[] scopes = UnityEngine.Object.FindObjectsByType<ChildScope>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.That(scopes.Length, Is.EqualTo(1));
            return scopes[0];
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
            ChildView.Starting = null;
            foreach (GameObject instance in created)
            {
                if (instance) UnityEngine.Object.Destroy(instance);
            }
            created.Clear();
            if (catalog) UnityEngine.Object.Destroy(catalog);
            yield return null;
            yield return new ExitPlayMode();
        }

        public record Payload(string Name);

        public class OwnerScope : LifetimeObject
        {
            protected override void Install(ContainerInstaller installer) { }
            protected override void Register(ComponentRegister register) { }
        }

        public class ParentScope : LifetimeObject
        {
            public static int Builds;
            protected override void Install(ContainerInstaller installer) => Builds++;
            protected override void Register(ComponentRegister register) => register.ComponentInChild<ParentView>();
        }

        public class ChildScope : LifetimeObject
        {
            public static int Builds;
            protected override void Install(ContainerInstaller installer) => Builds++;
            protected override void Register(ComponentRegister register) => register.ComponentInChild<ChildView>();
        }

        public class TopSpawner : MonoBehaviour, ILifetimeSpawner
        {
            public static int ParentRetained = 2;
            [Mold("Parent")] PooledFactory<Func<Payload, ParentView>> parent;
            public PooledFactory<Func<Payload, ParentView>> Parent => parent;
            public void SpawnConfigure(SpawnerBuilder builder) => builder.Register().Inject(out parent, nameof(parent), ParentRetained);
        }

        /// <summary>プール対象の親。使用のたびに、親のコードが子の生成を呼ぶ（ここではテストが呼ぶ）。</summary>
        public class ParentView : MonoBehaviour, IInjectable, ILifetimeSpawner
        {
            [Mold("Child")] PooledFactory<Func<Payload, ChildView>> pooledChild;
            [Mold("Child")] Factory<Func<Payload, ChildView>> plainChild;
            public Payload Argument;
            public LifecycleEventHub Events;
            public PooledFactory<Func<Payload, ChildView>> PooledChild => pooledChild;
            public Factory<Func<Payload, ChildView>> PlainChild => plainChild;
            public void Injection(InjectableResolver resolver) { resolver.Inject(out Argument); resolver.Inject(out Events); }
            public void SpawnConfigure(SpawnerBuilder builder)
            {
                builder.Register().Inject(out pooledChild, nameof(pooledChild), 4);
                builder.Register().Inject(out plainChild, nameof(plainChild));
            }
        }

        public class ChildView : MonoBehaviour, IInjectable
        {
            /// <summary>使用開始の Injection の中で呼ぶ。開始中に親が終了する場合を作るためのフック。</summary>
            public static Action<ChildView> Starting;
            public Payload Argument;
            public LifecycleEventHub Events;
            public void Injection(InjectableResolver resolver)
            {
                resolver.Inject(out Argument);
                resolver.Inject(out Events);
                // 返却時の再注入では引数が default になるので、実際の使用開始のときだけ呼ぶ。
                if (Argument != null) Starting?.Invoke(this);
            }
        }
    }
}
