using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DIecast.Samples.InputSample
{
    /// <summary>
    /// Map の有効化を「貸出」で管理する。借りた側が使用期間の終わりに返し、最後の1件が返った時に Disable する。
    /// 資産は複製して持つ。元の資産を直接 Enable すると、同じ資産を参照する別の場所（EventSystem の入力モジュールなど）と有効状態が共有される。
    /// </summary>
    public sealed class InputMapLeases : IDisposable
    {
        readonly InputActionAsset asset;
        readonly LeaseCounter counter = new();
        // Enable の直後は、押しっぱなしのキーの「初期状態」が次の Update で通知される（実験 E2）。それを区別するための集合。
        readonly HashSet<string> settling = new();
        bool waitingForUpdate;

        public InputMapLeases(InputActionAsset source)
        {
            if (!source) throw new ArgumentNullException(nameof(source));
            asset = UnityEngine.Object.Instantiate(source);
        }

        public InputAction Find(string mapAndAction) => asset.FindAction(mapAndAction, throwIfNotFound: true);

        /// <summary>
        /// Enable の後の最初の Update が終わったか。終わるまでの通知は、押しっぱなしの初期状態であることが多い。
        /// 同じ Update に届いた本物の押下も区別できない点に注意（実験 E2e で確認が要る）。
        /// </summary>
        public bool IsSettled(string mapName) => !settling.Contains(mapName);

        /// <summary>
        /// Map を借りる。返すまで有効。購読を先に登録し、貸出を最後に登録すること。
        /// UsageLifetime は登録順に解除するので、購読の解除 → Disable の順になり、Disable で出る canceled が終了処理中の購読者に届かない（実験 E3）。
        /// </summary>
        public IDisposable Acquire(string mapName)
        {
            InputActionMap map = asset.FindActionMap(mapName, throwIfNotFound: true);
            return counter.Acquire(mapName, () => Enable(mapName, map), map.Disable);
        }

        void Enable(string mapName, InputActionMap map)
        {
            settling.Add(mapName);
            if (!waitingForUpdate)
            {
                waitingForUpdate = true;
                InputSystem.onAfterUpdate += Settle;
            }
            map.Enable();
        }

        void Settle()
        {
            InputSystem.onAfterUpdate -= Settle;
            waitingForUpdate = false;
            settling.Clear();
        }

        public void Dispose()
        {
            if (waitingForUpdate) InputSystem.onAfterUpdate -= Settle;
            waitingForUpdate = false;
            if (asset)
            {
                asset.Disable();
                // EditMode の試験でも呼べるよう、再生中でなければ即時に破棄する。
                if (Application.isPlaying) UnityEngine.Object.Destroy(asset);
                else UnityEngine.Object.DestroyImmediate(asset);
            }
        }
    }
}
