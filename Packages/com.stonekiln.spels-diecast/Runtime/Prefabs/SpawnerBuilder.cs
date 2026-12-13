using DIecast.Lifetimes;
using DIecast.Lifetimes.Pooling;
using DIecast.Lifetimes.Profiling;
using DIecast.Prefabs.Molds;
using DIecast.Prefabs.Spawning;
using DIecast.Scopes;
using System;
using UnityEngine;
using VContainer;
using DIecast.Scopes.Messages;
namespace DIecast.Prefabs
{
    public sealed class SpawnerBuilder
    {
        readonly MonoBehaviour spawner;
        readonly Transform spawnerTransform;
        readonly LifetimeObject parent;
        readonly MoldMetadata metadata;
        public SpawnerBuilder(Transform transform, LifetimeObject scope)
        { spawnerTransform = transform; parent = scope; }
        internal SpawnerBuilder(MonoBehaviour spawner, LifetimeObject parent, MoldMetadata metadata)
        { this.spawner = spawner; spawnerTransform = spawner.transform; this.parent = parent; this.metadata = metadata; }
        // 生成するスコープの型は Mold(MoldMetadata)が持つ。Spawner は、どの Mold を、プールするかどうかだけを決める。
        // プールの有無はフィールドの型(Factory<TDelegate> か PooledFactory<TDelegate>)で決まり、保持数は PooledFactory の Inject に渡す。
        public SpawnerInjector Register() => new(Declared());
        // 明示Prefab版は移行用。通常のゲームコードは属性版を使う。
        public SpawnerInjector Register(GameObject prefab)
            => new((_, _, maxRetained) => Bind(RequireMetadata(prefab), maxRetained > 0, maxRetained));
        Func<Type, string, int, Func<LifetimeArguments, IObjectResolver>> Declared()
            => (factoryType, fieldName, maxRetained) =>
            {
                if (!spawner || !metadata || !parent) throw new InvalidOperationException(SpelsMessage.Format(3, "The Spawner has no owner component, factory table or parent Lifetime."));
                FactoryBinding binding = metadata.Select(spawner, factoryType, fieldName);
                return Bind(parent.Catalog.GetNormalized(binding.Path), maxRetained > 0, maxRetained);
            };
        Func<LifetimeArguments, IObjectResolver> Bind(MoldMetadata prefab, bool pooled, int maxRetained)
        {
            if (!spawnerTransform || !prefab || !prefab.IsBaked) throw new InvalidOperationException(SpelsMessage.Format(2, "The spawn target is missing, or the Mold has not been baked."));
            // 最初の生成まで待たず、スコープの起動時に型の設定漏れが分かるようにする。
            Type scopeType = RequireScopeType(prefab);
            if (pooled)
            {
                if (!parent || maxRetained <= 0) throw new InvalidOperationException(SpelsMessage.Format(15, "A pool needs a live owner Lifetime and a retained count of 1 or more."));
                LifetimePool pool = spawnerTransform.gameObject.AddComponent<LifetimePool>();
                pool.Configure(parent, arguments => CreateScope(scopeType, prefab, arguments, pool), maxRetained);
                // マーカーで包むため、pool.Rent を直接返さずラムダにする。ラムダは束縛時に1回作るだけで、呼び出しごとの割当は増えない。
                return arguments =>
                {
                    using (LifetimeMarkers.Spawn.Auto()) return pool.Rent(arguments);
                };
            }
            return arguments =>
            {
                using (LifetimeMarkers.Spawn.Auto())
                {
                    if (!parent || !parent.AcceptsSpawning)
                        throw new InvalidOperationException(SpelsMessage.Format(14, "Cannot spawn because the owner Lifetime has already ended."));
                    LifetimeObject scope = CreateScope(scopeType, prefab, arguments, null);
                    try { scope.BeginUse(arguments); return scope.Container; }
                    catch { scope.DestroyForOwner(); throw; }
                }
            };
        }
        static MoldMetadata RequireMetadata(GameObject prefab)
            => prefab && prefab.TryGetComponent(out MoldMetadata metadata) && metadata.IsBaked
                ? metadata : throw new InvalidOperationException(SpelsMessage.Format(1, "The prefab has no baked MoldMetadata. In the Editor, run SPELs-DIecast > Rebuild open scenes."));
        // 型はMoldが持つので、設定漏れ・型の改名・LifetimeObject 以外の型は、Spawner の登録時に分かるエラーにする。
        static Type RequireScopeType(MoldMetadata prefab)
        {
            if (string.IsNullOrEmpty(prefab.ScopeTypeName))
                throw new InvalidOperationException(SpelsMessage.Format(4, prefab.name + ": The Mold's scope type is not set. Set it in the MoldMetadata Inspector."));
            Type scopeType = prefab.ScopeType
                ?? throw new InvalidOperationException(SpelsMessage.Format(5, prefab.name + ": The Mold's scope type was not found (it may have been renamed or deleted): " + prefab.ScopeTypeName));
            if (!typeof(LifetimeObject).IsAssignableFrom(scopeType) || scopeType.IsAbstract || scopeType.ContainsGenericParameters)
                throw new InvalidOperationException(SpelsMessage.Format(6, prefab.name + ": The scope type must be a concrete, non-generic LifetimeObject subclass: " + scopeType.FullName));
            return scopeType;
        }
        LifetimeObject CreateScope(Type scopeType, MoldMetadata prefab, LifetimeArguments arguments, LifetimePool pool)
        {
            using (LifetimeMarkers.CreateScope.Auto()) return CreateScopeCore(scopeType, prefab, arguments, pool);
        }
        LifetimeObject CreateScopeCore(Type scopeType, MoldMetadata prefab, LifetimeArguments arguments, LifetimePool pool)
        {
            GameObject scopeObject = new(scopeType.Name);
            LifetimeObject scope = null;
            try
            {
                scopeObject.transform.SetParent(parent ? parent.transform : spawnerTransform, false);
                // Awakeは自動Buildしない。初期情報を渡した後に明示構築する。
                scope = (LifetimeObject)scopeObject.AddComponent(scopeType);
                // Mold は最初から非 active で作る。active のまま作ると、各コンポーネントの Awake と OnEnable が走ったあとに
                // 所有側が非 active にし、使用開始でもう一度 active にする二重の有効化になる。
                // 親（スコープ）を一時的に非 active にして Instantiate すると、Mold の Awake は呼ばれない。
                // Awake は最初の表示（使用開始の最後）で1回だけ走る。
                MoldMetadata instance;
                scopeObject.SetActive(false);
                try
                {
                    instance = UnityEngine.Object.Instantiate(prefab, scopeObject.transform, false);
                    instance.gameObject.SetActive(false);
                }
                finally
                {
                    // 戻さないと、スコープ自身の Awake が走らず OnDestroy も呼ばれない（失敗時の破棄が漏れる）。
                    scopeObject.SetActive(true);
                }
                scope.Prepare(parent, instance, parent ? parent.Catalog : null, arguments, pool, spawnerTransform);
                scope.BuildPrepared();
                return scope;
            }
            catch
            {
                if (scope) scope.DestroyForOwner();
                else UnityEngine.Object.Destroy(scopeObject);
                throw;
            }
        }
    }
}
