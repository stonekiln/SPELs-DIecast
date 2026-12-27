using DIecast.Lifetimes;
using DIecast.Scopes;
using UnityEngine;

namespace DIecast.Tests.Fixtures.Recipes
{
    // Mold の Prefab に付ける部品。注入では代入だけをする。
    public class Shot : MonoBehaviour, IInjectable
    {
        ShotOrder order;
        LifecycleEventHub lifecycle;

        public ShotOrder Order => order;

        public void Injection(InjectableResolver resolver) => resolver.Inject(out order, out lifecycle);

        // 使い終わったら End を要求する。PooledFactory の個体は、プールへ戻る。
        public void Finish() => lifecycle.End.OnNext(new());
    }
}
