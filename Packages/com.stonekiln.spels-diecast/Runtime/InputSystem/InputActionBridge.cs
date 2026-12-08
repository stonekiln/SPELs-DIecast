using System;
using UnityEngine.InputSystem;

namespace DIecast.Events
{
    /// <summary>
    /// Action の started / performed / canceled を、record のイベントとして EventPort へ流す。
    /// Interaction や Processor は Input System に任せ、ここでは位相と値をそのまま渡すだけにする。
    /// 流してよいかの判断（初期状態の通知、優先順位、UI の上の押下）は <see cref="InputMapLeases.Subscribe"/> が済ませる。
    /// </summary>
    public static class InputActionBridge
    {
        /// <param name="leases">貸出。これを通すので、初期状態の通知・優先順位・押下のフィルターが効く。</param>
        /// <param name="create">位相と CallbackContext からイベントを作る。CallbackContext はコールバック中しか有効でないので、ここで値をコピーする。</param>
        public static IDisposable Publish<TEvent>(InputMapLeases leases, InputAction action, EventPort<TEvent> port,
            Func<InputPhase, InputAction.CallbackContext, TEvent> create)
            where TEvent : EventObject
        {
            if (leases == null) throw new ArgumentNullException(nameof(leases));
            if (port == null) throw new ArgumentNullException(nameof(port));
            if (create == null) throw new ArgumentNullException(nameof(create));
            return leases.Subscribe(action, (phase, context) => port.OnNext(create(phase, context)));
        }
    }
}
