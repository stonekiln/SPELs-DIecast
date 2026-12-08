using DIecast.Lifetimes;
using DIecast.Lifetimes.Pooling;
using System;
using VContainer;
namespace DIecast.Prefabs.Spawning
{
    /// <summary>
    /// Factory の取得口の共通部分。素のデリゲートで受け取る形だけをここに置く。
    /// Factory 型で受け取る形は、プールの有無を型で分けるため、派生側にだけ置く。
    /// </summary>
    public abstract class SpawnerInjectorBase
    {
        internal readonly Func<Type, string, Func<LifetimeArguments, IObjectResolver>> Bind;
        internal SpawnerInjectorBase(Func<Type, string, Func<LifetimeArguments, IObjectResolver>> bind) => Bind = bind;

        public void Inject(out Action factory) => factory = FactoryDelegates.ForAction(Bind(typeof(Action), null));
        public void Inject<TResult>(out Func<TResult> factory) => factory = FactoryDelegates.ForFunc<TResult>(Bind(typeof(Func<TResult>), null));
        public void Inject<T1>(out Action<T1> factory) => factory = FactoryDelegates.ForAction<T1>(Bind(typeof(Action<T1>), null));
        public void Inject<T1, TResult>(out Func<T1, TResult> factory) => factory = FactoryDelegates.ForFunc<T1, TResult>(Bind(typeof(Func<T1, TResult>), null));
        public void Inject<T1, T2>(out Action<T1, T2> factory) => factory = FactoryDelegates.ForAction<T1, T2>(Bind(typeof(Action<T1, T2>), null));
        public void Inject<T1, T2, TResult>(out Func<T1, T2, TResult> factory) => factory = FactoryDelegates.ForFunc<T1, T2, TResult>(Bind(typeof(Func<T1, T2, TResult>), null));
        public void Inject<T1, T2, T3>(out Action<T1, T2, T3> factory) => factory = FactoryDelegates.ForAction<T1, T2, T3>(Bind(typeof(Action<T1, T2, T3>), null));
        public void Inject<T1, T2, T3, TResult>(out Func<T1, T2, T3, TResult> factory) => factory = FactoryDelegates.ForFunc<T1, T2, T3, TResult>(Bind(typeof(Func<T1, T2, T3, TResult>), null));
    }

    /// <summary><c>Register()</c> が返す。生成のたびに個体を作る <see cref="Factory{TDelegate}"/> だけを受け取る。</summary>
    public sealed class SpawnerInjector : SpawnerInjectorBase
    {
        internal SpawnerInjector(Func<Type, string, Func<LifetimeArguments, IObjectResolver>> bind) : base(bind) { }

        public void Inject(out Factory<Action> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForAction(Bind(typeof(Factory<Action>), fieldName)));
        public void Inject<TResult>(out Factory<Func<TResult>> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForFunc<TResult>(Bind(typeof(Factory<Func<TResult>>), fieldName)));
        public void Inject<T1>(out Factory<Action<T1>> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForAction<T1>(Bind(typeof(Factory<Action<T1>>), fieldName)));
        public void Inject<T1, TResult>(out Factory<Func<T1, TResult>> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForFunc<T1, TResult>(Bind(typeof(Factory<Func<T1, TResult>>), fieldName)));
        public void Inject<T1, T2>(out Factory<Action<T1, T2>> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForAction<T1, T2>(Bind(typeof(Factory<Action<T1, T2>>), fieldName)));
        public void Inject<T1, T2, TResult>(out Factory<Func<T1, T2, TResult>> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForFunc<T1, T2, TResult>(Bind(typeof(Factory<Func<T1, T2, TResult>>), fieldName)));
        public void Inject<T1, T2, T3>(out Factory<Action<T1, T2, T3>> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForAction<T1, T2, T3>(Bind(typeof(Factory<Action<T1, T2, T3>>), fieldName)));
        public void Inject<T1, T2, T3, TResult>(out Factory<Func<T1, T2, T3, TResult>> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForFunc<T1, T2, T3, TResult>(Bind(typeof(Factory<Func<T1, T2, T3, TResult>>), fieldName)));
    }

    /// <summary><c>RegisterPooled()</c> が返す。プールした個体を再利用する <see cref="PooledFactory{TDelegate}"/> だけを受け取る。</summary>
    public sealed class PooledSpawnerInjector : SpawnerInjectorBase
    {
        internal PooledSpawnerInjector(Func<Type, string, Func<LifetimeArguments, IObjectResolver>> bind) : base(bind) { }

        public void Inject(out PooledFactory<Action> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForAction(Bind(typeof(PooledFactory<Action>), fieldName)));
        public void Inject<TResult>(out PooledFactory<Func<TResult>> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForFunc<TResult>(Bind(typeof(PooledFactory<Func<TResult>>), fieldName)));
        public void Inject<T1>(out PooledFactory<Action<T1>> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForAction<T1>(Bind(typeof(PooledFactory<Action<T1>>), fieldName)));
        public void Inject<T1, TResult>(out PooledFactory<Func<T1, TResult>> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForFunc<T1, TResult>(Bind(typeof(PooledFactory<Func<T1, TResult>>), fieldName)));
        public void Inject<T1, T2>(out PooledFactory<Action<T1, T2>> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForAction<T1, T2>(Bind(typeof(PooledFactory<Action<T1, T2>>), fieldName)));
        public void Inject<T1, T2, TResult>(out PooledFactory<Func<T1, T2, TResult>> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForFunc<T1, T2, TResult>(Bind(typeof(PooledFactory<Func<T1, T2, TResult>>), fieldName)));
        public void Inject<T1, T2, T3>(out PooledFactory<Action<T1, T2, T3>> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForAction<T1, T2, T3>(Bind(typeof(PooledFactory<Action<T1, T2, T3>>), fieldName)));
        public void Inject<T1, T2, T3, TResult>(out PooledFactory<Func<T1, T2, T3, TResult>> factory, string fieldName = null)
            => factory = new(FactoryDelegates.ForFunc<T1, T2, T3, TResult>(Bind(typeof(PooledFactory<Func<T1, T2, T3, TResult>>), fieldName)));
    }
}
