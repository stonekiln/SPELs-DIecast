using R3;
using UnityEngine.InputSystem;

namespace DIecast.Tests.InputSample
{
    /// <summary>InputAction の通知を R3 の購読にする。解除は Dispose（使用期間への AddTo）で行う。</summary>
    public static class InputActionObservables
    {
        public static Observable<InputAction.CallbackContext> OnPerformed(this InputAction action)
            => Observable.FromEvent<InputAction.CallbackContext>(
                handler => action.performed += handler, handler => action.performed -= handler);

        public static Observable<InputAction.CallbackContext> OnCanceled(this InputAction action)
            => Observable.FromEvent<InputAction.CallbackContext>(
                handler => action.canceled += handler, handler => action.canceled -= handler);
    }
}
