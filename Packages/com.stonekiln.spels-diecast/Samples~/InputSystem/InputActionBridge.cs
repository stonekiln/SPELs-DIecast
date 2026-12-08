using DIecast.Events;
using System;
using UnityEngine.InputSystem;

namespace DIecast.Samples.InputSample
{
    /// <summary>
    /// Action の started / performed / canceled を、record のイベントとして EventPort へ流す。
    /// Interaction や Processor は Input System に任せ、ここでは位相と値をそのまま渡すだけにする。
    /// </summary>
    public static class InputActionBridge
    {
        /// <param name="create">位相と CallbackContext からイベントを作る。CallbackContext はコールバック中しか有効でないので、ここで値をコピーする。</param>
        /// <param name="isSettled">false の間の通知を捨てる。Enable 直後の初期状態の通知を流さないための条件。</param>
        public static IDisposable Publish<TEvent>(InputAction action, EventPort<TEvent> port,
            Func<InputPhase, InputAction.CallbackContext, TEvent> create, Func<bool> isSettled = null)
            where TEvent : EventObject
        {
            void Emit(InputPhase phase, InputAction.CallbackContext context)
            {
                if (isSettled != null && !isSettled()) return;
                port.OnNext(create(phase, context));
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
