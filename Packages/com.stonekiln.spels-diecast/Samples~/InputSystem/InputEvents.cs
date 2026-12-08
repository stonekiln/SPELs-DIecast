using DIecast.Events;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace DIecast.Samples.InputSample
{
    /// <summary>
    /// 入力の位相。Input System の InputActionPhase をそのまま持ち込まず、ゲーム側が Input System の型を知らなくて済むようにする。
    /// Hold などの Interaction を付けた Action では performed の意味が変わるので、位相は「押した」に潰さず渡す。
    /// </summary>
    public enum InputPhase { Started, Performed, Canceled }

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
            // 貸出は、この Mold の資産の複製を持つ。複製するので、EventSystem の入力モジュールが使う資産と有効状態が混ざらない。
            builder.Register<InputMapLeases>(VContainer.Lifetime.Singleton);
        }
    }
}
