using DIecast.Events;
using System;

namespace DIecast.Lifetimes
{
    /// <summary>
    /// 使用を終える要求。返却か破棄かは、個体の生成側の宣言で決まる。
    /// <see cref="DIecast.Prefabs.PooledFactory{TDelegate}"/> で生成した個体はプールへ返り、<see cref="DIecast.Prefabs.Factory{TDelegate}"/> で生成した個体と置いた Mold は破棄される。
    /// 個体は、自分がどちらで生成されたかを知らなくてよい。
    /// </summary>
    public record EndRequest : RequestEvent;
    /// <summary>プールへ返さず、必ず最終破棄する要求。</summary>
    public record DestroyRequest : RequestEvent;
    /// <summary>既存の型付きファクトリーと引数を閉じ込めた生成要求。</summary>
    public record SpawnRequest(Action Factory) : RequestEvent;

    [EventHub]
    public record LifecycleEventHub(
        EventPort<EndRequest> End,
        EventPort<DestroyRequest> Destroy,
        EventPort<SpawnRequest> Spawn);
}
