using System;
using System.Collections;
using System.Collections.Generic;
using DIecast.Scopes.Messages;

namespace DIecast.Scopes.Ownership
{
    /// <summary>預かった対象への操作。Unity のオブジェクトが無くても規則を試験できるよう、一覧の管理から分ける。</summary>
    internal interface IOwnedAccess<T>
    {
        bool IsAlive(T target);
        bool IsActive(T target);
        void SetActive(T target, bool active);
        void Destroy(T target);
    }

    /// <summary>
    /// 預かった対象の一覧と、表示・破棄の規則。
    /// SetActive は対象の OnEnable・OnDisable を同期で呼び、そこから Track・Untrack・表示の切り替え・破棄が再入しうる。
    /// 走査中は一覧を詰めず、外れた場所を空き（Target が null）にして、一番外側の走査が終わってから詰める。
    /// </summary>
    internal sealed class OwnedObjects<T, TAccess> : IReadOnlyList<T>
        where T : class
        where TAccess : struct, IOwnedAccess<T>
    {
        struct Entry
        {
            internal T Target;
            internal OwnedLifetime Lifetime;
            internal OwnedVisibility Visibility;
            internal bool InitiallyActive;
            // スコープが自分で生成した Mold の根。利用者の Track・Untrack で扱いを変えさせない。
            internal bool IsRoot;
        }

        readonly TAccess access;
        // 対象はスコープ自身の Mold 1つだけのことが多い。重複の検査は参照の比較だけの線形探索にして、生成のたびに集合を作らない。
        readonly List<Entry> entries = new();
        int holes;
        int iterating;
        bool visible;
        bool inUse;
        bool disposed;

        /// <summary>スコープ自身の Mold を預かる。最初の表示まで見せない。</summary>
        internal void TrackRoot(T root) => AddHidden(new Entry { Target = root, IsRoot = true });

        /// <summary>以前からの Track。表示中でも、その場で非 active にする（1.x の互換のために残す動作）。</summary>
        internal void TrackHidden(T target)
        {
            RequireUsable(target);
            if (IndexOf(target) < 0) AddHidden(new Entry { Target = target });
        }

        internal void Track(T target, OwnedLifetime lifetime, OwnedVisibility visibility)
        {
            RequireUsable(target);
            if (lifetime < OwnedLifetime.Scope || lifetime > OwnedLifetime.Usage) throw new ArgumentOutOfRangeException(nameof(lifetime));
            if (visibility < OwnedVisibility.Follow || visibility > OwnedVisibility.Manual) throw new ArgumentOutOfRangeException(nameof(visibility));
            int index = IndexOf(target);
            if (index >= 0)
            {
                Entry existing = entries[index];
                if (existing.IsRoot || (existing.Lifetime == lifetime && existing.Visibility == visibility)) return;
                throw new InvalidOperationException(SpelsMessage.Format(110, "The object is already tracked with a different policy ("
                    + existing.Lifetime + ", " + existing.Visibility + "). Call Untrack first to change it."));
            }
            if (lifetime == OwnedLifetime.Usage && !inUse)
                throw new InvalidOperationException(SpelsMessage.Format(109, "OwnedLifetime.Usage can only be used while the scope is in use. The use has not started, or has already ended."));

            var entry = new Entry { Target = target, Lifetime = lifetime, Visibility = visibility, InitiallyActive = access.IsActive(target) };
            // 表示を変える前に載せる。変えたときの OnEnable・OnDisable から同じ対象が預けられても、二重に載らない。
            entries.Add(entry);
            Apply(entry);
        }

        internal bool Untrack(T target)
        {
            int index = target == null ? -1 : IndexOf(target);
            if (index < 0 || entries[index].IsRoot) return false;
            Remove(index);
            return true;
        }

        /// <summary>使用の開始。ここから <see cref="EndUsage"/> まで、Usage の対象を預かれる。</summary>
        internal void BeginUsage() => inUse = true;

        internal void SetVisible(bool next)
        {
            visible = next;
            List<Exception> failures = null;
            // 途中で増えた対象は、預かった時点で今の表示に合わせてある。開始時の件数で止めれば、増え続けても終わる。
            int count = entries.Count;
            iterating++;
            try
            {
                for (int index = 0; index < count; index++)
                {
                    Entry entry = entries[index];
                    if (entry.Target == null) continue;
                    if (!access.IsAlive(entry.Target))
                    {
                        Remove(index);
                        continue;
                    }
                    try { Apply(entry); }
                    catch (Exception exception) { (failures ??= new()).Add(exception); }
                }
            }
            finally { EndIteration(); }
            if (failures != null) throw new AggregateException(failures);
        }

        /// <summary>使用の終わり。全体を隠してから、この使用だけの対象を破棄する。</summary>
        internal void EndUsage()
        {
            List<Exception> failures = null;
            try { SetVisible(false); }
            catch (Exception exception) { (failures ??= new()).Add(exception); }
            // 隠す間の OnDisable で預けられたものも、この使用のものとして破棄する。ここから先の Usage は受け付けない。
            inUse = false;
            DestroyAll(usageOnly: true, ref failures);
            if (failures != null) throw new AggregateException(failures);
        }

        internal void Dispose()
        {
            if (disposed) return;
            disposed = true;
            inUse = false;
            List<Exception> failures = null;
            DestroyAll(usageOnly: false, ref failures);
            if (failures != null) throw new AggregateException(failures);
        }

        void DestroyAll(bool usageOnly, ref List<Exception> failures)
        {
            int count = entries.Count;
            iterating++;
            try
            {
                for (int index = 0; index < count; index++)
                {
                    Entry entry = entries[index];
                    if (entry.Target == null || (usageOnly && entry.Lifetime != OwnedLifetime.Usage)) continue;
                    // 破棄に失敗しても一覧からは外す。残すと、次の使用が前の使用の対象を表示してしまう。
                    Remove(index);
                    try { if (access.IsAlive(entry.Target)) access.Destroy(entry.Target); }
                    catch (Exception exception) { (failures ??= new()).Add(exception); }
                }
            }
            finally { EndIteration(); }
        }

        void AddHidden(Entry entry)
        {
            entry.InitiallyActive = access.IsActive(entry.Target);
            entries.Add(entry);
            if (entry.InitiallyActive) access.SetActive(entry.Target, false);
        }

        // 表示は毎回 visible を読み直す。走査中に表示が切り替わったら、残りは最後の指示に従う。
        void Apply(Entry entry)
        {
            if (entry.Visibility == OwnedVisibility.Manual) return;
            bool active = visible && (entry.Visibility == OwnedVisibility.Follow || entry.InitiallyActive);
            if (access.IsActive(entry.Target) != active) access.SetActive(entry.Target, active);
        }

        void RequireUsable(T target)
        {
            if (disposed) throw new ObjectDisposedException(nameof(IOwnershipTracker));
            if (target == null || !access.IsAlive(target)) throw new ArgumentNullException(nameof(target));
        }

        int IndexOf(T target)
        {
            for (int index = 0; index < entries.Count; index++)
            {
                if (ReferenceEquals(entries[index].Target, target)) return index;
            }
            return -1;
        }

        void Remove(int index)
        {
            if (iterating == 0)
            {
                entries.RemoveAt(index);
                return;
            }
            entries[index] = default;
            holes++;
        }

        void EndIteration()
        {
            if (--iterating != 0 || holes == 0) return;
            entries.RemoveAll(static entry => entry.Target == null);
            holes = 0;
        }

        // 以前からの読み取り専用の窓（ChildObjects）。並走する別の一覧を持たず、空きを飛ばして見せる。
        public int Count => entries.Count - holes;

        public T this[int index]
        {
            get
            {
                if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
                if (holes == 0) return entries[index].Target;
                for (int position = 0; ; position++)
                {
                    if (entries[position].Target != null && index-- == 0) return entries[position].Target;
                }
            }
        }

        public IEnumerator<T> GetEnumerator()
        {
            for (int index = 0; index < entries.Count; index++)
            {
                if (entries[index].Target != null) yield return entries[index].Target;
            }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
