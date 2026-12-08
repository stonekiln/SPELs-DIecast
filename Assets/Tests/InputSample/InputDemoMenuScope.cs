using DIecast.Scopes;

namespace DIecast.Tests.InputSample
{
    public sealed class InputDemoMenuScope : LifetimeObject
    {
        protected override void Install(ContainerInstaller installer) { }

        protected override void Register(ComponentRegister register)
        {
            // Factory<InputDemoMenu> の戻り値として解決できるようにする。
            register.ComponentInChild<InputDemoMenu>();
        }
    }
}
