using System;
using System.Collections.Generic;
using System.Threading;

namespace DIecast.Lifetimes
{
    /// <summary>個体の寿命と分け、一回の使用に登録された処理を終了する。</summary>
    public sealed class UsageLifetime : IDisposable
    {
        readonly object gate = new();
        // Dispose がリストを引き取った後は null。以後の登録はその場で終了する。
        List<IDisposable> resources = new();
        readonly CancellationTokenSource cancellation = new();
        readonly CancellationToken token;

        public CancellationToken Token => token;
        public bool IsDisposed { get { lock (gate) return resources == null; } }

        public UsageLifetime() => token = cancellation.Token;

        internal void Add(IDisposable resource)
        {
            if (resource == null) throw new ArgumentNullException(nameof(resource));
            lock (gate)
            {
                if (resources != null)
                {
                    resources.Add(resource);
                    return;
                }
            }
            resource.Dispose();
        }

        public void Dispose()
        {
            List<IDisposable> pending;
            lock (gate)
            {
                pending = resources;
                if (pending == null) return;
                resources = null;
            }
            List<Exception> failures = null;
            // 一つの後始末の失敗で、ほかの購読を生かしたままにしない。
            foreach (IDisposable resource in pending)
            {
                try { resource.Dispose(); }
                catch (Exception exception) { (failures ??= new()).Add(exception); }
            }
            try { cancellation.Cancel(); }
            catch (Exception exception) { (failures ??= new()).Add(exception); }
            finally { cancellation.Dispose(); }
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
