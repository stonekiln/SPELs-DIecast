using DIecast.Events;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace DIecast.Samples.Shooting
{
    /// <summary>時間を進める。弾は Update を持たず、このイベントだけで動く。</summary>
    public record TickEvent(float DeltaTime) : EventObject;

    /// <summary>弾が目標の高さに届いた。</summary>
    public record HitEvent : EventObject;

    /// <summary>結果のポップアップを置く場所。シーンのオブジェクトなので、Mold には入れず、生成の引数で渡す。</summary>
    public sealed record PopupLayer(Transform Root);

    /// <summary>砲台のスコープに、弾と共有するイベントを登録する。</summary>
    public class ShootingEventInstaller : IInstaller
    {
        public void Install(IContainerBuilder builder)
        {
            builder.RegisterEvent<TickEvent>();
            builder.RegisterEvent<HitEvent>();
        }
    }
}
