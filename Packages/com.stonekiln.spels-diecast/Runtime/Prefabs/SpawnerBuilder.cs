using DIecast.Lifetimes;
using DIecast.Lifetimes.Pooling;
using DIecast.Prefabs.Molds;
using DIecast.Prefabs.Spawning;
using DIecast.Scopes;
using System;
using UnityEngine;
using VContainer;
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
        // プールの有無は戻りの Injector の型で分かれ、Factory<TDelegate> と PooledFactory<TDelegate> の取り違えはコンパイルで止まる。
        public SpawnerInjector Register() => new(Declared(false, 0));
        public PooledSpawnerInjector RegisterPooled(int maxRetained = 64) => new(Declared(true, maxRetained));
        // 明示Prefab版は移行用。通常のゲームコードは属性版を使う。
        public SpawnerInjector Register(GameObject prefab)
            => new((_, _) => Bind(RequireMetadata(prefab), false, 0));
        public PooledSpawnerInjector RegisterPooled(GameObject prefab, int maxRetained = 64)
            => new((_, _) => Bind(RequireMetadata(prefab), true, maxRetained));
        Func<Type, string, Func<LifetimeArguments, IObjectResolver>> Declared(bool pooled, int maxRetained)
            => (factoryType, fieldName) =>
            {
                if (!spawner || !metadata || !parent) throw new InvalidOperationException("Spawnerの所有者・対応表・親Lifetimeがありません。");
                FactoryBinding binding = metadata.Select(spawner, factoryType, fieldName);
                return Bind(parent.Catalog.Get(binding.Path), pooled, maxRetained);
            };
        Func<LifetimeArguments, IObjectResolver> Bind(MoldMetadata prefab, bool pooled, int maxRetained)
        {
            if (!spawnerTransform || !prefab || !prefab.IsBaked) throw new InvalidOperationException("生成先またはMoldの事前生成情報がありません。");
            // 最初の生成まで待たず、スコープの起動時に型の設定漏れが分かるようにする。
            Type scopeType = RequireScopeType(prefab);
            if (pooled)
            {
                if (!parent || maxRetained <= 0) throw new InvalidOperationException("Poolには有効な所有Lifetimeと保持数が必要です。");
                LifetimePool pool = spawnerTransform.gameObject.AddComponent<LifetimePool>();
                pool.Configure(parent, arguments => CreateScope(scopeType, prefab, arguments, pool), maxRetained);
                return pool.Rent;
            }
            return arguments =>
            {
                if (!parent || !parent.AcceptsSpawning)
                    throw new InvalidOperationException("所有元のLifetimeが終了しているため、生成できません。");
                LifetimeObject scope = CreateScope(scopeType, prefab, arguments, null);
                try { scope.BeginUse(arguments); return scope.Container; }
                catch { scope.DestroyForOwner(); throw; }
            };
        }
        static MoldMetadata RequireMetadata(GameObject prefab)
            => prefab && prefab.TryGetComponent(out MoldMetadata metadata) && metadata.IsBaked
                ? metadata : throw new InvalidOperationException("PrefabのMoldMetadataをEditorで生成してください。");
        // 型はMoldが持つので、設定漏れ・型の改名・LifetimeObject 以外の型は、Spawner の登録時に分かるエラーにする。
        static Type RequireScopeType(MoldMetadata prefab)
        {
            if (string.IsNullOrEmpty(prefab.ScopeTypeName))
                throw new InvalidOperationException(prefab.name + ": Moldのスコープ型が未設定です。MoldMetadata の Inspector で設定してください。");
            Type scopeType = prefab.ScopeType
                ?? throw new InvalidOperationException(prefab.name + ": Moldのスコープ型が見つかりません（改名や削除の可能性があります）: " + prefab.ScopeTypeName);
            if (!typeof(LifetimeObject).IsAssignableFrom(scopeType) || scopeType.IsAbstract || scopeType.ContainsGenericParameters)
                throw new InvalidOperationException(prefab.name + ": Moldのスコープ型は生成可能な LifetimeObject の派生型にしてください: " + scopeType.FullName);
            return scopeType;
        }
        LifetimeObject CreateScope(Type scopeType, MoldMetadata prefab, LifetimeArguments arguments, LifetimePool pool)
        {
            GameObject scopeObject = new(scopeType.Name);
            LifetimeObject scope = null;
            try
            {
                scopeObject.transform.SetParent(parent ? parent.transform : spawnerTransform, false);
                // Awakeは自動Buildしない。初期情報を渡した後に明示構築する。
                scope = (LifetimeObject)scopeObject.AddComponent(scopeType);
                MoldMetadata instance = UnityEngine.Object.Instantiate(prefab, scopeObject.transform, false);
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
