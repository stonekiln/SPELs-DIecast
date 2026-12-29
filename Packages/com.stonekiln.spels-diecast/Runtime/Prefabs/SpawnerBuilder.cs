#pragma warning disable 0618 // LifetimePool と LifetimePoolStorage は 2.0.0 で internal にする予告つき。内部と契約の試験では使う。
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
        [Obsolete("Use the SpawnerBuilder passed to ILifetimeSpawner.SpawnConfigure. This constructor becomes internal in 2.0.0.")]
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
                SpawnHolder poolHolder = SpawnHolder.CreateUnder(spawnerTransform, parent);
                poolHolder.Watch(pool);
                pool.Configure(parent, prefab.name, arguments => CreateScope(scopeType, prefab, arguments, pool, ref poolHolder), maxRetained);
                // Spawn のマーカーは Rent の中にある。包みのラムダを挟むと、貸出から登録・使用開始までの呼び出しの段が1つ増える。
                return pool.Rent;
            }
            SpawnHolder holder = parent ? SpawnHolder.CreateUnder(spawnerTransform, parent) : null;
            return arguments =>
            {
                using (LifetimeMarkers.Spawn.Auto())
                {
                    if (!parent || !parent.AcceptsSpawning)
                        throw new InvalidOperationException(SpelsMessage.Format(14, "Cannot spawn because the owner Lifetime has already ended."));
                    LifetimeObject scope = CreateScope(scopeType, prefab, arguments, null, ref holder);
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
        // Mold のルート自身にスコープを付ける。置き場（非 active）の下に作り、非 active のまま構築して表示親へ移すので、
        // Mold の Awake は最初の表示（使用開始の最後）で1回だけ走る。
        // CreateScope マーカーはこのメソッドの中にある。マーカーだけの包みメソッドを挟むと、スコープ構築中（登録時）の呼び出しの段が1つ増える。
        LifetimeObject CreateScope(Type scopeType, MoldMetadata prefab, LifetimeArguments arguments, LifetimePool pool, ref SpawnHolder holder)
        {
            using (LifetimeMarkers.CreateScope.Auto())
            {
                if (!holder)
                {
                    if (!spawnerTransform)
                        throw new InvalidOperationException(SpelsMessage.Format(117, prefab.name + ": Cannot spawn because the Transform of the spawner has been destroyed."));
                    // 表示親の子をまとめて壊す処理は置き場も壊すので、作り直す。
                    holder = SpawnHolder.CreateUnder(spawnerTransform, parent);
                    if (pool) holder.Watch(pool);
                }
                MoldMetadata instance = UnityEngine.Object.Instantiate(prefab, holder.transform, false);
                LifetimeObject scope = null;
                try
                {
                    instance.gameObject.SetActive(false);
                    scope = (LifetimeObject)instance.gameObject.AddComponent(scopeType);
                    scope.AwakeBeforeBuild();
                    scope.Prepare(parent, instance, parent ? parent.Catalog : null, arguments, pool, spawnerTransform);
                    scope.SetSpawnHolder(holder);
                    scope.BuildPrepared();
                    // 置き場を末尾へ移して、個体の兄弟の番号を置き場が無いときと同じに保つ。
                    holder.transform.SetAsLastSibling();
                    return scope;
                }
                catch
                {
                    if (scope) scope.DestroyForOwner();
                    else UnityEngine.Object.Destroy(instance.gameObject);
                    throw;
                }
            }
        }
    }
}
