using DIecast.Prefabs;
using DIecast.Scopes;

namespace DIecast.Tests.Fixtures.MoldInspector
{
    [MoldArgument(typeof(MoldInspectorDemoLabel))]
    public sealed class MoldInspectorDemoScope : LifetimeObject
    {
        protected override void Install(ContainerInstaller installer) { }
        protected override void Register(ComponentRegister register) { }
    }
}
