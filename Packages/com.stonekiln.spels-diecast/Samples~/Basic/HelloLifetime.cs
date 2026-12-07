using DIecast.Scopes;

namespace DIecast.Samples.Basic
{
    /// <summary>Hello Mold のスコープ型。Prefab のルートの MoldMetadata で選ぶ。インストーラとスコープ内の Component を登録する。</summary>
    public class HelloLifetime : LifetimeObject
    {
        protected override void Install(ContainerInstaller installer)
        {
            installer.Install<HelloEventInstaller>();
        }

        protected override void Register(ComponentRegister register)
        {
            register.ComponentInChild<HelloGreeter>();
        }
    }
}
