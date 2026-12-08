using UnityEngine.InputSystem;

namespace DIecast.Events
{
    /// <summary>
    /// 押下の開始時に、その押下を Map の Action へ通さないかを決める。判定はその押下の離しまで保たれる。
    /// 例: UI の上で始まったクリックを Gameplay の Action に通さない（クリックの貫通の対策）。
    /// </summary>
    public interface IInputPressFilter
    {
        /// <summary>true なら、この押下（started から canceled まで）を通さない。コールバックの中で呼ばれる。</summary>
        bool Blocks(InputAction action, InputAction.CallbackContext context);
    }
}
