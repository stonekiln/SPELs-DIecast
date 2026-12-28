using System;
using System.Collections.Generic;
using DIecast.Scopes.Messages;

namespace DIecast.Events
{
    /// <summary>
    /// Map の貸出の台帳。どの Map が有効であるべきかだけを計算し、Unity には依存しない。
    /// - 共有の貸出: Map ごとの参照カウント。1件でも残る間は有効。Input System の Enable/Disable は数えないので、数えるのはここ。
    /// - 排他の貸出: 有効にできるのは1つだけ。後から借りたものが有効になり、返すと前の排他の貸出に戻る。
    ///   排他の貸出が残る間は、それ以外の Map（共有で借りたものを含む）を一時停止する。一時停止は返却ではなく、参照カウントは保たれる。
    /// </summary>
    public sealed class InputLeaseTable
    {
        readonly Dictionary<string, int> shared = new();
        readonly List<string> exclusiveStack = new();

        /// <summary>貸出が増減したあとに呼ばれる。</summary>
        public event Action Changed;

        /// <summary>
        /// 有効であるべき Map の集合が変わりうるたびに増える。貸出の件数だけが変わったときは増えない。
        /// Changed は件数だけの変化でも従来どおり呼ぶので、集合が要る側が、この値を見て作り直しを省く。
        /// </summary>
        internal int ActiveVersion { get; private set; }

        public IDisposable Acquire(string mapName, bool exclusive = false)
        {
            if (string.IsNullOrEmpty(mapName)) throw new ArgumentException(SpelsMessage.Format(57, "The Map name is empty."), nameof(mapName));
            if (exclusive)
            {
                if (exclusiveStack.Count == 0 || exclusiveStack[exclusiveStack.Count - 1] != mapName) ActiveVersion++;
                exclusiveStack.Add(mapName);
            }
            else
            {
                bool isHeld = shared.TryGetValue(mapName, out int count);
                shared[mapName] = count + 1;
                // 排他の貸出がある間は、共有の増減は集合に出ない。排他が返るときに必ず増えるので、ここで数えなくてよい。
                if (!isHeld && exclusiveStack.Count == 0) ActiveVersion++;
            }
            Changed?.Invoke();
            return new Lease(this, mapName, exclusive);
        }

        public bool IsActive(string mapName)
        {
            if (exclusiveStack.Count > 0) return exclusiveStack[exclusiveStack.Count - 1] == mapName;
            return shared.ContainsKey(mapName);
        }

        /// <summary>いま有効であるべき Map 名。</summary>
        public IEnumerable<string> ActiveMaps()
        {
            if (exclusiveStack.Count > 0) return new[] { exclusiveStack[exclusiveStack.Count - 1] };
            return new List<string>(shared.Keys);
        }

        public int SharedCountOf(string mapName) => shared.TryGetValue(mapName, out int count) ? count : 0;
        public int ExclusiveCount => exclusiveStack.Count;

        void Release(string mapName, bool exclusive)
        {
            if (exclusive)
            {
                // 返す順は借りた順と一致するとは限らないので、いちばん新しい同名の貸出を1件外す。
                int index = exclusiveStack.LastIndexOf(mapName);
                bool isTop = index == exclusiveStack.Count - 1;
                if (index >= 0) exclusiveStack.RemoveAt(index);
                if (isTop && (exclusiveStack.Count == 0 || exclusiveStack[exclusiveStack.Count - 1] != mapName)) ActiveVersion++;
            }
            else if (shared.TryGetValue(mapName, out int count))
            {
                if (count > 1) shared[mapName] = count - 1;
                else
                {
                    shared.Remove(mapName);
                    if (exclusiveStack.Count == 0) ActiveVersion++;
                }
            }
            Changed?.Invoke();
        }

        sealed class Lease : IDisposable
        {
            InputLeaseTable owner;
            readonly string mapName;
            readonly bool exclusive;

            public Lease(InputLeaseTable owner, string mapName, bool exclusive)
            {
                this.owner = owner;
                this.mapName = mapName;
                this.exclusive = exclusive;
            }

            // 二重に返しても、別の貸出を巻き込まないよう冪等にする。
            public void Dispose()
            {
                InputLeaseTable current = owner;
                if (current == null) return;
                owner = null;
                current.Release(mapName, exclusive);
            }
        }
    }
}
