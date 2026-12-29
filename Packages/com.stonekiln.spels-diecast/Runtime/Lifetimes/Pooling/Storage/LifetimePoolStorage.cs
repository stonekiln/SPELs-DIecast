#pragma warning disable 0618 // LifetimePool と LifetimePoolStorage は 2.0.0 で internal にする予告つき。内部と契約の試験では使う。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine.Pool;
using DIecast.Scopes.Messages;

namespace DIecast.Lifetimes.Pooling.Storage
{
    /// <summary>Unityのプールを使用し、貸出中と待機中の両方の個体を所有する。</summary>
    [Obsolete("Use PooledFactory for Molds, or UnityEngine.Pool.ObjectPool<T> for other objects. LifetimePoolStorage becomes internal in 2.0.0.")]
    public sealed class LifetimePoolStorage<T> : IDisposable where T : class
    {
        readonly Func<LifetimeArguments, T> create;
        readonly Action<T, LifetimeArguments> begin;
        readonly Action<T> destroy;
        readonly Func<T, bool> isAlive;
        readonly Func<T, bool> needsDestroy;
        readonly HashSet<Entry> entries = new();
        readonly Dictionary<T, Entry> instances = new(IdentityComparer.Instance);
        readonly ObjectPool<Entry> pool;
        bool disposed;

        public int ActiveCount => entries.Count(entry => entry.Rented && Alive(entry.Instance));
        public int InactiveCount => entries.Count(entry => !entry.Rented && Alive(entry.Instance));
        public bool IsDisposed => disposed;

        // 貸出の内訳。maxRetained が足りているかを見るためのもので、Editor と Development Build だけで数える（それ以外では 0 のまま）。
        internal int HitCount { get; private set; }
        internal int MissCount { get; private set; }
        internal int DiscardCount { get; private set; }

        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
        void RecordRent(bool isHit)
        {
            LifetimeStatistics.RecordRent(isHit);
            if (isHit) HitCount++;
            else MissCount++;
        }

        // 上限を超えて返された個体は、Release の中で破棄され、一覧から外れている。
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
        void RecordDiscard(Entry returned)
        {
            if (!entries.Contains(returned)) DiscardCount++;
        }

        public LifetimePoolStorage(Func<LifetimeArguments, T> create, Action<T, LifetimeArguments> begin,
            Action<T> destroy, Func<T, bool> isAlive, int maxRetained = 64)
            : this(create, begin, destroy, isAlive, maxRetained, isAlive) { }

        // needsDestroy は、使い回せなくなった個体にも後始末の呼び出しが要るかを返す。
        internal LifetimePoolStorage(Func<LifetimeArguments, T> create, Action<T, LifetimeArguments> begin,
            Action<T> destroy, Func<T, bool> isAlive, int maxRetained, Func<T, bool> needsDestroy)
        {
            this.create = create ?? throw new ArgumentNullException(nameof(create));
            this.begin = begin ?? throw new ArgumentNullException(nameof(begin));
            this.destroy = destroy ?? throw new ArgumentNullException(nameof(destroy));
            this.isAlive = isAlive ?? throw new ArgumentNullException(nameof(isAlive));
            this.needsDestroy = needsDestroy ?? isAlive;
            if (maxRetained <= 0) throw new ArgumentOutOfRangeException(nameof(maxRetained));
            pool = new ObjectPool<Entry>(CreateEntry, null, null, DestroyEntry, true, 0, maxRetained);
        }

        public T Rent(LifetimeArguments arguments)
        {
            if (disposed) throw new ObjectDisposedException(nameof(LifetimePoolStorage<T>));
            if (arguments == null) throw new ArgumentNullException(nameof(arguments));
            Entry entry = pool.Get();
            entry.Rented = true;
            entry.Serial++;
            try
            {
                bool isHit = Alive(entry.Instance);
                RecordRent(isHit);
                if (!isHit)
                {
                    DestroyInstance(entry);
                    T instance = create(arguments) ?? throw new InvalidOperationException(SpelsMessage.Format(18, "The pool failed to create an instance."));
                    if (disposed)
                    {
                        destroy(instance);
                        throw new ObjectDisposedException(nameof(LifetimePoolStorage<T>));
                    }
                    entry.Instance = instance;
                    instances.Add(instance, entry);
                }
                begin(entry.Instance, arguments);
                if (disposed || !entry.Rented || !Alive(entry.Instance))
                    throw new InvalidOperationException(SpelsMessage.Format(19, "The instance ended while it was being started."));
                return entry.Instance;
            }
            catch (Exception failure)
            {
                // 開始中に自分で返却した個体を二重に返却しない。
                if (!disposed && entries.Contains(entry) && entry.Rented)
                {
                    try { DestroyInstance(entry); }
                    catch (Exception cleanup) { failure = new AggregateException(failure, cleanup); }
                    finally
                    {
                        entry.Rented = false;
                        pool.Release(entry);
                    }
                }
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
                throw;
            }
        }

        // 呼んだ時点で貸出中の個体だけに action を呼ぶ。action の中で返却・再貸出された個体は対象にしない。
        internal void ForEachRented(Action<T> action)
        {
            List<(Entry Entry, int Serial)> rented = entries.Where(entry => entry.Rented).Select(entry => (entry, entry.Serial)).ToList();
            List<Exception> failures = null;
            foreach ((Entry entry, int serial) in rented)
            {
                if (!entry.Rented || entry.Serial != serial || entry.Instance is null) continue;
                try { action(entry.Instance); }
                catch (Exception exception) { (failures ??= new()).Add(exception); }
            }
            if (failures != null) throw new AggregateException(failures);
        }

        // 貸出中と待機の合計が count になるまで、待機個体を作る。使用は開始しない。
        internal void Prewarm(int count, LifetimeArguments arguments)
        {
            if (disposed) throw new ObjectDisposedException(nameof(LifetimePoolStorage<T>));
            List<Entry> taken = new();
            try
            {
                while (ActiveCount + InactiveCount < count)
                {
                    Entry entry = pool.Get();
                    taken.Add(entry);
                    if (Alive(entry.Instance)) continue;
                    DestroyInstance(entry);
                    T instance = create(arguments) ?? throw new InvalidOperationException(SpelsMessage.Format(18, "The pool failed to create an instance."));
                    if (disposed || !Alive(instance))
                    {
                        destroy(instance);
                        throw new InvalidOperationException(SpelsMessage.Format(19, "The instance ended while it was being started."));
                    }
                    entry.Instance = instance;
                    instances.Add(instance, entry);
                }
            }
            finally
            {
                if (!disposed)
                {
                    foreach (Entry entry in taken) pool.Release(entry);
                }
            }
        }

        public bool Return(T instance)
        {
            if (disposed || instance is null || !instances.TryGetValue(instance, out Entry entry) || !entry.Rented)
                return false;
            entry.Rented = false;
            pool.Release(entry);
            RecordDiscard(entry);
            return true;
        }

        public void NotifyDestroyed(T instance)
        {
            if (instance is null || !instances.TryGetValue(instance, out Entry entry)) return;
            RemoveInstance(entry);
            if (entry.Rented)
            {
                entry.Rented = false;
                if (!disposed) pool.Release(entry);
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            List<Exception> failures = new();
            foreach (Entry entry in entries.ToArray())
            {
                try { DestroyInstance(entry); }
                catch (Exception exception) { failures.Add(exception); }
            }
            pool.Clear();
            entries.Clear();
            instances.Clear();
            if (failures.Count != 0) throw new AggregateException(failures);
        }

        bool Alive(T instance) => instance is not null && isAlive(instance);
        Entry CreateEntry()
        {
            Entry entry = new();
            entries.Add(entry);
            return entry;
        }
        void RemoveInstance(Entry entry)
        {
            if (entry.Instance is not null) instances.Remove(entry.Instance);
            entry.Instance = null;
        }
        void DestroyInstance(Entry entry)
        {
            T instance = entry.Instance;
            RemoveInstance(entry);
            if (instance is not null && needsDestroy(instance)) destroy(instance);
        }
        void DestroyEntry(Entry entry)
        {
            entries.Remove(entry);
            DestroyInstance(entry);
        }

        sealed class Entry { internal T Instance; internal bool Rented; internal int Serial; }
        sealed class IdentityComparer : IEqualityComparer<T>
        {
            internal static readonly IdentityComparer Instance = new();
            public bool Equals(T first, T second) => ReferenceEquals(first, second);
            public int GetHashCode(T instance) => RuntimeHelpers.GetHashCode(instance);
        }
    }
}
