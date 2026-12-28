using DIecast.Prefabs;
using DIecast.Scopes;

namespace DIecast.Samples.Shooting
{
    /// <summary>砲台の Mold のスコープ型。弾は、この子のスコープになる。</summary>
    [MoldArgument(typeof(PopupLayer))]
    public class CannonLifetime : LifetimeObject
    {
        protected override void Install(ContainerInstaller installer)
        {
            installer.Install<ShootingEventInstaller>();
        }
    }
}
