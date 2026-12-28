#pragma warning disable 0618 // LifetimePool と LifetimePoolStorage は 2.0.0 で internal にする予告つき。内部と契約の試験では使う。
using DIecast.Lifetimes.Pooling.Storage;
using DIecast.Lifetimes.Profiling;
using DIecast.Scopes;
using System;
using UnityEngine;
using VContainer;
using DIecast.Scopes.Messages;

namespace DIecast.Lifetimes.Pooling
{
    /// <summary>スポナーに自動付与され、同じ親スコープ・同じファクトリーの個体を保持する。</summary>
    [Obsolete("Use PooledFactory (ActiveCount, IdleCount, EndAll, Prewarm). LifetimePool becomes internal in 2.0.0.")]
    public sealed class LifetimePool : MonoBehaviour, IDisposable
    {
        LifetimePoolStorage<LifetimeObject> storage;
        LifetimeObject owner;
        string moldName;
        int maxRetained;
        bool disposed;
        public int ActiveCount => storage?.ActiveCount ?? 0;
        public int InactiveCount => storage?.InactiveCount ?? 0;

        internal void Configure(LifetimeObject owner, string moldName, Func<LifetimeArguments, LifetimeObject> create, int maxRetained)
        {
            if (storage != null || disposed) throw new InvalidOperationException(SpelsMessage.Format(17, "The pool has already been configured."));
            this.owner = owner ? owner : throw new ArgumentNullException(nameof(owner));
            this.moldName = moldName;
            this.maxRetained = maxRetained;
            storage = new LifetimePoolStorage<LifetimeObject>(create,
                (scope, arguments) => scope.BeginUse(arguments),
                scope => scope.DestroyForOwner(),
                scope => scope && scope.IsUsable, maxRetained,
                // 先に壊された個体は使い回せないが、コンテナや購読は残っているので、後始末は要る。
                scope => !scope.IsFinalized);
            owner.TrackPool(this);
        }

        // Spawn のマーカーはここにある（呼び出し側のラムダで包むと、登録・使用開始までの呼び出しの段が1つ増える）。
        internal IObjectResolver Rent(LifetimeArguments arguments)
        {
            using (LifetimeMarkers.Spawn.Auto())
            {
                if (disposed || !owner || !owner.AcceptsSpawning)
                    throw new InvalidOperationException(SpelsMessage.Format(14, "Cannot spawn because the owner Lifetime has already ended."));
                return storage.Rent(arguments).Container;
            }
        }

        internal void EndRented()
        {
            if (disposed || !owner || !owner.AcceptsSpawning) return;
            storage.ForEachRented(scope => scope.EndByFactory());
        }

        internal void Prewarm(int count, LifetimeArguments arguments)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (count > maxRetained)
                throw new ArgumentOutOfRangeException(nameof(count), SpelsMessage.Format(118, moldName + ": Prewarm cannot create more instances than the pool retains. Pass a count of " + maxRetained + " or less, or raise maxRetained."));
            if (disposed || !owner || !owner.AcceptsSpawning)
                throw new InvalidOperationException(SpelsMessage.Format(14, "Cannot spawn because the owner Lifetime has already ended."));
            storage.Prewarm(count, arguments);
        }

        internal PoolSnapshot CaptureSnapshot(int scopeIndex) => new(scopeIndex, moldName, ActiveCount, InactiveCount, maxRetained,
            storage?.HitCount ?? 0, storage?.MissCount ?? 0, storage?.DiscardCount ?? 0);

        internal bool Return(LifetimeObject scope) => !disposed && owner && owner.IsUsable && storage.Return(scope);

        internal void NotifyDestroyed(LifetimeObject scope) => storage?.NotifyDestroyed(scope);

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try { storage?.Dispose(); }
            finally { if (owner) owner.UntrackPool(this); }
        }

        void OnDestroy()
        {
            try { Dispose(); }
            catch (Exception exception) { Debug.LogException(exception); }
        }
    }
}
