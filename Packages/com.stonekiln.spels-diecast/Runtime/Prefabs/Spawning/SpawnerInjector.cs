#pragma warning disable 0618 // LifetimePool と LifetimePoolStorage は 2.0.0 で internal にする予告つき。内部と契約の試験では使う。
using DIecast.Lifetimes;
using DIecast.Lifetimes.Pooling;
using System;
using VContainer;
using DIecast.Scopes.Messages;
namespace DIecast.Prefabs.Spawning
{
    /// <summary>
    /// <c>SpawnerBuilder.Register()</c> が返す Factory の取得口。
    /// 生成のたびに個体を作るか、プールするかは、フィールドの型（<see cref="Factory{TDelegate}"/> か <see cref="PooledFactory{TDelegate}"/>）で決まる。
    /// プール固有の設定（保持数）は、<see cref="PooledFactory{TDelegate}"/> の <c>Inject</c> の引数で渡す。
    /// </summary>
    public sealed class SpawnerInjector
    {
        /// <summary>プールの待機個体を保持する数の既定値。貸出中の個体は数えない。</summary>
        public const int DefaultMaxRetained = 64;

        // 束縛の第3引数は保持数。0 はプールしない。
        readonly Func<Type, string, int, Func<LifetimeArguments, IObjectResolver>> bind;
        internal SpawnerInjector(Func<Type, string, int, Func<LifetimeArguments, IObjectResolver>> bind) => this.bind = bind;

        Func<LifetimeArguments, IObjectResolver> Plain(Type factoryType, string fieldName) => bind(factoryType, fieldName, 0);
        Func<LifetimeArguments, IObjectResolver> Pooled(Type factoryType, string fieldName, int maxRetained)
            => bind(factoryType, fieldName, maxRetained > 0
                ? maxRetained
                : throw new ArgumentOutOfRangeException(nameof(maxRetained), SpelsMessage.Format(16, "The retained count of a pool must be 1 or more.")));

        // 束縛が返す生成処理はプールの Rent そのものなので、対象のプールは処理の持ち主から分かる。
        static PooledFactory<TDelegate> Pool<TDelegate>(Func<LifetimeArguments, IObjectResolver> acquire,
            Func<Func<LifetimeArguments, IObjectResolver>, TDelegate> wrap, Func<LifetimeArguments> emptyArguments) where TDelegate : Delegate
            => new(wrap(acquire), acquire.Target as LifetimePool, emptyArguments);

        // 生成のたびに個体を作る。
        /// <summary>生成のたびに個体を作る Factory を受け取る。対応する Mold は、受け取るフィールドの <see cref="MoldAttribute"/> で指定する。同じ型のフィールドが複数あるときは <paramref name="fieldName"/> で選ぶ。</summary>
        public void Inject(out Factory<Action> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForAction(Plain(typeof(Factory<Action>), fieldName)));
        public void Inject<TResult>(out Factory<Func<TResult>> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForFunc<TResult>(Plain(typeof(Factory<Func<TResult>>), fieldName)));
        public void Inject<T1>(out Factory<Action<T1>> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForAction<T1>(Plain(typeof(Factory<Action<T1>>), fieldName)));
        public void Inject<T1, TResult>(out Factory<Func<T1, TResult>> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForFunc<T1, TResult>(Plain(typeof(Factory<Func<T1, TResult>>), fieldName)));
        public void Inject<T1, T2>(out Factory<Action<T1, T2>> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForAction<T1, T2>(Plain(typeof(Factory<Action<T1, T2>>), fieldName)));
        public void Inject<T1, T2, TResult>(out Factory<Func<T1, T2, TResult>> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForFunc<T1, T2, TResult>(Plain(typeof(Factory<Func<T1, T2, TResult>>), fieldName)));
        public void Inject<T1, T2, T3>(out Factory<Action<T1, T2, T3>> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForAction<T1, T2, T3>(Plain(typeof(Factory<Action<T1, T2, T3>>), fieldName)));
        public void Inject<T1, T2, T3, TResult>(out Factory<Func<T1, T2, T3, TResult>> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForFunc<T1, T2, T3, TResult>(Plain(typeof(Factory<Func<T1, T2, T3, TResult>>), fieldName)));

        // プールした個体を再利用する。maxRetained は待機個体の保持数。
        /// <summary>個体を再利用する Factory を受け取る。<paramref name="maxRetained"/> は待機しておく数の上限（1 以上、既定 64）で、同時に貸し出せる数の上限ではない。</summary>
        public void Inject(out PooledFactory<Action> factory, string fieldName = null, int maxRetained = DefaultMaxRetained)
            => factory = Pool(Pooled(typeof(PooledFactory<Action>), fieldName, maxRetained), FactoryDelegates.ForAction,
                static () => LifetimeArguments.Create());
        public void Inject<TResult>(out PooledFactory<Func<TResult>> factory, string fieldName = null, int maxRetained = DefaultMaxRetained)
            => factory = Pool(Pooled(typeof(PooledFactory<Func<TResult>>), fieldName, maxRetained), FactoryDelegates.ForFunc<TResult>,
                static () => LifetimeArguments.Create());
        public void Inject<T1>(out PooledFactory<Action<T1>> factory, string fieldName = null, int maxRetained = DefaultMaxRetained)
            => factory = Pool(Pooled(typeof(PooledFactory<Action<T1>>), fieldName, maxRetained), FactoryDelegates.ForAction<T1>,
                static () => LifetimeArguments.Create<T1>(default));
        public void Inject<T1, TResult>(out PooledFactory<Func<T1, TResult>> factory, string fieldName = null, int maxRetained = DefaultMaxRetained)
            => factory = Pool(Pooled(typeof(PooledFactory<Func<T1, TResult>>), fieldName, maxRetained), FactoryDelegates.ForFunc<T1, TResult>,
                static () => LifetimeArguments.Create<T1>(default));
        public void Inject<T1, T2>(out PooledFactory<Action<T1, T2>> factory, string fieldName = null, int maxRetained = DefaultMaxRetained)
            => factory = Pool(Pooled(typeof(PooledFactory<Action<T1, T2>>), fieldName, maxRetained), FactoryDelegates.ForAction<T1, T2>,
                static () => LifetimeArguments.Create<T1, T2>(default, default));
        public void Inject<T1, T2, TResult>(out PooledFactory<Func<T1, T2, TResult>> factory, string fieldName = null, int maxRetained = DefaultMaxRetained)
            => factory = Pool(Pooled(typeof(PooledFactory<Func<T1, T2, TResult>>), fieldName, maxRetained), FactoryDelegates.ForFunc<T1, T2, TResult>,
                static () => LifetimeArguments.Create<T1, T2>(default, default));
        public void Inject<T1, T2, T3>(out PooledFactory<Action<T1, T2, T3>> factory, string fieldName = null, int maxRetained = DefaultMaxRetained)
            => factory = Pool(Pooled(typeof(PooledFactory<Action<T1, T2, T3>>), fieldName, maxRetained), FactoryDelegates.ForAction<T1, T2, T3>,
                static () => LifetimeArguments.Create<T1, T2, T3>(default, default, default));
        public void Inject<T1, T2, T3, TResult>(out PooledFactory<Func<T1, T2, T3, TResult>> factory, string fieldName = null, int maxRetained = DefaultMaxRetained)
            => factory = Pool(Pooled(typeof(PooledFactory<Func<T1, T2, T3, TResult>>), fieldName, maxRetained), FactoryDelegates.ForFunc<T1, T2, T3, TResult>,
                static () => LifetimeArguments.Create<T1, T2, T3>(default, default, default));

        // 素のデリゲートで受け取る形。プールしない。
        public void Inject(out Action factory) => factory = FactoryDelegates.ForAction(Plain(typeof(Action), null));
        public void Inject<TResult>(out Func<TResult> factory) => factory = FactoryDelegates.ForFunc<TResult>(Plain(typeof(Func<TResult>), null));
        public void Inject<T1>(out Action<T1> factory) => factory = FactoryDelegates.ForAction<T1>(Plain(typeof(Action<T1>), null));
        public void Inject<T1, TResult>(out Func<T1, TResult> factory) => factory = FactoryDelegates.ForFunc<T1, TResult>(Plain(typeof(Func<T1, TResult>), null));
        public void Inject<T1, T2>(out Action<T1, T2> factory) => factory = FactoryDelegates.ForAction<T1, T2>(Plain(typeof(Action<T1, T2>), null));
        public void Inject<T1, T2, TResult>(out Func<T1, T2, TResult> factory) => factory = FactoryDelegates.ForFunc<T1, T2, TResult>(Plain(typeof(Func<T1, T2, TResult>), null));
        public void Inject<T1, T2, T3>(out Action<T1, T2, T3> factory) => factory = FactoryDelegates.ForAction<T1, T2, T3>(Plain(typeof(Action<T1, T2, T3>), null));
        public void Inject<T1, T2, T3, TResult>(out Func<T1, T2, T3, TResult> factory) => factory = FactoryDelegates.ForFunc<T1, T2, T3, TResult>(Plain(typeof(Func<T1, T2, T3, TResult>), null));
    }
}
