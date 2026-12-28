#pragma warning disable 0618 // LifetimePool と LifetimePoolStorage は 2.0.0 で internal にする予告つき。内部と契約の試験では使う。
using DIecast.Lifetimes;
using DIecast.Lifetimes.Pooling;
using System;
using VContainer;
using DIecast.Scopes.Messages;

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
        readonly LifetimePool pool;
        readonly Func<LifetimeArguments> emptyArguments;

        /// <summary>型引数と同じシグネチャの生成処理。待機個体があれば再利用し、空なら新しく作る。</summary>
        public TDelegate Spawn { get; }
        /// <summary>貸し出し中の個体の数。親の Lifetime が終わってプールが閉じた後は 0。</summary>
        public int ActiveCount => pool is null ? 0 : pool.ActiveCount;
        /// <summary>待機している個体の数。プールが閉じた後は 0。</summary>
        public int IdleCount => pool is null ? 0 : pool.InactiveCount;

        internal PooledFactory(TDelegate spawn, LifetimePool pool = null, Func<LifetimeArguments> emptyArguments = null)
        {
            Spawn = spawn ?? throw new ArgumentNullException(nameof(spawn));
            this.pool = pool;
            this.emptyArguments = emptyArguments;
        }

        /// <summary>
        /// 呼んだ時点で貸し出し中の個体の使用を、まとめて終える（個体はプールへ戻る）。終える途中で新しく貸し出した個体は対象にしない。
        /// 親の Lifetime が終了中のときは、親の終了に任せて何もしない。
        /// </summary>
        public void EndAll() => pool?.EndRented();

        /// <summary>
        /// 貸し出し中と待機の合計が <paramref name="count"/> になるまで、待機個体を先に作る。作るのはコンテナの構築までで、
        /// Injection・Subscribe・表示と Mold の Awake は、最初に使うときに行う。引数の値はまだ無いので、構築時の [Inject] には既定値が渡る。
        /// 親の使用開始（Subscribe など）の後に呼ぶ。<paramref name="count"/> は保持数（maxRetained）以下にする。
        /// </summary>
        public void Prewarm(int count)
        {
            if (pool is null) throw new InvalidOperationException(SpelsMessage.Format(14, "Cannot prewarm because this factory has no pool."));
            pool.Prewarm(count, emptyArguments());
        }
    }

    /// <summary>引数の型ごとに、型付きのデリゲートを作る。リフレクションを使わず、IL2CPP でも安全に生成できる。</summary>
    internal static class FactoryDelegates
    {
        // 引数の入れ物は束縛時に1つ作って使い回す（SharedArguments）。呼び出しごとの辞書と入れ物の割当を省く。
        // 貸出・返却はラムダ自身が行う（try/finally で必ず返す）。貸出先を内側で呼ぶメソッドを挟むと、登録・使用開始までの呼び出しの段が増える。
        // Func の結果の Resolve は、入れ物を返したあとに行う（Resolve が同じ Factory を再び呼んでも、共有の入れ物を使える）。
        internal static Action ForAction(Func<LifetimeArguments, IObjectResolver> acquire)
        {
            SharedArguments shared = new();
            return () =>
            {
                LifetimeArguments arguments = shared.Borrow();
                try { acquire(arguments); }
                finally { shared.Return(arguments); }
            };
        }
        internal static Func<TResult> ForFunc<TResult>(Func<LifetimeArguments, IObjectResolver> acquire)
        {
            SharedArguments shared = new();
            return () =>
            {
                LifetimeArguments arguments = shared.Borrow();
                IObjectResolver container;
                try { container = acquire(arguments); }
                finally { shared.Return(arguments); }
                return FactoryResult.Resolve<TResult>(container);
            };
        }
        internal static Action<T1> ForAction<T1>(Func<LifetimeArguments, IObjectResolver> acquire)
        {
            SharedArguments<T1> shared = new();
            return argument1 =>
            {
                LifetimeArguments arguments = shared.Borrow(argument1);
                try { acquire(arguments); }
                finally { shared.Return(arguments); }
            };
        }
        internal static Func<T1, TResult> ForFunc<T1, TResult>(Func<LifetimeArguments, IObjectResolver> acquire)
        {
            SharedArguments<T1> shared = new();
            return argument1 =>
            {
                LifetimeArguments arguments = shared.Borrow(argument1);
                IObjectResolver container;
                try { container = acquire(arguments); }
                finally { shared.Return(arguments); }
                return FactoryResult.Resolve<TResult>(container);
            };
        }
        internal static Action<T1, T2> ForAction<T1, T2>(Func<LifetimeArguments, IObjectResolver> acquire)
        {
            SharedArguments<T1, T2> shared = new();
            return (argument1, argument2) =>
            {
                LifetimeArguments arguments = shared.Borrow(argument1, argument2);
                try { acquire(arguments); }
                finally { shared.Return(arguments); }
            };
        }
        internal static Func<T1, T2, TResult> ForFunc<T1, T2, TResult>(Func<LifetimeArguments, IObjectResolver> acquire)
        {
            SharedArguments<T1, T2> shared = new();
            return (argument1, argument2) =>
            {
                LifetimeArguments arguments = shared.Borrow(argument1, argument2);
                IObjectResolver container;
                try { container = acquire(arguments); }
                finally { shared.Return(arguments); }
                return FactoryResult.Resolve<TResult>(container);
            };
        }
        internal static Action<T1, T2, T3> ForAction<T1, T2, T3>(Func<LifetimeArguments, IObjectResolver> acquire)
        {
            SharedArguments<T1, T2, T3> shared = new();
            return (argument1, argument2, argument3) =>
            {
                LifetimeArguments arguments = shared.Borrow(argument1, argument2, argument3);
                try { acquire(arguments); }
                finally { shared.Return(arguments); }
            };
        }
        internal static Func<T1, T2, T3, TResult> ForFunc<T1, T2, T3, TResult>(Func<LifetimeArguments, IObjectResolver> acquire)
        {
            SharedArguments<T1, T2, T3> shared = new();
            return (argument1, argument2, argument3) =>
            {
                LifetimeArguments arguments = shared.Borrow(argument1, argument2, argument3);
                IObjectResolver container;
                try { container = acquire(arguments); }
                finally { shared.Return(arguments); }
                return FactoryResult.Resolve<TResult>(container);
            };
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
