using DIecast.Lifetimes;
using DIecast.Lifetimes.Pooling;
using System;
using VContainer;

namespace DIecast.Prefabs
{
    /// <summary>
    /// 呼び出しのたびに Mold から個体を生成する。個体は使用終了で破棄される。
    /// 型引数は <see cref="Action"/> か <see cref="Func{TResult}"/> の系列（引数0〜3個）で、結果の有無と引数の型を表す。
    /// </summary>
    public sealed class Factory<TDelegate> : IMoldFactory where TDelegate : Delegate
    {
        /// <summary>型引数と同じシグネチャの生成処理。<c>factory.Spawn(argument)</c> と呼べる。</summary>
        public TDelegate Spawn { get; }
        internal Factory(TDelegate spawn) => Spawn = spawn ?? throw new ArgumentNullException(nameof(spawn));
    }

    /// <summary>
    /// プールした個体を再利用して生成する。使用終了では個体が自分でプールへ戻るので、呼び出し側が返却する必要はない。
    /// 戻った個体の参照は、再び貸し出されるまで使わない。型引数は <see cref="Factory{TDelegate}"/> と同じ。
    /// </summary>
    public sealed class PooledFactory<TDelegate> : IMoldFactory where TDelegate : Delegate
    {
        /// <summary>型引数と同じシグネチャの生成処理。待機個体があれば再利用し、空なら新しく作る。</summary>
        public TDelegate Spawn { get; }
        internal PooledFactory(TDelegate spawn) => Spawn = spawn ?? throw new ArgumentNullException(nameof(spawn));
    }

    /// <summary>引数の型ごとに、型付きのデリゲートを作る。リフレクションを使わず、IL2CPP でも安全に生成できる。</summary>
    internal static class FactoryDelegates
    {
        // 引数の入れ物は束縛時に1つ作って使い回す（SharedArguments）。呼び出しごとの辞書と入れ物の割当を省く。
        internal static Action ForAction(Func<LifetimeArguments, IObjectResolver> acquire)
        {
            SharedArguments shared = new();
            return () => shared.Acquire(acquire);
        }
        internal static Func<TResult> ForFunc<TResult>(Func<LifetimeArguments, IObjectResolver> acquire)
        {
            SharedArguments shared = new();
            return () => FactoryResult.Resolve<TResult>(shared.Acquire(acquire));
        }
        internal static Action<T1> ForAction<T1>(Func<LifetimeArguments, IObjectResolver> acquire)
        {
            SharedArguments<T1> shared = new();
            return argument1 => shared.Acquire(acquire, argument1);
        }
        internal static Func<T1, TResult> ForFunc<T1, TResult>(Func<LifetimeArguments, IObjectResolver> acquire)
        {
            SharedArguments<T1> shared = new();
            return argument1 => FactoryResult.Resolve<TResult>(shared.Acquire(acquire, argument1));
        }
        internal static Action<T1, T2> ForAction<T1, T2>(Func<LifetimeArguments, IObjectResolver> acquire)
        {
            SharedArguments<T1, T2> shared = new();
            return (argument1, argument2) => shared.Acquire(acquire, argument1, argument2);
        }
        internal static Func<T1, T2, TResult> ForFunc<T1, T2, TResult>(Func<LifetimeArguments, IObjectResolver> acquire)
        {
            SharedArguments<T1, T2> shared = new();
            return (argument1, argument2) => FactoryResult.Resolve<TResult>(shared.Acquire(acquire, argument1, argument2));
        }
        internal static Action<T1, T2, T3> ForAction<T1, T2, T3>(Func<LifetimeArguments, IObjectResolver> acquire)
        {
            SharedArguments<T1, T2, T3> shared = new();
            return (argument1, argument2, argument3) => shared.Acquire(acquire, argument1, argument2, argument3);
        }
        internal static Func<T1, T2, T3, TResult> ForFunc<T1, T2, T3, TResult>(Func<LifetimeArguments, IObjectResolver> acquire)
        {
            SharedArguments<T1, T2, T3> shared = new();
            return (argument1, argument2, argument3) => FactoryResult.Resolve<TResult>(shared.Acquire(acquire, argument1, argument2, argument3));
        }
    }

    internal static class FactoryResult
    {
        internal static TResult Resolve<TResult>(IObjectResolver container)
        {
            try { return container.Resolve<TResult>(); }
            catch
            {
                container.Resolve<LifecycleEventHub>().Destroy.OnNext(new());
                throw;
            }
        }
    }
}
