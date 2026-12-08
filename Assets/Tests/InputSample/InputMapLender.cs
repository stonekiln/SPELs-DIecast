using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DIecast.Tests.InputSample
{
    /// <summary>
    /// 入力専用の Mold に置き、Action Map を子孫のスコープへ貸し出す（入力サポートの試作）。
    /// Input System の Enable は回数を数えないので、借り手の数はここで数える。
    /// </summary>
    public sealed class InputMapLender : MonoBehaviour
    {
        [SerializeField] InputActionAsset source;

        readonly Dictionary<InputActionMap, int> borrowers = new();
        InputActionAsset runtime;
        bool closed;

        // 元の資産の有効状態を他の利用者と共有しないように、複製を使う。
        InputActionAsset Runtime
        {
            get
            {
                if (closed) throw new ObjectDisposedException(nameof(InputMapLender));
                if (!runtime) runtime = Instantiate(source);
                return runtime;
            }
        }

        /// <param name="actionPath">"Map名/Action名"</param>
        public InputAction Find(string actionPath) => Runtime.FindAction(actionPath, throwIfNotFound: true);

        public bool IsEnabled(string mapName) => Runtime.FindActionMap(mapName, throwIfNotFound: true).enabled;

        /// <summary>
        /// Map を借りる。戻り値を Dispose すると返し、借り手がいなくなった Map は無効になる。
        /// 押下中に無効にすると canceled が同期で届くので、先に購読を登録してから借りる
        /// （UsageLifetime は登録順に後始末するので、購読の解除が Map の無効化より先になる）。
        /// </summary>
        public IDisposable Borrow(string mapName)
        {
            InputActionMap map = Runtime.FindActionMap(mapName, throwIfNotFound: true);
            borrowers.TryGetValue(map, out int count);
            borrowers[map] = count + 1;
            if (count == 0) map.Enable();
            return new Lease(this, map);
        }

        void Return(InputActionMap map)
        {
            if (closed) return;
            if (--borrowers[map] == 0) map.Disable();
        }

        void OnDestroy()
        {
            closed = true;
            if (!runtime) return;
            runtime.Disable();
            Destroy(runtime);
        }

        sealed class Lease : IDisposable
        {
            InputMapLender lender;
            readonly InputActionMap map;

            public Lease(InputMapLender lender, InputActionMap map)
            {
                this.lender = lender;
                this.map = map;
            }

            public void Dispose()
            {
                if (ReferenceEquals(lender, null)) return;
                InputMapLender owner = lender;
                lender = null;
                owner.Return(map);
            }
        }
    }
}
