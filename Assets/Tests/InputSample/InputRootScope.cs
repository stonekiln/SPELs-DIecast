using DIecast.Scopes;

namespace DIecast.Tests.InputSample
{
    /// <summary>入力専用の Mold のスコープ。子孫のスコープは、ここに登録した貸し手を受け取る。</summary>
    public sealed class InputRootScope : LifetimeObject
    {
        protected override void Install(ContainerInstaller installer) { }

        protected override void Register(ComponentRegister register)
        {
            register.ComponentInChild<InputMapLender>();
        }
    }
}
