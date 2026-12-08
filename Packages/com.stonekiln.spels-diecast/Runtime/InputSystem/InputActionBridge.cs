using System;
using UnityEngine.InputSystem;

namespace DIecast.Events
{
    /// <summary>
    /// Action の started / performed / canceled を、record のイベントとして EventPort へ流す。
    /// Interaction や Processor は Input System に任せ、ここでは位相と値をそのまま渡すだけにする。
    /// 流してよいかの判断（初期状態の通知、優先順位、UI の上の押下）は <see cref="InputMapLeases.Allows"/> に任せる。
    /// </summary>
    public static class InputActionBridge
    {
        /// <param name="leases">貸出。これを渡すと、初期状態の通知・優先順位・押下のフィルターが効く。</param>
        /// <param name="create">位相と CallbackContext からイベントを作る。CallbackContext はコールバック中しか有効でないので、ここで値をコピーする。</param>
        public static IDisposable Publish<TEvent>(InputMapLeases leases, InputAction action, EventPort<TEvent> port,
            Func<InputPhase, InputAction.CallbackContext, TEvent> create)
            where TEvent : EventObject
        {
            if (leases == null) throw new ArgumentNullException(nameof(leases));
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (port == null) throw new ArgumentNullException(nameof(port));
            if (create == null) throw new ArgumentNullException(nameof(create));

            void Emit(InputPhase phase, InputAction.CallbackContext context)
            {
                if (leases.Allows(action, phase, context)) port.OnNext(create(phase, context));
            }

            Action<InputAction.CallbackContext> started = context => Emit(InputPhase.Started, context);
            Action<InputAction.CallbackContext> performed = context => Emit(InputPhase.Performed, context);
            Action<InputAction.CallbackContext> canceled = context => Emit(InputPhase.Canceled, context);
            action.started += started;
            action.performed += performed;
            action.canceled += canceled;
            return new Subscription(() =>
            {
                action.started -= started;
                action.performed -= performed;
                action.canceled -= canceled;
            });
        }

        sealed class Subscription : IDisposable
        {
            Action release;
            public Subscription(Action release) => this.release = release;

            public void Dispose()
            {
                Action current = release;
                release = null;
                current?.Invoke();
            }
        }
    }
}
