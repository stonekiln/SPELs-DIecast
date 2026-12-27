using DIecast.Prefabs;
using DIecast.Scopes;

namespace DIecast.Tests.Fixtures.Recipes
{
    // Mold のスコープ型。MoldMetadata の Scope Type に選ぶ。
    [MoldArgument(typeof(ShotOrder))]
    public class ShotLifetime : LifetimeObject
    {
        protected override void Install(ContainerInstaller installer) { }

        protected override void Register(ComponentRegister register) => register.ComponentInChild<Shot>();
    }
}
