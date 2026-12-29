using System;
using System.Collections.Generic;
using System.Threading;

namespace DIecast.Lifetimes
{
    /// <summary>個体の寿命と分け、一回の使用に登録された処理を終了する。</summary>
    /// <remarks>
    /// 使用ごとに新しく作り、使い回さない。終了後に残った古い参照の AddTo や Token が、次の使用につながるのを防ぐため。
    /// 登録の一覧と Token の元は、使われたときに初めて作る（多くの使用は、どちらも使わずに終わる）。
    /// </remarks>
    public sealed class UsageLifetime : IDisposable
    {
        readonly object gate = new();
        List<IDisposable> resources;
        CancellationTokenSource cancellation;
        // 終了後は CancellationTokenSource.Token が例外になるので、取り出した Token を持っておく。
        CancellationToken token;
        bool ended;
        bool canceled;

        /// <summary>この使用が終わると取り消される Token。同じ使用の間は常に同じもので、終わった後に初めて取ると取り消し済みになる。</summary>
        public CancellationToken Token
        {
            get
            {
                lock (gate)
                {
                    if (cancellation != null) return token;
                    if (canceled) return new CancellationToken(canceled: true);
                    cancellation = new CancellationTokenSource();
                    return token = cancellation.Token;
                }
            }
        }

        public bool IsDisposed { get { lock (gate) return ended; } }

        internal void Add(IDisposable resource)
        {
            if (resource == null) throw new ArgumentNullException(nameof(resource));
            lock (gate)
            {
                if (!ended)
                {
                    (resources ??= new()).Add(resource);
                    return;
                }
            }
            // 終了した使用への登録は、持ち続けずにその場で終了する。
            resource.Dispose();
        }

        [Obsolete("Do not call Dispose on a UsageLifetime. To end a use, publish EndRequest on LifecycleEventHub.End; end one that you created yourself with a using statement. Dispose becomes an explicit IDisposable implementation in 2.0.0.")]
        public void Dispose()
        {
            List<IDisposable> pending;
            lock (gate)
            {
                if (ended) return;
                ended = true;
                pending = resources;
                resources = null;
            }
            List<Exception> failures = null;
            // 一つの後始末の失敗で、ほかの購読を生かしたままにしない。
            if (pending != null)
            {
                foreach (IDisposable resource in pending)
                {
                    try { resource.Dispose(); }
                    catch (Exception exception) { (failures ??= new()).Add(exception); }
                }
            }
            CancellationTokenSource source;
            lock (gate)
            {
                // 後始末の中で初めて取られた Token も取り消すので、ここまで待ってから締め切る。
                canceled = true;
                source = cancellation;
            }
            if (source != null)
            {
                try { source.Cancel(); }
                catch (Exception exception) { (failures ??= new()).Add(exception); }
                finally { source.Dispose(); }
            }
            if (failures != null) throw new AggregateException(failures);
        }
    }

    public static class UsageLifetimeExtensions
    {
        public static T AddTo<T>(this T resource, UsageLifetime lifetime) where T : IDisposable
        {
            if (lifetime == null) throw new ArgumentNullException(nameof(lifetime));
            lifetime.Add(resource);
            return resource;
        }
    }
}
