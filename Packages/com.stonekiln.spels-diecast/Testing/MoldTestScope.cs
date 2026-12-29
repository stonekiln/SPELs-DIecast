using DIecast.Scopes;
using UnityEngine;

namespace DIecast.Testing
{
    // MoldTestHost が作る親スコープ。部品を持たないので、何も自分では登録しない。
    [AddComponentMenu("")]
    internal sealed class MoldTestScope : LifetimeObject
    {
        protected override void Register(ComponentRegister register) { }
    }
}
