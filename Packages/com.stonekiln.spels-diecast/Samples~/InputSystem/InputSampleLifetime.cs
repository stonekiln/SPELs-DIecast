using DIecast.Events;
using DIecast.Lifetimes;
using DIecast.Scopes;
using R3;
using UnityEngine;

namespace DIecast.Samples.InputSample
{
    /// <summary>
    /// 入力 Mold のスコープ型。Mold の MoldMetadata で選ぶ。
    /// InputSystemLifetime が、貸出（InputMapLeases）の登録と、Inspector に置いた InputSystemHost の登録を済ませている。
    /// </summary>
    public class InputSampleLifetime : InputSystemLifetime
    {
        protected override void Install(ContainerInstaller installer)
        {
            base.Install(installer);
            installer.Install<InputEventInstaller>();
        }

        protected override void Register(ComponentRegister register)
        {
            base.Register(register);
            register.ComponentInChild<InputSampleBridge>();
            register.ComponentInChild<InputSampleConsumer>();
        }
    }
}
