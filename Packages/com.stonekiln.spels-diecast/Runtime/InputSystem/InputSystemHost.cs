using DIecast.Lifetimes;
using DIecast.Scopes;
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer;
using VContainer.Unity;
using DIecast.Scopes.Messages;

namespace DIecast.Events
{
    /// <summary>
    /// 入力用の Mold に付ける部品。Action 資産と Map の優先順位を Inspector で設定し、<see cref="InputMapLeases"/> を持つ。
    /// 設定を Mold の部品に置くので、シーンに置いた Mold でも、Factory で生成する Mold でも同じように使える。
    /// </summary>
    public sealed class InputSystemHost : MonoBehaviour, IAutoRegisteredComponent
    {
        [SerializeField] InputActionAsset actions;
        [SerializeField] InputMapPriority priority;
        InputMapLeases leases;

        public InputMapLeases Leases => leases ??= Create();

        InputMapLeases Create()
        {
            if (!actions) throw new InvalidOperationException(SpelsMessage.Format(56, name + ": No Action asset is set on the InputSystemHost."));
            return new InputMapLeases(actions, priority);
        }

        void OnDestroy() => leases?.Dispose();
    }
}
