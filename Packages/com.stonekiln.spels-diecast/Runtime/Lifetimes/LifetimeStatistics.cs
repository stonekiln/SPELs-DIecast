using System;
using System.Collections.Generic;
using System.Diagnostics;
using DIecast.Lifetimes.Lifecycle;
using DIecast.Lifetimes.Pooling;
using DIecast.Scopes;
using UnityEngine;

namespace DIecast.Lifetimes
{
    /// <summary>
    /// 実行中のスコープとプールの数を読む窓口。Editor と Development Build だけで数える。
    /// リリースビルドでも型は残る（呼び出し側に条件付きコンパイルを書かせない）が、記録の呼び出しは消え、値は常に 0・空になる。
    /// </summary>
    public static partial class LifetimeStatistics
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>この実行環境で数えているか。</summary>
        public static bool IsAvailable => true;
#else
        /// <summary>この実行環境で数えているか。</summary>
        public static bool IsAvailable => false;
#endif

        static LifetimeCounters counters;

        /// <summary>Play の開始からの累計。区間の値は、前後の差で求める。</summary>
        public static LifetimeCounters Counters => counters;

        // 記録の入口。条件が外れると、呼び出しと引数の評価ごとコンパイルから消えるので、リリースビルドに分岐も残らない。
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
        internal static void RecordCreated() => counters.Created++;
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
        internal static void RecordDestroyed() => counters.Destroyed++;
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
        internal static void RecordStarted() => counters.Started++;
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
        internal static void RecordEnded() => counters.Ended++;
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
        internal static void RecordRent(bool isHit)
        {
            if (isHit) counters.PoolHits++;
            else counters.PoolMisses++;
        }

        // Domain Reload を切った Editor では、static の値が前の Play から残る。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => counters = default;

        /// <summary>
        /// 今あるスコープとプールを書き出す。親が必ず子より先に並ぶ。
        /// シーン全体を探すので、毎フレームではなく、表示やテストで必要なときに呼ぶ。リストは呼び出し側が使い回せる。
        /// </summary>
        public static void Capture(List<ScopeSnapshot> scopes, List<PoolSnapshot> pools = null)
        {
            if (scopes == null) throw new ArgumentNullException(nameof(scopes));
            scopes.Clear();
            pools?.Clear();
            if (!IsAvailable) return;

            var parents = new Dictionary<LifetimeObject, List<LifetimeObject>>();
            var pending = new Stack<(LifetimeObject Scope, int ParentIndex)>();
            foreach (LifetimeObject scope in UnityEngine.Object.FindObjectsByType<LifetimeObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (scope.Container == null) continue;
                var parent = scope.Parent as LifetimeObject;
                if (!parent)
                {
                    pending.Push((scope, -1));
                    continue;
                }
                if (!parents.TryGetValue(parent, out List<LifetimeObject> children)) parents.Add(parent, children = new());
                children.Add(scope);
            }
            while (pending.Count != 0)
            {
                (LifetimeObject scope, int parentIndex) = pending.Pop();
                int index = scopes.Count;
                scopes.Add(scope.CaptureSnapshot(parentIndex));
                if (pools != null) scope.CapturePools(index, pools);
                if (!parents.TryGetValue(scope, out List<LifetimeObject> children)) continue;
                foreach (LifetimeObject child in children) pending.Push((child, index));
            }
        }
    }

    /// <summary>スコープと使用の累計。</summary>
    public struct LifetimeCounters
    {
        /// <summary>構築したスコープの数（シーンの Root と、置いた Mold を含む）。</summary>
        public int Created { get; internal set; }
        /// <summary>破棄したスコープの数。</summary>
        public int Destroyed { get; internal set; }
        /// <summary>使用を開始した回数。プールからの再利用も1回と数える。途中で失敗した開始も含む。</summary>
        public int Started { get; internal set; }
        /// <summary>使用を終えた回数（返却と破棄の両方）。</summary>
        public int Ended { get; internal set; }
        /// <summary>待機中の個体を使えた貸出の数。</summary>
        public int PoolHits { get; internal set; }
        /// <summary>待機中の個体が無く、新しく作った貸出の数。</summary>
        public int PoolMisses { get; internal set; }

        /// <summary>今あるスコープの数。</summary>
        public int Alive => Created - Destroyed;
        /// <summary>今使用中のスコープの数。</summary>
        public int InUse => Started - Ended;
    }

    /// <summary>ある時点のスコープ1つ。</summary>
    public readonly struct ScopeSnapshot
    {
        /// <summary>同じ書き出しの中での親の番号。親がなければ -1。</summary>
        public int ParentIndex { get; }
        /// <summary>スコープ型。</summary>
        public Type ScopeType { get; }
        /// <summary>Mold の GameObject の名前。シーンの Root では空。</summary>
        public string MoldName { get; }
        /// <summary>使用の状態。</summary>
        public LifecycleState State { get; }
        /// <summary>スコープの GameObject。</summary>
        public GameObject GameObject { get; }

        internal ScopeSnapshot(int parentIndex, Type scopeType, string moldName, LifecycleState state, GameObject gameObject)
        {
            ParentIndex = parentIndex;
            ScopeType = scopeType;
            MoldName = moldName;
            State = state;
            GameObject = gameObject;
        }
    }

    /// <summary>ある時点のプール1つ（PooledFactory のフィールド1つにつき1つ）。</summary>
    public readonly struct PoolSnapshot
    {
        /// <summary>プールを持つスコープの番号。</summary>
        public int ScopeIndex { get; }
        /// <summary>生成する Mold の名前。</summary>
        public string MoldName { get; }
        /// <summary>貸出中の数。</summary>
        public int Active { get; }
        /// <summary>待機中の数。</summary>
        public int Idle { get; }
        /// <summary>待機させておく上限（maxRetained）。</summary>
        public int MaxRetained { get; }

        /// <summary>待機中の個体を使えた貸出の累計。</summary>
        public int Hits { get; }
        /// <summary>待機中の個体が無く、新しく作った貸出の累計。</summary>
        public int Misses { get; }
        /// <summary>返却されたが、待機の上限を超えたため破棄した個体の累計。増え続けるなら、maxRetained が足りていない。</summary>
        public int Discarded { get; }

        internal PoolSnapshot(int scopeIndex, string moldName, int active, int idle, int maxRetained, int hits, int misses, int discarded)
        {
            ScopeIndex = scopeIndex;
            MoldName = moldName;
            Active = active;
            Idle = idle;
            MaxRetained = maxRetained;
            Hits = hits;
            Misses = misses;
            Discarded = discarded;
        }
    }
}
