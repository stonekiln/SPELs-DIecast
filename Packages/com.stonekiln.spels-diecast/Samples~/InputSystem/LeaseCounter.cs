using System;
using System.Collections.Generic;

namespace DIecast.Samples.InputSample
{
    /// <summary>
    /// 名前ごとの参照カウント。0→1 で onFirst、1→0 で onLast を呼ぶ。
    /// Input System の Enable/Disable は数えられず、片方が Disable すると全員分が止まる（実験 E1）ので、
    /// 貸出の数はここで持つ。Unity に依存しないので、.NET 単体でも試験できる。
    /// </summary>
    public sealed class LeaseCounter
    {
        readonly Dictionary<string, int> counts = new();

        public int CountOf(string key) => counts.TryGetValue(key, out int count) ? count : 0;

        public IDisposable Acquire(string key, Action onFirst, Action onLast)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            int count = CountOf(key) + 1;
            counts[key] = count;
            if (count == 1) onFirst?.Invoke();
            return new Lease(this, key, onLast);
        }

        void Release(string key, Action onLast)
        {
            int count = CountOf(key) - 1;
            if (count > 0)
            {
                counts[key] = count;
                return;
            }
            counts.Remove(key);
            onLast?.Invoke();
        }

        sealed class Lease : IDisposable
        {
            LeaseCounter owner;
            readonly string key;
            readonly Action onLast;

            public Lease(LeaseCounter owner, string key, Action onLast)
            {
                this.owner = owner;
                this.key = key;
                this.onLast = onLast;
            }

            // 二重に返しても数が狂わないよう、返却は冪等にする。
            public void Dispose()
            {
                LeaseCounter current = owner;
                if (current == null) return;
                owner = null;
                current.Release(key, onLast);
            }
        }
    }
}
