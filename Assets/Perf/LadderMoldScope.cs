using DIecast.Prefabs;
using DIecast.Scopes;
using UnityEngine.Scripting;

namespace Layer1Perf
{
    [MoldArgument(typeof(LadderPayload)), Preserve]
    public sealed class LadderMoldScope : LifetimeObject
    {
        protected override void Install(ContainerInstaller installer) { }
        protected override void Register(ComponentRegister register) => register.ComponentInChild<LadderPart>();
    }
}
