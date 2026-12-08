using DIecast.Lifetimes;
using DIecast.Scopes;
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer;
using VContainer.Unity;

namespace DIecast.Events
{
    /// <summary>
    /// すぐ使える入力用のスコープ型。Mold の Inspector でスコープ型に選び、Mold の子に <see cref="InputSystemHost"/> を付ける。
    /// 子スコープ（Stage など）をこの Mold の子に置くと、貸出を注入して使える。
    /// 別の部品も登録したいときは、この型を継承するか、同じ Install と Register を自分のスコープ型に書く。
    /// </summary>
    public class InputSystemLifetime : LifetimeObject
    {
        // 派生型（生成されるスコープ型など）が、イベントの登録や部品の登録を足せるよう、base を呼べる形にしておく。
        protected override void Install(ContainerInstaller installer)
        {
            installer.Install<InputSystemInstaller>();
        }

        protected override void Register(ComponentRegister register)
        {
            register.ComponentInChild<InputSystemHost>();
        }
    }
}
