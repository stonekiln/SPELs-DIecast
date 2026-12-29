#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を、中身として使う。
using DIecast.Events;
using DIecast.Lifetimes;
using DIecast.Lifetimes.Lifecycle;
using DIecast.Lifetimes.Pooling;
using DIecast.Prefabs;
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using DIecast.Scopes.Messages;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VContainer;

namespace DIecast.Testing
{
    /// <summary>
    /// Mold（Prefab と事前生成）を作らずに、コードで組んだ部品を1つの個体として動かす。PlayMode 専用。
    /// <c>Begin</c> で使用を始め、<see cref="End"/>（または部品が発行する EndRequest）で終える。
    /// 同じ個体を使い直すので、<see cref="PooledFactory{TDelegate}"/> で返して借り直したときと同じ順で部品が呼ばれる。
    /// </summary>
    /// <remarks>
    /// 対象は <c>root</c> とその子の MonoBehaviour。SPELs のインターフェイスを持つ部品は、その型で自動登録する（同じ型が2つ以上ある部品は登録しない）。
    /// それ以外の部品やサービスは <c>register</c> で登録する。Factory を持つ部品（<see cref="ILifetimeSpawner"/>）は扱えないので、<see cref="MoldTestHost"/> を使う。
    /// </remarks>
    public sealed class ComponentTestHost : IDisposable
    {
        readonly Action<IContainerBuilder> register;
        readonly MonoBehaviour[] components;
        readonly LifetimeOwnership ownership = new();
        IObjectResolver container;
        InjectableResolver resolver;
        LifecycleRunner lifecycle;
        LifetimeArguments arguments;
        bool disposed;

        /// <param name="root">個体のルート。渡した時点で非 active にし、使用中だけ active にする。<see cref="Dispose"/> で破棄する。</param>
        /// <param name="register">部品が受け取るイベントやモデルの登録。最初の <c>Begin</c> で1回だけ呼ぶ。</param>
        public ComponentTestHost(GameObject root, Action<IContainerBuilder> register = null)
        {
            if (!Application.isPlaying) throw new InvalidOperationException("ComponentTestHost works only in Play Mode. Use it from a PlayMode test.");
            if (!root) throw new ArgumentNullException(nameof(root));
            components = root.GetComponentsInChildren<MonoBehaviour>(true).Where(component => component).ToArray();
            MonoBehaviour spawner = components.FirstOrDefault(component => component is ILifetimeSpawner);
            if (spawner)
                throw new ArgumentException(SpelsMessage.Format(126, spawner.GetType().Name + ": ComponentTestHost cannot set up Factories. Use MoldTestHost with a baked Mold."), nameof(root));
            GameObject = root;
            this.register = register;
            root.SetActive(false);
            ownership.TrackRoot(root);
        }

        /// <summary>個体のルート。破棄された後は、Unity の null になる。</summary>
        public GameObject GameObject { get; }

        /// <summary>個体の状態。最初の <c>Begin</c> の前は <see cref="LifecycleState.Created"/>。</summary>
        public LifecycleState State => lifecycle?.State ?? LifecycleState.Created;

        /// <summary>登録したサービスや部品を取り出す。最初の <c>Begin</c> の後に呼ぶ。</summary>
        public T Resolve<T>()
            => container != null ? container.Resolve<T>() : throw new InvalidOperationException("Call Begin before Resolve.");

        /// <summary>引数なしで使用を始める。</summary>
        public void Begin() => Begin(LifetimeArguments.Create());

        /// <summary>引数を渡して使用を始める。型の組は、最初の <c>Begin</c> と同じにする（Factory と同じ）。</summary>
        public void Begin<T1>(T1 first) => Begin(LifetimeArguments.Create(first));

        public void Begin<T1, T2>(T1 first, T2 second) => Begin(LifetimeArguments.Create(first, second));

        public void Begin<T1, T2, T3>(T1 first, T2 second, T3 third) => Begin(LifetimeArguments.Create(first, second, third));

        /// <summary>使用を終える（部品が EndRequest を発行したのと同じ）。個体は破棄せず、次の <c>Begin</c> で使い直せる。</summary>
        public void End() => lifecycle?.EndForOwner();

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try { lifecycle?.Dispose(); }
            finally
            {
                try { container?.Dispose(); }
                finally
                {
                    try { ownership.Dispose(); }
                    finally
                    {
                        if (GameObject) UnityEngine.Object.Destroy(GameObject);
                    }
                }
            }
        }

        void Begin(LifetimeArguments next)
        {
            if (disposed) throw new ObjectDisposedException(nameof(ComponentTestHost));
            if (!GameObject) throw new ObjectDisposedException(nameof(ComponentTestHost), "The root GameObject has been destroyed.");
            if (lifecycle == null) Build(next);
            else arguments.Replace(next);
            ownership.BeginUsage();
            lifecycle.Run(resolver);
        }

        void Build(LifetimeArguments first)
        {
            ContainerBuilder builder = new();
            builder.RegisterEventHub<LifecycleEventHub>();
            builder.RegisterInstance<IOwnershipTracker>(ownership);
            first.Register(builder);
            register?.Invoke(builder);
            // register が登録した型は、そのままにする。
            List<MonoBehaviour> targets = components.Where(MoldMetadata.IsAutoRegistrable)
                .GroupBy(component => component.GetType()).Where(group => group.Count() == 1).Select(group => group.First())
                .Where(component => !builder.Exists(component.GetType(), includeInterfaceTypes: true)).ToList();
            foreach (MonoBehaviour target in targets) builder.RegisterInstance((object)target, target.GetType());
            builder.RegisterBuildCallback(built =>
            {
                foreach (MonoBehaviour target in targets) built.Inject(target);
            });
            container = builder.Build();
            arguments = first;
            resolver = new InjectableResolver(container);
            lifecycle = new LifecycleRunner(components, container.Resolve<LifecycleEventHub>(),
                () => ownership.SetVisible(true), ownership.EndUsage, () => UnityEngine.Object.Destroy(GameObject),
                returnToPool: () => { }, clearArguments: arguments.Clear);
        }
    }
}
