using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DIecast.Events
{
    /// <summary>
    /// Map の有効化を「貸出」で管理する。借りた側が使用期間の終わりに返し、貸出の台帳（<see cref="InputLeaseTable"/>）が有効にする Map を決める。
    /// 資産は複製して持つ。元の資産を直接 Enable すると、同じ資産を参照する別の場所（EventSystem の入力モジュールなど）と有効状態が共有される。
    /// </summary>
    public sealed class InputMapLeases : IDisposable
    {
        readonly InputActionAsset asset;
        readonly InputLeaseTable table = new();
        readonly HashSet<string> enabledMaps = new();
        // Enable した時点で押されていたコントロール。Enable の次の Update に、その「初期状態」が通知される（実験 E2）。
        // Map 全体ではなくコントロール単位で持つので、Enable と同じ Update に押した本物の押下は捨てない。
        readonly HashSet<(string map, InputControl control)> heldAtEnable = new();
        // 押下ごとの判定。最初の通知で通すかを決め、その Action の canceled まで保つ。
        readonly Dictionary<InputAction, bool> blocked = new();
        readonly List<IInputPressFilter> filters = new();
        InputMapPriority priority;
        bool waitingForUpdate;
        bool disposed;

        public InputMapLeases(InputActionAsset source, InputMapPriority priority = null)
        {
            if (!source) throw new ArgumentNullException(nameof(source));
            asset = UnityEngine.Object.Instantiate(source);
            this.priority = priority;
            table.Changed += Apply;
        }

        public InputMapPriority Priority { get => priority; set => priority = value; }

        public InputAction Find(string mapAndAction) => asset.FindAction(mapAndAction, throwIfNotFound: true);

        public bool IsActive(string mapName) => enabledMaps.Contains(mapName);

        /// <summary>
        /// Map を借りる（共有）。返すまで有効。同じ Map を複数の借り手が借りてよく、最後の1件が返ると無効になる。
        /// 購読を先に登録し、貸出を最後に登録すること。UsageLifetime は登録順に解除するので、購読の解除 → Disable の順になり、
        /// Disable で出る canceled が終了処理中の購読者に届かない（実験 E3）。
        /// </summary>
        public IDisposable Acquire(string mapName)
        {
            RequireMap(mapName);
            return table.Acquire(mapName, exclusive: false);
        }

        /// <summary>
        /// Map を排他で借りる。有効になるのは常に最後に借りた1つだけで、それ以外の Map は返されるまで一時停止する。
        /// 一時停止していた Map が再開するとき、押しっぱなしの入力は初期状態として捨てるので、もう一度押す必要がある。
        /// </summary>
        public IDisposable AcquireExclusive(string mapName)
        {
            RequireMap(mapName);
            return table.Acquire(mapName, exclusive: true);
        }

        public IDisposable AddFilter(IInputPressFilter filter)
        {
            if (filter == null) throw new ArgumentNullException(nameof(filter));
            filters.Add(filter);
            return new FilterHandle(this, filter);
        }

        /// <summary>
        /// Action の通知をゲームへ流してよいか。橋渡しがコールバックの中で呼ぶ。
        /// 押下の最初の通知で通すかを決め、その押下の離し（canceled）まで同じ結果にする。
        /// 通さない理由: Enable 時点で押されていたコントロールの初期通知 / 優先する Map が同じコントロールを受けている / フィルターが止めた。
        /// </summary>
        public bool Allows(InputAction action, InputPhase phase, InputAction.CallbackContext context)
        {
            if (!blocked.TryGetValue(action, out bool isBlocked))
            {
                isBlocked = Decide(action, context);
                blocked[action] = isBlocked;
            }
            if (phase == InputPhase.Canceled) blocked.Remove(action);
            return !isBlocked;
        }

        bool Decide(InputAction action, InputAction.CallbackContext context)
        {
            string mapName = action.actionMap?.name;
            InputControl control = context.control;
            if (mapName != null && control != null && heldAtEnable.Contains((mapName, control))) return true;
            foreach (IInputPressFilter filter in filters)
            {
                if (filter.Blocks(action, context)) return true;
            }
            return priority != null && IsCoveredByHigherMap(action, control);
        }

        // 同じコントロールを bind した、より優先する Map が有効なら、その Map が押下を受ける。
        bool IsCoveredByHigherMap(InputAction action, InputControl control)
        {
            if (control == null) return false;
            string ownMap = action.actionMap?.name;
            int ownRank = priority.RankOf(ownMap);
            foreach (string mapName in enabledMaps)
            {
                if (mapName == ownMap || priority.RankOf(mapName) <= ownRank) continue;
                foreach (InputAction other in asset.FindActionMap(mapName, throwIfNotFound: true).actions)
                {
                    if (other.enabled && Binds(other, control)) return true;
                }
            }
            return false;
        }

        static bool Binds(InputAction action, InputControl control)
        {
            var controls = action.controls;
            for (int index = 0; index < controls.Count; index++)
            {
                if (ReferenceEquals(controls[index], control)) return true;
            }
            return false;
        }

        void RequireMap(string mapName)
        {
            if (disposed) throw new ObjectDisposedException(nameof(InputMapLeases));
            asset.FindActionMap(mapName, throwIfNotFound: true);
        }

        void Apply()
        {
            if (disposed) return;
            var wanted = new HashSet<string>(table.ActiveMaps());
            // 先に止めてから、有効にする。入れ替わりの間に両方が有効にならないようにする。
            foreach (string mapName in new List<string>(enabledMaps))
            {
                if (wanted.Contains(mapName)) continue;
                enabledMaps.Remove(mapName);
                InputActionMap map = asset.FindActionMap(mapName, throwIfNotFound: true);
                map.Disable();
                // Disable は canceled を同期で出すが、購読が先に外れていると橋渡しは呼ばれない。残った判定を捨てる。
                foreach (InputAction action in map.actions) blocked.Remove(action);
                heldAtEnable.RemoveWhere(held => held.map == mapName);
            }
            foreach (string mapName in wanted)
            {
                if (!enabledMaps.Add(mapName)) continue;
                InputActionMap map = asset.FindActionMap(mapName, throwIfNotFound: true);
                RememberHeldControls(mapName, map);
                map.Enable();
            }
        }

        void RememberHeldControls(string mapName, InputActionMap map)
        {
            foreach (InputAction action in map.actions)
            {
                var controls = action.controls;
                for (int index = 0; index < controls.Count; index++)
                {
                    if (controls[index].IsActuated()) heldAtEnable.Add((mapName, controls[index]));
                }
            }
            if (heldAtEnable.Count == 0 || waitingForUpdate) return;
            waitingForUpdate = true;
            InputSystem.onAfterUpdate += Settle;
        }

        // 初期通知は Enable の次の Update に届くので、その Update の後で記憶を捨てる。
        void Settle()
        {
            InputSystem.onAfterUpdate -= Settle;
            waitingForUpdate = false;
            heldAtEnable.Clear();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            table.Changed -= Apply;
            if (waitingForUpdate) InputSystem.onAfterUpdate -= Settle;
            waitingForUpdate = false;
            if (!asset) return;
            asset.Disable();
            // EditMode の試験でも呼べるよう、再生中でなければ即時に破棄する。
            if (Application.isPlaying) UnityEngine.Object.Destroy(asset);
            else UnityEngine.Object.DestroyImmediate(asset);
        }

        sealed class FilterHandle : IDisposable
        {
            InputMapLeases owner;
            readonly IInputPressFilter filter;

            public FilterHandle(InputMapLeases owner, IInputPressFilter filter)
            {
                this.owner = owner;
                this.filter = filter;
            }

            public void Dispose()
            {
                InputMapLeases current = owner;
                if (current == null) return;
                owner = null;
                current.filters.Remove(filter);
            }
        }
    }
}
