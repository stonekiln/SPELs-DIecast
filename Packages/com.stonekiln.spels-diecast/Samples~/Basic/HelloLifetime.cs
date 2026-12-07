using DIecast.Prefabs;
using DIecast.Scopes;

namespace DIecast.Samples.Basic
{
    /// <summary>
    /// Hello Mold のスコープ型。Prefab のルートの MoldMetadata で選ぶ。インストーラとスコープ内の Component を登録する。
    /// 生成時に受け取る引数の型は <see cref="MoldArgumentAttribute"/> で宣言し、HelloSpawner の Factory の引数と一致させる。
    /// </summary>
    [MoldArgument(typeof(Greeting))]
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
