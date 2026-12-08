using DIecast.Events;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace DIecast.Samples.InputSample
{
    // 手で書くとこうなる、という例。実際は .inputactions から生成できる（Assets > SPELs-DIecast > Generate Input Events）。

    /// <summary>決定操作（Button 型の Action）。押す・離すの位相だけを持つ。</summary>
    public record ConfirmInputEvent(InputPhase Phase) : EventObject;

    /// <summary>移動操作（Value 型・Vector2 の Action）。値は通知の時点でコピーする（CallbackContext はコールバック中しか有効でないため）。</summary>
    public record MoveInputEvent(InputPhase Phase, Vector2 Value) : EventObject;

    /// <summary>入力イベントを DI に登録する。</summary>
    public class InputEventInstaller : IInstaller
    {
        public void Install(IContainerBuilder builder)
        {
            builder.RegisterEvent<ConfirmInputEvent>();
            builder.RegisterEvent<MoveInputEvent>();
        }
    }
}
