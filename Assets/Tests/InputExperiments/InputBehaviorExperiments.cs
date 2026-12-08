using NUnit.Framework;
using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DIecast.Tests.InputExperiments
{
    /// <summary>
    /// 貸出（Map の Enable/Disable）の設計に必要な Input System の挙動を、仮想デバイスで測る。
    /// 各実験の問いと、結果で変わる設計判断は Docs（AIWorkSpace の docs/spels-input-support-plan.md）を参照する。
    /// </summary>
    public class InputBehaviorExperiments : InputTestFixture
    {
        // E1: Enable は数えられるか。数えないなら、貸出の参照カウントは SPELs 側で持つ必要がある。
        [Test]
        public void E1_EnableIsNotReferenceCounted()
        {
            using var map = new InputActionMap("Gameplay");
            InputAction confirm = map.AddAction("Confirm", InputActionType.Button, "<Keyboard>/enter");

            map.Enable();
            map.Enable();
            Observations.Write("E1 map.enabled after Enable x2", map.enabled);
            map.Disable();
            Observations.Write("E1 map.enabled after Disable x1 (false なら参照カウントなし)", map.enabled);

            confirm.Enable();
            confirm.Enable();
            confirm.Disable();
            Observations.Write("E1 action.enabled after Enable x2 then Disable x1", confirm.enabled);
        }

        // E2: 初期状態チェック。種類ごとに別の Map で測り、押しっぱなしの有効化と取り直しで通知が出るかを見る。
        // 出るのは Enable と同時か次の Update か。2026-12-08 の初回は同じ Map に混ぜて Button 単独を測れなかったので分けた。
        [Test] public void E2a_ButtonOnlyMapWhileHeld() => HeldReacquire("Button", InputActionType.Button);
        [Test] public void E2b_ValueOnlyMapWhileHeld() => HeldReacquire("Value", InputActionType.Value);
        [Test] public void E2c_PassThroughOnlyMapWhileHeld() => HeldReacquire("PassThrough", InputActionType.PassThrough);

        void HeldReacquire(string label, InputActionType type)
        {
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            using var map = new InputActionMap("Probe");
            InputAction action = map.AddAction(label, type, "<Keyboard>/space");
            var count = new PhaseCounter().Attach(action);

            Press(keyboard.spaceKey); // 有効化の前から押しっぱなし
            map.Enable();
            Observations.Write($"E2 {label} 単独 / Enable 直後（Update 前）", count);
            InputSystem.Update();
            Observations.Write($"E2 {label} 単独 / Update 後", count);

            map.Disable();
            InputSystem.Update();
            Observations.Write($"E2 {label} 単独 / Disable 後（押下中）", count);

            map.Enable();
            InputSystem.Update();
            Observations.Write($"E2 {label} 単独 / 取り直し後（まだ押下中）", count);

            Release(keyboard.spaceKey);
            Observations.Write($"E2 {label} 単独 / Release 後", count);
        }

        // E2d: 同じ Map に Button と Value が同じキーで同居するとき、Button も初期通知を出すか（初回の観測の再確認）。
        [Test]
        public void E2d_ButtonAndValueInOneMapWhileHeld()
        {
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            using var map = new InputActionMap("Probe");
            var buttonCount = new PhaseCounter().Attach(map.AddAction("Button", InputActionType.Button, "<Keyboard>/space"));
            var valueCount = new PhaseCounter().Attach(map.AddAction("Value", InputActionType.Value, "<Keyboard>/space"));

            Press(keyboard.spaceKey);
            map.Enable();
            InputSystem.Update();
            Observations.Write("E2d 同居 / Update 後 / Button", buttonCount);
            Observations.Write("E2d 同居 / Update 後 / Value", valueCount);
        }

        // E2e: 有効化と同じ Update に本物の押下が届いたとき、通知が何回出るか。
        // 1 回なら、「Enable 後の最初の Update の通知を捨てる」と本物の押下まで落とすことになる。
        [Test]
        public void E2e_PressInTheSameUpdateAsEnable()
        {
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            using var map = new InputActionMap("Probe");
            var buttonCount = new PhaseCounter().Attach(map.AddAction("Button", InputActionType.Button, "<Keyboard>/space"));
            var valueCount = new PhaseCounter().Attach(map.AddAction("Value", InputActionType.Value, "<Keyboard>/enter"));

            map.Enable();
            Press(keyboard.spaceKey, queueEventOnly: true);
            Press(keyboard.enterKey, queueEventOnly: true);
            InputSystem.Update();
            Observations.Write("E2e 有効化と同じ Update の押下 / Button", buttonCount);
            Observations.Write("E2e 有効化と同じ Update の押下 / Value", valueCount);
        }

        // E3: 押下中に Disable したとき、canceled はだれに・どの順で届くか。購読解除を先にする設計の根拠になる。
        [Test]
        public void E3_DisableWhileHeldRaisesCanceled()
        {
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            using var map = new InputActionMap("Probe");
            InputAction button = map.AddAction("Button", InputActionType.Button, "<Keyboard>/enter");
            var count = new PhaseCounter().Attach(button);
            map.Enable();

            Press(keyboard.enterKey);
            Observations.Write("E3 after Press", count);
            map.Disable();
            Observations.Write("E3 after Disable while held", count);
            Release(keyboard.enterKey);
            Observations.Write("E3 after Release (Disable 済み)", count);
        }

        // E4: 通知のコールバックの中で自分の Map を Disable しても安全か（Release 要求が同期で走る設計への影響）。
        [Test]
        public void E4_DisableInsideCallback()
        {
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            using var map = new InputActionMap("Probe");
            InputAction button = map.AddAction("Button", InputActionType.Button, "<Keyboard>/enter");
            int performed = 0;
            button.performed += _ => { performed++; map.Disable(); };
            map.Enable();

            string outcome = "例外なし";
            try
            {
                Press(keyboard.enterKey);
                Release(keyboard.enterKey);
                Press(keyboard.enterKey);
            }
            catch (Exception exception) { outcome = exception.GetType().Name + ": " + exception.Message; }
            Observations.Write("E4 callback 内 Disable の結果", outcome);
            Observations.Write("E4 performed の回数（1 なら Disable が効いた）", performed);
            Observations.Write("E4 map.enabled", map.enabled);
        }

        // E5: 生成器が読む .inputactions の項目。名前・種類・Control Type・Interaction・id が API と JSON の両方で取れるか。
        [Test]
        public void E5_AssetShapeForGenerator()
        {
            InputActionAsset asset = ScriptableObject.CreateInstance<InputActionAsset>();
            try
            {
                InputActionMap map = asset.AddActionMap("Gameplay");
                map.AddAction("Confirm", InputActionType.Button, "<Keyboard>/enter");
                map.AddAction("Charge", InputActionType.Button, "<Keyboard>/space", interactions: "hold(duration=0.5)");
                InputAction move = map.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
                move.AddCompositeBinding("2DVector")
                    .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                    .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
                map.AddAction("Pointer", InputActionType.PassThrough, "<Mouse>/position");

                foreach (InputAction action in map.actions)
                {
                    Observations.Write("E5 action " + action.name,
                        $"type={action.type} expectedControlType={action.expectedControlType} id={action.id} interactions='{action.interactions}' processors='{action.processors}'");
                }
                string json = asset.ToJson();
                Observations.Write("E5 json", json.Replace("\n", " ").Replace("\r", ""));

                InputActionAsset copy = InputActionAsset.FromJson(json);
                Observations.Write("E5 FromJson で id が保たれる", copy.FindAction("Gameplay/Move").id == move.id);
                Observations.Write("E5 FindAction(id 文字列) で引ける", asset.FindAction(move.id.ToString()) != null);
                UnityEngine.Object.DestroyImmediate(copy);
            }
            finally { UnityEngine.Object.DestroyImmediate(asset); }
        }

        // E6: 同じ資産を2か所で使ったときの有効状態の共有。生成クラス・Instantiate・FromJson のどれなら独立するか。
        [Test]
        public void E6_AssetInstanceIndependence()
        {
            InputActionAsset original = ScriptableObject.CreateInstance<InputActionAsset>();
            try
            {
                original.AddActionMap("Gameplay").AddAction("Confirm", InputActionType.Button, "<Keyboard>/enter");
                string json = original.ToJson();
                InputActionAsset cloned = UnityEngine.Object.Instantiate(original);
                InputActionAsset parsed = InputActionAsset.FromJson(json);

                original.FindActionMap("Gameplay").Enable();
                Observations.Write("E6 original を Enable → original", original.FindActionMap("Gameplay").enabled);
                Observations.Write("E6 original を Enable → Instantiate した複製", cloned.FindActionMap("Gameplay").enabled);
                Observations.Write("E6 original を Enable → FromJson した複製", parsed.FindActionMap("Gameplay").enabled);
                original.FindActionMap("Gameplay").Disable();

                UnityEngine.Object.DestroyImmediate(cloned);
                UnityEngine.Object.DestroyImmediate(parsed);
            }
            finally { UnityEngine.Object.DestroyImmediate(original); }
        }
    }
}
