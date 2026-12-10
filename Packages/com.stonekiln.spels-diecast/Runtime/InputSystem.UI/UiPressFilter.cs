using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace DIecast.Events
{
    /// <summary>
    /// UI の上で始まったポインター操作（クリック・タップ）を、Map の Action へ通さない。クリックの貫通を防ぐ。
    /// 判定は押した瞬間の位置で <see cref="EventSystem.RaycastAll"/> を直接呼ぶ。IsPointerOverGameObject や GetLastRaycastResult は、
    /// 同じフレームの「移動と押下」では前フレームの状態を返す（実験 E8・E9）ので使わない。
    /// ポインターでない入力（キーボード・ゲームパッド）は判定せず通す。
    /// </summary>
    public sealed class UiPressFilter : IInputPressFilter
    {
        readonly bool onlyInteractive;
        readonly List<RaycastResult> results = new();
        // RaycastAll は PointerEventData を書き換えない（読むのは position と displayIndex で、確認は uGUI 2.0.0 の各 Raycaster）ので、使い回す。displayIndex は書かないので既定のまま。EventSystem が変わったら作り直す。
        PointerEventData pointerData;
        EventSystem pointerDataSystem;

        /// <param name="onlyInteractive">true なら、クリックやドラッグを受ける UI だけを対象にする。false は、Raycast の的になる UI なら何でも止める（背景パネルを含む）。</param>
        public UiPressFilter(bool onlyInteractive = true) => this.onlyInteractive = onlyInteractive;

        public bool Blocks(InputAction action, InputAction.CallbackContext context)
        {
            EventSystem eventSystem = EventSystem.current;
            if (context.control?.device is not Pointer pointer || eventSystem == null) return false;
            if (pointerData == null || pointerDataSystem != eventSystem)
            {
                pointerData = new PointerEventData(eventSystem);
                pointerDataSystem = eventSystem;
            }
            pointerData.position = pointer.position.ReadValue();
            results.Clear();
            eventSystem.RaycastAll(pointerData, results);
            foreach (RaycastResult result in results)
            {
                if (!onlyInteractive || HasPointerHandler(result.gameObject)) return true;
            }
            return false;
        }

        static bool HasPointerHandler(GameObject target)
        {
            return ExecuteEvents.GetEventHandler<IPointerClickHandler>(target)
                || ExecuteEvents.GetEventHandler<IPointerDownHandler>(target)
                || ExecuteEvents.GetEventHandler<IBeginDragHandler>(target);
        }
    }
}
