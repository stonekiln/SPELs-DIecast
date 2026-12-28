using System;
using System.Collections.Generic;
using DIecast.Scopes.Ownership;
using UnityEngine;

namespace DIecast.Scopes
{
    /// <summary>Transformの親変更後も、生成元が表示と破棄を担当する対象。</summary>
    [Obsolete("Inject IOwnershipTracker instead. LifetimeOwnership becomes internal in 2.0.0.")]
    public sealed class LifetimeOwnership : IOwnershipTracker, IDisposable
    {
        // GameObject の生存は Unity の == で見る。破棄済みでも C# の参照は null にならない。
        readonly struct UnityAccess : IOwnedAccess<GameObject>
        {
            public bool IsAlive(GameObject target) => target;
            public bool IsActive(GameObject target) => target.activeSelf;
            public void SetActive(GameObject target, bool active) => target.SetActive(active);
            public void Destroy(GameObject target) => UnityEngine.Object.Destroy(target);
        }

        readonly OwnedObjects<GameObject, UnityAccess> owned = new();

        // 中身に追随する読み取り専用の窓。呼び出しごとには作らない。
        public IReadOnlyList<GameObject> Objects => owned;

        /// <summary>対象をその場で非 active にして預ける。表示中に預けても、次の表示まで見えない。</summary>
        public void Track(GameObject ownedObject) => owned.TrackHidden(ownedObject);

        void IOwnershipTracker.Track(GameObject target, OwnedLifetime lifetime, OwnedVisibility visibility) => owned.Track(target, lifetime, visibility);

        public bool Untrack(GameObject target) => owned.Untrack(target);

        internal void TrackRoot(GameObject root) => owned.TrackRoot(root);
        internal void BeginUsage() => owned.BeginUsage();
        internal void SetVisible(bool visible) => owned.SetVisible(visible);
        internal void EndUsage() => owned.EndUsage();

        public void Dispose() => owned.Dispose();
    }
}
