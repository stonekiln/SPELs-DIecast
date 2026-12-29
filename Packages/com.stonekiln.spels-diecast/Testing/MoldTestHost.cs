using DIecast.Lifetimes.Pooling;
using DIecast.Prefabs;
using DIecast.Prefabs.Catalogs;
using DIecast.Prefabs.Molds;
using DIecast.Prefabs.Spawning;
using DIecast.Scopes;
using System;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace DIecast.Testing
{
    /// <summary>
    /// テストで Mold を生成して終わらせる、親の Lifetime の代わり。PlayMode 専用（Edit Mode では Awake や表示の順序が実行時と違う）。
    /// <see cref="Dispose"/> で、親と生成した個体をまとめて破棄する。
    /// </summary>
    public sealed class MoldTestHost : IDisposable
    {
        GameObject host;
        readonly MoldTestScope scope;

        /// <param name="register">親スコープに登録するサービス（Mold が親から受け取るイベントやモデル）。</param>
        /// <param name="catalog">生成する Mold が、さらに Factory で別の Mold を生成するときのカタログ。</param>
        public MoldTestHost(Action<IContainerBuilder> register = null, PrefabCatalog catalog = null)
        {
            if (!Application.isPlaying) throw new InvalidOperationException("MoldTestHost works only in Play Mode. Use it from a PlayMode test.");
            host = new GameObject("[SPELs-DIecast] Mold Test Host");
            try
            {
                host.SetActive(false);
                GameObject model = new("model");
                model.transform.SetParent(host.transform, false);
                MoldMetadata metadata = model.AddComponent<MoldMetadata>();
                metadata.InitializeEmpty();
                scope = host.AddComponent<MoldTestScope>();
                host.SetActive(true);
                LifetimeArguments arguments = LifetimeArguments.Create();
                scope.Prepare(null, metadata, catalog, arguments, null, null, sceneRoot: true);
                using (LifetimeScope.Enqueue(builder => register?.Invoke(builder))) scope.BuildPrepared();
                scope.BeginUse(arguments);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        /// <summary>親スコープに登録したサービスを取り出す。</summary>
        public T Resolve<T>() => scope.Container.Resolve<T>();

        public SpawnedMold Spawn(GameObject mold)
        {
            Builder(mold).Inject(out Func<LifetimeScope> spawn);
            return new SpawnedMold((LifetimeObject)spawn());
        }

        public SpawnedMold Spawn<T1>(GameObject mold, T1 first)
        {
            Builder(mold).Inject(out Func<T1, LifetimeScope> spawn);
            return new SpawnedMold((LifetimeObject)spawn(first));
        }

        public SpawnedMold Spawn<T1, T2>(GameObject mold, T1 first, T2 second)
        {
            Builder(mold).Inject(out Func<T1, T2, LifetimeScope> spawn);
            return new SpawnedMold((LifetimeObject)spawn(first, second));
        }

        public SpawnedMold Spawn<T1, T2, T3>(GameObject mold, T1 first, T2 second, T3 third)
        {
            Builder(mold).Inject(out Func<T1, T2, T3, LifetimeScope> spawn);
            return new SpawnedMold((LifetimeObject)spawn(first, second, third));
        }

        public void Dispose()
        {
            if (!host) return;
            UnityEngine.Object.DestroyImmediate(host);
            host = null;
        }

        SpawnerInjector Builder(GameObject mold)
        {
            if (!host) throw new ObjectDisposedException(nameof(MoldTestHost));
            if (!mold) throw new ArgumentNullException(nameof(mold));
            return new SpawnerBuilder(host.transform, scope).Register(mold);
        }
    }
}
