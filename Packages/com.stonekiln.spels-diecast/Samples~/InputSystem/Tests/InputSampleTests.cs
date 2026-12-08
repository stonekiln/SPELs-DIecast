using DIecast.Events;
using DIecast.Lifetimes;
using NUnit.Framework;
using R3;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DIecast.Samples.InputSample.Tests
{
    /// <summary>貸出の数え方。Unity に依存しない部分。</summary>
    public class LeaseCounterTests
    {
        [Test]
        public void EnablesOnFirstAndDisablesOnLast()
        {
            var counter = new LeaseCounter();
            int enabled = 0, disabled = 0;
            IDisposable first = counter.Acquire("Gameplay", () => enabled++, () => disabled++);
            IDisposable second = counter.Acquire("Gameplay", () => enabled++, () => disabled++);
            Assert.That(enabled, Is.EqualTo(1));

            first.Dispose();
            Assert.That(disabled, Is.EqualTo(0), "1件が残っている間は Disable しない");
            second.Dispose();
            Assert.That(disabled, Is.EqualTo(1));
        }

        [Test]
        public void DisposingTwiceDoesNotReleaseAnotherLease()
        {
            var counter = new LeaseCounter();
            int disabled = 0;
            IDisposable first = counter.Acquire("Gameplay", null, () => disabled++);
            counter.Acquire("Gameplay", null, () => disabled++);

            first.Dispose();
            first.Dispose();
            Assert.That(disabled, Is.EqualTo(0));
            Assert.That(counter.CountOf("Gameplay"), Is.EqualTo(1));
        }

        [Test]
        public void ReacquiringAfterReleaseEnablesAgain()
        {
            var counter = new LeaseCounter();
            int enabled = 0;
            counter.Acquire("Gameplay", () => enabled++, null).Dispose();
            counter.Acquire("Gameplay", () => enabled++, null);
            Assert.That(enabled, Is.EqualTo(2));
        }
    }

    /// <summary>Input System を通す部分。InputTestFixture の仮想デバイスで、貸出・橋渡し・後始末の順序を確かめる。</summary>
    public class InputBridgeTests : InputTestFixture
    {
        InputActionAsset source;
        InputMapLeases leases;
        EventPort<ConfirmInputEvent> confirm;
        EventPort<MoveInputEvent> move;
        UsageLifetime usage;
        readonly List<string> log = new();

        public override void Setup()
        {
            base.Setup();
            source = CreateAsset();
            leases = new InputMapLeases(source);
            confirm = new EventPort<ConfirmInputEvent>();
            move = new EventPort<MoveInputEvent>();
            usage = new UsageLifetime();
            log.Clear();
        }

        public override void TearDown()
        {
            usage.Dispose();
            leases.Dispose();
            UnityEngine.Object.DestroyImmediate(source);
            base.TearDown();
        }

        // 同梱の SampleInput.inputactions と同じ名前の構成を、コードで作る（試験が資産の読み込みに頼らないように）。
        static InputActionAsset CreateAsset()
        {
            InputActionAsset asset = ScriptableObject.CreateInstance<InputActionAsset>();
            InputActionMap map = asset.AddActionMap("Gameplay");
            map.AddAction("Confirm", InputActionType.Button, "<Keyboard>/enter");
            InputAction move = map.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            move.AddBinding("<Gamepad>/leftStick");
            return asset;
        }

        void Connect()
        {
            // サンプルの InputSampleBridge と同じ順序: 購読を先に、貸出を最後に登録する。
            InputActionBridge.Publish(leases.Find("Gameplay/Confirm"), confirm,
                (phase, _) => new ConfirmInputEvent(phase), () => leases.IsSettled("Gameplay")).AddTo(usage);
            InputActionBridge.Publish(leases.Find("Gameplay/Move"), move,
                (phase, input) => new MoveInputEvent(phase, input.ReadValue<Vector2>()), () => leases.IsSettled("Gameplay")).AddTo(usage);
            leases.Acquire("Gameplay").AddTo(usage);
            confirm.Subscribe(e => log.Add("confirm " + e.Phase));
            move.Subscribe(e => log.Add("move " + e.Phase + " " + e.Value));
        }

        [Test]
        public void PressDeliversConfirmEvents()
        {
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            Connect();
            InputSystem.Update(); // 初期状態の確認が終わるまで待つ

            Press(keyboard.enterKey);
            Release(keyboard.enterKey);
            Assert.That(log, Is.EqualTo(new[] { "confirm Started", "confirm Performed", "confirm Canceled" }));
        }

        [Test]
        public void HeldValueBeforeAcquireIsNotDelivered()
        {
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            Set(gamepad.leftStick, new Vector2(1, 0)); // 貸出の前から倒しっぱなし
            Connect();
            InputSystem.Update();
            Assert.That(log, Is.Empty, "貸出の直後の初期状態の通知は流さない");

            Set(gamepad.leftStick, new Vector2(0, 1));
            Assert.That(log, Is.Not.Empty, "その後の本物の変化は届く");
        }

        [Test]
        public void ReleaseUnsubscribesBeforeDisabling()
        {
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            Connect();
            InputSystem.Update();
            Press(keyboard.enterKey);
            log.Clear();

            usage.Dispose(); // 押下中に使用を終える
            Assert.That(log, Is.Empty, "Disable で出る canceled は、解除済みの購読者へ届かない");
            Assert.That(leases.Find("Gameplay/Confirm").enabled, Is.False);
        }

        [Test]
        public void MapStaysEnabledWhileAnotherLeaseRemains()
        {
            IDisposable first = leases.Acquire("Gameplay");
            IDisposable second = leases.Acquire("Gameplay");
            first.Dispose();
            Assert.That(leases.Find("Gameplay/Confirm").enabled, Is.True);
            second.Dispose();
            Assert.That(leases.Find("Gameplay/Confirm").enabled, Is.False);
        }

        [Test]
        public void LeasesDoNotShareStateWithTheSourceAsset()
        {
            using (leases.Acquire("Gameplay"))
                Assert.That(source.FindActionMap("Gameplay").enabled, Is.False, "元の資産は有効にならない（複製を使う）");
        }
    }
}
