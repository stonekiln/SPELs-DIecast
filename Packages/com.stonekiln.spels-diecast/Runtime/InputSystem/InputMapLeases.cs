using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DIecast.Events
{
    /// <summary>
    /// Map の有効化を「貸出」で管理し、Action の通知を購読者へ配る。
    /// - 借りた側が使用期間の終わりに返し、貸出の台帳（<see cref="InputLeaseTable"/>）が有効にする Map を決める。
    /// - 各 Action は、この型が1回だけ購読する。押下の持ち主（通すか）を最初の通知で1回決め、購読者へ同じ結果を配る。
    ///   購読者ごとに判定が割れたり、後から購読した側にだけ canceled が届いたりしない。
    /// - 資産は複製して持つ。元の資産を直接 Enable すると、同じ資産を参照する別の場所（EventSystem の入力モジュールなど）と有効状態が共有される。
    /// - Map の Enable/Disable は、Input System の更新（Update）の最中なら、その更新の後まで待つ。
    ///   更新の途中で有効な Map の集合が変わると、同じ押下を受ける Action の間で判定が食い違うため。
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
        readonly Dictionary<InputAction, ActionHub> hubs = new();
        readonly List<IInputPressFilter> filters = new();
        InputMapPriority priority;
        // 更新の最中かは、全インスタンスで共有する。更新中に別の InputMapLeases を作っても、同じ更新の中で Enable しないようにするため。
        static bool inUpdate;
        static int instanceCount;
        bool applyPending;
        bool applying;
        bool reapply;
        bool disposed;
        // 最後に適用した集合の版。同じ版なら、有効にする Map は変わらないので、適用（集合と写しの作成）を省く。
        int appliedVersion;

        public InputMapLeases(InputActionAsset source, InputMapPriority priority = null)
        {
            if (!source) throw new ArgumentNullException(nameof(source));
            asset = UnityEngine.Object.Instantiate(source);
            this.priority = priority;
            table.Changed += Apply;
            instanceCount++;
            InputSystem.onBeforeUpdate += BeforeUpdate;
            InputSystem.onAfterUpdate += AfterUpdate;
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
            return new Handle(() => filters.Remove(filter));
        }

        /// <summary>
        /// Action の通知を購読する。通すかの判定（初期通知・優先順位・フィルター）を通った通知だけが届く。
        /// 同じ Action を何か所で購読してもよく、判定は1回で共有される。canceled は、その購読者に押下が届いていたときだけ届く。
        /// </summary>
        public IDisposable Subscribe(InputAction action, Action<InputPhase, InputAction.CallbackContext> handler)
        {
            if (disposed) throw new ObjectDisposedException(nameof(InputMapLeases));
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            if (!hubs.TryGetValue(action, out ActionHub hub))
            {
                hub = new ActionHub(this, action);
                hubs[action] = hub;
            }
            return hub.Add(handler);
        }

        void Dispatch(ActionHub hub, InputPhase phase, InputAction.CallbackContext context)
        {
            if (!Allows(hub.Action, phase, context)) return;
            hub.Deliver(phase, context);
        }

        // 押下の最初の通知で通すかを決め、その押下の離し（canceled）まで同じ結果にする。
        // PassThrough は離しの通知が無いので、通知ごとに決める（決めた結果を持ち越さない）。
        bool Allows(InputAction action, InputPhase phase, InputAction.CallbackContext context)
        {
            if (action.type == InputActionType.PassThrough) return !Decide(action, context);
            if (!blocked.TryGetValue(action, out bool isBlocked))
            {
                isBlocked = Decide(action, context);
                blocked[action] = isBlocked;
            }
            if (phase == InputPhase.Canceled) blocked.Remove(action);
            return !isBlocked;
        }

        // 通さない理由: Enable 時点で押されていたコントロールの初期通知 / 優先する Map が同じコントロールを受けている / フィルターが止めた。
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

        void BeforeUpdate() => inUpdate = true;

        void AfterUpdate()
        {
            inUpdate = false;
            // 初期通知は Enable の次の Update に届くので、その Update の後で記憶を捨てる。更新の後に Enable する分は、この後に記憶する。
            heldAtEnable.Clear();
            if (!applyPending) return;
            applyPending = false;
            ApplyNow();
        }

        void Apply()
        {
            // 適用の途中や、更新の後まで待っている間に版が変わったときは、その適用が最新の集合を読む。
            if (disposed || table.ActiveVersion == appliedVersion) return;
            if (inUpdate)
            {
                applyPending = true;
                return;
            }
            ApplyNow();
        }

        // Disable が出す canceled の中で貸出が変わることがある。その変更は、この適用が終わってからもう一度適用して反映する
        // （適用の途中で入れ子に適用すると、排他の Map が2つ同時に有効になる）。
        void ApplyNow()
        {
            if (disposed) return;
            if (applying)
            {
                reapply = true;
                return;
            }
            applying = true;
            try
            {
                do
                {
                    reapply = false;
                    ApplyOnce();
                }
                while (reapply && !disposed);
            }
            finally
            {
                applying = false;
            }
        }

        void ApplyOnce()
        {
            appliedVersion = table.ActiveVersion;
            var wanted = new HashSet<string>(table.ActiveMaps());
            // 先に止めてから、有効にする。入れ替わりの間に両方が有効にならないようにする。
            foreach (string mapName in new List<string>(enabledMaps))
            {
                if (wanted.Contains(mapName)) continue;
                enabledMaps.Remove(mapName);
                InputActionMap map = asset.FindActionMap(mapName, throwIfNotFound: true);
                map.Disable();
                // Disable は canceled を同期で出すが、購読が先に外れていると配られない。残った判定を捨てる。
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
                    InputControl control = controls[index];
                    if (control != null && IsHeld(control)) heldAtEnable.Add((mapName, control));
                }
            }
        }

        // InputTestFixture の中でシーンを読み込む間など、デバイスの状態バッファがまだ無いと、状態を読めずに例外になる。
        // その間は押しっぱなしかを判定できないだけなので、押されていない扱いにする。
        static bool IsHeld(InputControl control)
        {
            try
            {
                return control.IsActuated();
            }
            catch (ArgumentNullException)
            {
                return false;
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (--instanceCount <= 0) inUpdate = false;
            table.Changed -= Apply;
            InputSystem.onBeforeUpdate -= BeforeUpdate;
            InputSystem.onAfterUpdate -= AfterUpdate;
            foreach (ActionHub hub in new List<ActionHub>(hubs.Values)) hub.Close();
            hubs.Clear();
            if (!asset) return;
            asset.Disable();
            // EditMode の試験でも呼べるよう、再生中でなければ即時に破棄する。
            if (Application.isPlaying) UnityEngine.Object.Destroy(asset);
            else UnityEngine.Object.DestroyImmediate(asset);
        }

        sealed class Handle : IDisposable
        {
            Action release;
            public Handle(Action release) => this.release = release;

            public void Dispose()
            {
                Action current = release;
                release = null;
                current?.Invoke();
            }
        }

        /// <summary>1つの Action の購読を1回にまとめ、購読者へ配る。</summary>
        sealed class ActionHub
        {
            sealed class Entry
            {
                public Action<InputPhase, InputAction.CallbackContext> Handler;
                public bool ReceivedPress;
                public bool Removed;
            }

            readonly InputMapLeases owner;
            readonly List<Entry> entries = new();
            // 配送用の写し。購読の増減で作り直し、作った後は書き換えない（配送中に増減しても、いま回している配列は変わらない）。
            Entry[] deliverySnapshot;
            readonly Action<InputAction.CallbackContext> started;
            readonly Action<InputAction.CallbackContext> performed;
            readonly Action<InputAction.CallbackContext> canceled;
            bool closed;

            public InputAction Action { get; }

            public ActionHub(InputMapLeases owner, InputAction action)
            {
                this.owner = owner;
                Action = action;
                started = context => owner.Dispatch(this, InputPhase.Started, context);
                performed = context => owner.Dispatch(this, InputPhase.Performed, context);
                canceled = context => owner.Dispatch(this, InputPhase.Canceled, context);
                action.started += started;
                action.performed += performed;
                action.canceled += canceled;
            }

            public IDisposable Add(Action<InputPhase, InputAction.CallbackContext> handler)
            {
                var entry = new Entry { Handler = handler };
                entries.Add(entry);
                deliverySnapshot = null;
                return new Handle(() => Remove(entry));
            }

            void Remove(Entry entry)
            {
                entry.Removed = true;
                entries.Remove(entry);
                deliverySnapshot = null;
                if (entries.Count == 0) Close();
            }

            public void Deliver(InputPhase phase, InputAction.CallbackContext context)
            {
                // 配っている途中で購読が増減してもよいよう、写しを回す。写しは購読が変わるまで使い回す。
                Entry[] snapshot = deliverySnapshot ??= entries.ToArray();
                foreach (Entry entry in snapshot)
                {
                    if (entry.Removed) continue;
                    if (phase == InputPhase.Canceled)
                    {
                        if (!entry.ReceivedPress) continue;
                        entry.ReceivedPress = false;
                    }
                    else
                    {
                        entry.ReceivedPress = true;
                    }
                    entry.Handler(phase, context);
                }
            }

            public void Close()
            {
                if (closed) return;
                closed = true;
                Action.started -= started;
                Action.performed -= performed;
                Action.canceled -= canceled;
                owner.blocked.Remove(Action);
                owner.hubs.Remove(Action);
            }
        }
    }
}
