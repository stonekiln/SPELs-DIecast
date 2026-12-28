using DIecast.Scopes;
using System;
using UnityEngine;
using VContainer;

namespace DIecast.Testing
{
    /// <summary><see cref="MoldTestHost"/> が生成した個体。</summary>
    public sealed class SpawnedMold
    {
        readonly LifetimeObject scope;

        internal SpawnedMold(LifetimeObject scope)
        {
            this.scope = scope;
            GameObject = scope.Model;
        }

        /// <summary>生成した Mold のルート。終わって破棄された後は、Unity の null になる。</summary>
        public GameObject GameObject { get; }
        /// <summary>使用中か。</summary>
        public bool IsActive => scope && scope.IsInitialized;

        /// <summary>個体のスコープに登録されたサービスや部品を取り出す。</summary>
        public T Resolve<T>()
            => scope && scope.Container != null ? scope.Container.Resolve<T>() : throw new ObjectDisposedException(nameof(SpawnedMold));

        /// <summary>使用を終える（Mold の中で End を発行したのと同じ）。個体は破棄される。</summary>
        public void End()
        {
            if (scope) scope.EndByFactory();
        }
    }
}
