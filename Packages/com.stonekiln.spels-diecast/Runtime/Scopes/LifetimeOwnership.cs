using System;
using System.Collections.Generic;
using UnityEngine;

namespace DIecast.Scopes
{
    /// <summary>Transformの親変更後も、生成元が表示と破棄を担当する対象。</summary>
    public sealed class LifetimeOwnership : IDisposable
    {
        readonly List<GameObject> objects = new();
        IReadOnlyList<GameObject> objectsView;
        bool disposed;
        // 読み取り専用の窓は1つで足りる（中身は objects に追随する）ので、呼び出しごとには作らない。
        public IReadOnlyList<GameObject> Objects => objectsView ??= objects.AsReadOnly();

        public void Track(GameObject ownedObject)
        {
            if (disposed) throw new ObjectDisposedException(nameof(LifetimeOwnership));
            if (!ownedObject) throw new ArgumentNullException(nameof(ownedObject));
            if (objects.Contains(ownedObject)) return;
            if (ownedObject.activeSelf) ownedObject.SetActive(false);
            objects.Add(ownedObject);
        }

        internal void SetVisible(bool visible)
        {
            foreach (GameObject ownedObject in objects)
            {
                if (ownedObject && ownedObject.activeSelf != visible) ownedObject.SetActive(visible);
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (GameObject ownedObject in objects)
            {
                if (ownedObject) UnityEngine.Object.Destroy(ownedObject);
            }
            objects.Clear();
        }
    }
}
