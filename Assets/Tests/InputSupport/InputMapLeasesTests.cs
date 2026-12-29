#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using DIecast.Events;
using DIecast.Lifetimes;
using NUnit.Framework;
using R3;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DIecast.Tests.InputSupport
{
    public record TestInputEvent(string Name, InputPhase Phase) : EventObject;

    /// <summary>Input System を通す部分。InputTestFixture の仮想デバイスで、貸出・排他・優先順位・フィルター・後始末の順序を確かめる。</summary>
    public class InputMapLeasesTests : InputTestFixture
    {
        InputActionAsset source;
        InputMapLeases leases;
        EventPort<TestInputEvent> port;
        UsageLifetime usage;
        Keyboard keyboard;
        readonly List<string> log = new();

        public override void Setup()
        {
            base.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            source = InputSupportAsset.Create();
            leases = new InputMapLeases(source, InputMapPriority.Create(InputSupportAsset.Menu, InputSupportAsset.Gameplay));
            port = new EventPort<TestInputEvent>();
            usage = new UsageLifetime();
            log.Clear();
            port.Subscribe(received => log.Add(received.Name + " " + received.Phase));
        }

        public override void TearDown()
        {
            usage.Dispose();
            leases.Dispose();
            UnityEngine.Object.DestroyImmediate(leases.Priority);
            UnityEngine.Object.DestroyImmediate(source);
            base.TearDown();
        }

        void Publish(string path, string name)
        {
            InputActionBridge.Publish(leases, leases.Find(path), port, (phase, _) => new TestInputEvent(name, phase)).AddTo(usage);
        }

        void PressAndUpdate(UnityEngine.InputSystem.Controls.KeyControl key)
        {
            Press(key);
            InputSystem.Update();
        }

        void ReleaseAndUpdate(UnityEngine.InputSystem.Controls.KeyControl key)
        {
            Release(key);
            InputSystem.Update();
        }

        [Test]
        public void PressDeliversStartedPerformedCanceled()
        {
            Publish("Gameplay/Confirm", "gameplay");
            leases.Acquire(InputSupportAsset.Gameplay).AddTo(usage);
            InputSystem.Update();

            PressAndUpdate(keyboard.enterKey);
            ReleaseAndUpdate(keyboard.enterKey);
            Assert.That(log, Is.EqualTo(new[] { "gameplay Started", "gameplay Performed", "gameplay Canceled" }));
        }

        [Test]
        public void MapsAreEnabledOnACopyNotOnTheSourceAsset()
        {
            leases.Acquire(InputSupportAsset.Gameplay);
            Assert.That(source.FindAction("Gameplay/Fire").enabled, Is.False);
            Assert.That(leases.Find("Gameplay/Fire").enabled, Is.True);
        }

        [Test]
        public void UnknownMapCannotBeAcquired()
        {
            Assert.Throws<ArgumentException>(() => leases.Acquire("Missing"));
        }

        [Test]
        public void ReleasingTheLastLeaseDisablesTheMap()
        {
            IDisposable first = leases.Acquire(InputSupportAsset.Gameplay);
            IDisposable second = leases.Acquire(InputSupportAsset.Gameplay);
            first.Dispose();
            Assert.That(leases.IsActive(InputSupportAsset.Gameplay), Is.True);
            second.Dispose();
            Assert.That(leases.IsActive(InputSupportAsset.Gameplay), Is.False);
            Assert.That(leases.Find("Gameplay/Fire").enabled, Is.False);
        }

        [Test]
        public void KeyHeldBeforeAcquireIsIgnoredUntilReleasedThenPressWorks()
        {
            // Gameplay の Charge（Value）が同じキーを持つので、Enable の次の Update に Fire の初期通知も出る。
            Publish("Gameplay/Fire", "fire");
            Publish("Gameplay/Charge", "charge");
            Press(keyboard.spaceKey);
            leases.Acquire(InputSupportAsset.Gameplay).AddTo(usage);
            InputSystem.Update();
            Assert.That(log, Is.Empty, "貸出より前から押していたキーの初期通知は流さない");

            ReleaseAndUpdate(keyboard.spaceKey);
            PressAndUpdate(keyboard.spaceKey);
            Assert.That(log, Does.Contain("fire Started"), "離してから押し直せば届く");
        }

        [Test]
        public void KeyPressedAfterAcquireIsDelivered()
        {
            // 未確認の境界: Enable の直後（最初の Update より前）に押したキーは、初期通知と区別されて届くはず。
            Publish("Gameplay/Fire", "fire");
            leases.Acquire(InputSupportAsset.Gameplay).AddTo(usage);
            PressAndUpdate(keyboard.spaceKey);
            Assert.That(log, Does.Contain("fire Started"));
        }

        [Test]
        public void ExclusiveSuspendsSharedMapAndRestoresIt()
        {
            Publish("Gameplay/Fire", "fire");
            Publish("Menu/Cancel", "cancel");
            leases.Acquire(InputSupportAsset.Gameplay).AddTo(usage);
            IDisposable menu = leases.AcquireExclusive(InputSupportAsset.Menu);
            InputSystem.Update();

            PressAndUpdate(keyboard.spaceKey);
            ReleaseAndUpdate(keyboard.spaceKey);
            Assert.That(log, Is.Empty, "排他の間、Gameplay は一時停止");
            PressAndUpdate(keyboard.escapeKey);
            ReleaseAndUpdate(keyboard.escapeKey);
            Assert.That(log, Does.Contain("cancel Started"));

            log.Clear();
            menu.Dispose();
            InputSystem.Update();
            PressAndUpdate(keyboard.spaceKey);
            Assert.That(log, Does.Contain("fire Started"), "排他を返すと Gameplay が再開する");
        }

        [Test]
        public void KeyHeldWhileSuspendedIsIgnoredAfterResume()
        {
            Publish("Gameplay/Fire", "fire");
            leases.Acquire(InputSupportAsset.Gameplay).AddTo(usage);
            IDisposable menu = leases.AcquireExclusive(InputSupportAsset.Menu);
            Press(keyboard.spaceKey);
            InputSystem.Update();

            menu.Dispose();
            InputSystem.Update();
            Assert.That(log, Is.Empty, "一時停止中から押していたキーは、再開しても初期状態として捨てる");

            ReleaseAndUpdate(keyboard.spaceKey);
            PressAndUpdate(keyboard.spaceKey);
            Assert.That(log, Does.Contain("fire Started"));
        }

        [Test]
        public void HigherMapReceivesTheSharedKeyAndLowerMapDoesNot()
        {
            Publish("Gameplay/Confirm", "gameplay");
            Publish("Menu/Confirm", "menu");
            leases.Acquire(InputSupportAsset.Gameplay).AddTo(usage);
            leases.Acquire(InputSupportAsset.Menu).AddTo(usage);
            InputSystem.Update();

            PressAndUpdate(keyboard.enterKey);
            ReleaseAndUpdate(keyboard.enterKey);
            Assert.That(log, Is.EqualTo(new[] { "menu Started", "menu Performed", "menu Canceled" }));
        }

        [Test]
        public void UnsharedKeysStillReachTheLowerMap()
        {
            Publish("Gameplay/Fire", "fire");
            leases.Acquire(InputSupportAsset.Gameplay).AddTo(usage);
            leases.Acquire(InputSupportAsset.Menu).AddTo(usage);
            InputSystem.Update();

            PressAndUpdate(keyboard.spaceKey);
            Assert.That(log, Does.Contain("fire Started"), "案B: 重なるキーだけが上位へ行く");
        }

        [Test]
        public void PressOwnershipStaysUntilRelease()
        {
            Publish("Gameplay/Confirm", "gameplay");
            Publish("Menu/Confirm", "menu");
            leases.Acquire(InputSupportAsset.Gameplay).AddTo(usage);
            IDisposable menu = leases.Acquire(InputSupportAsset.Menu);
            InputSystem.Update();

            PressAndUpdate(keyboard.enterKey);
            menu.Dispose();
            ReleaseAndUpdate(keyboard.enterKey);
            Assert.That(log, Does.Not.Contain("gameplay Started").And.Not.Contain("gameplay Canceled"), "押している間に上位が外れても、その押下は上位のもの");

            log.Clear();
            PressAndUpdate(keyboard.enterKey);
            Assert.That(log, Does.Contain("gameplay Started"), "押し直せば下位へ届く");
        }

        sealed class SwitchFilter : IInputPressFilter
        {
            public bool Block;
            public bool Blocks(InputAction action, InputAction.CallbackContext context) => Block;
        }

        [Test]
        public void FilterDecidesAtPressAndHoldsUntilRelease()
        {
            var filter = new SwitchFilter { Block = true };
            leases.AddFilter(filter).AddTo(usage);
            Publish("Gameplay/Confirm", "gameplay");
            leases.Acquire(InputSupportAsset.Gameplay).AddTo(usage);
            InputSystem.Update();

            PressAndUpdate(keyboard.enterKey);
            filter.Block = false;
            ReleaseAndUpdate(keyboard.enterKey);
            Assert.That(log, Is.Empty, "止めた押下は、離しの通知も通さない");

            PressAndUpdate(keyboard.enterKey);
            Assert.That(log, Does.Contain("gameplay Started"), "次の押下からは通る");
        }

        [Test]
        public void RemovedFilterNoLongerBlocks()
        {
            IDisposable handle = leases.AddFilter(new SwitchFilter { Block = true });
            Publish("Gameplay/Confirm", "gameplay");
            leases.Acquire(InputSupportAsset.Gameplay).AddTo(usage);
            handle.Dispose();
            InputSystem.Update();

            PressAndUpdate(keyboard.enterKey);
            Assert.That(log, Does.Contain("gameplay Started"));
        }

        [Test]
        public void DisposingUsageUnsubscribesBeforeDisablingSoNoCanceledReachesIt()
        {
            // 購読を先に、貸出を最後に登録する。UsageLifetime は登録順に解除するので、購読の解除 → Disable の順になる（実験 E3）。
            Publish("Gameplay/Confirm", "gameplay");
            leases.Acquire(InputSupportAsset.Gameplay).AddTo(usage);
            InputSystem.Update();
            PressAndUpdate(keyboard.enterKey);
            log.Clear();

            usage.Dispose();
            Assert.That(log, Is.Empty);
        }

        [Test]
        public void TwoSubscribersOfTheSameActionSeeTheSameStream()
        {
            var second = new List<string>();
            Publish("Gameplay/Confirm", "first");
            leases.Subscribe(leases.Find("Gameplay/Confirm"), (phase, _) => second.Add("second " + phase));
            leases.Acquire(InputSupportAsset.Gameplay).AddTo(usage);
            InputSystem.Update();

            PressAndUpdate(keyboard.enterKey);
            ReleaseAndUpdate(keyboard.enterKey);
            Assert.That(second, Is.EqualTo(new[] { "second Started", "second Performed", "second Canceled" }));
            Assert.That(log, Is.EqualTo(new[] { "first Started", "first Performed", "first Canceled" }));
        }

        [Test]
        public void SubscriberRemovedDuringDeliveryDoesNotReceiveThatNotification()
        {
            var received = new List<string>();
            IDisposable secondHandle = null;
            InputAction confirm = leases.Find("Gameplay/Confirm");
            leases.Subscribe(confirm, (phase, _) =>
            {
                received.Add("first " + phase);
                secondHandle?.Dispose();
            });
            secondHandle = leases.Subscribe(confirm, (phase, _) => received.Add("second " + phase));
            leases.Acquire(InputSupportAsset.Gameplay).AddTo(usage);
            InputSystem.Update();

            PressAndUpdate(keyboard.enterKey);
            Assert.That(received, Is.EqualTo(new[] { "first Started", "first Performed" }));
        }

        [Test]
        public void SubscriberAddedDuringDeliveryMissesThatNotificationButReceivesTheNext()
        {
            var received = new List<string>();
            IDisposable thirdHandle = null;
            InputAction confirm = leases.Find("Gameplay/Confirm");
            leases.Subscribe(confirm, (phase, _) =>
            {
                received.Add("first " + phase);
                thirdHandle ??= leases.Subscribe(confirm, (nextPhase, nextContext) => received.Add("third " + nextPhase));
            });
            leases.Acquire(InputSupportAsset.Gameplay).AddTo(usage);
            InputSystem.Update();

            PressAndUpdate(keyboard.enterKey);
            Assert.That(received, Is.EqualTo(new[] { "first Started", "first Performed", "third Performed" }));
            thirdHandle.Dispose();
        }

        [Test]
        public void LateSubscriberDoesNotReceiveCanceledWithoutAPress()
        {
            Publish("Gameplay/Confirm", "first");
            leases.Acquire(InputSupportAsset.Gameplay).AddTo(usage);
            InputSystem.Update();
            PressAndUpdate(keyboard.enterKey);

            var late = new List<string>();
            leases.Subscribe(leases.Find("Gameplay/Confirm"), (phase, _) => late.Add(phase.ToString()));
            ReleaseAndUpdate(keyboard.enterKey);
            Assert.That(late, Is.Empty, "押下を受けていない購読者に、離しだけは届けない");
        }

        [Test]
        public void ReleasingTheHigherMapInsideItsOwnCallbackDoesNotLeakToTheLowerMap()
        {
            // 下位の Map を後から借りる（Action の購読順で下位が後になる）。上位が自分のコールバックで貸出を返しても、同じ押下は下位へ流れない。
            IDisposable menuLease = null;
            leases.Subscribe(leases.Find("Menu/Confirm"), (phase, _) =>
            {
                if (phase == InputPhase.Started) menuLease.Dispose();
            });
            Publish("Gameplay/Confirm", "gameplay");
            menuLease = leases.Acquire(InputSupportAsset.Menu);
            leases.Acquire(InputSupportAsset.Gameplay).AddTo(usage);
            InputSystem.Update();

            PressAndUpdate(keyboard.enterKey);
            ReleaseAndUpdate(keyboard.enterKey);
            Assert.That(log, Is.Empty);
            Assert.That(leases.IsActive(InputSupportAsset.Menu), Is.False, "返却は更新の後に反映される");
        }

        [Test]
        public void PassThroughPressBlockedOnceIsNotBlockedForever()
        {
            var filter = new SwitchFilter { Block = true };
            leases.AddFilter(filter).AddTo(usage);
            Publish("Gameplay/Raw", "raw");
            leases.Acquire(InputSupportAsset.Gameplay).AddTo(usage);
            InputSystem.Update();

            PressAndUpdate(keyboard.f1Key);
            ReleaseAndUpdate(keyboard.f1Key);
            Assert.That(log, Is.Empty);

            filter.Block = false;
            PressAndUpdate(keyboard.f1Key);
            Assert.That(log, Does.Contain("raw Performed"), "PassThrough は通知ごとに判定する");
        }

        [Test]
        public void ResumeRequestedInsideACallbackStillDropsTheHeldKey()
        {
            Publish("Gameplay/Fire", "fire");
            Publish("Menu/Cancel", "cancel");
            leases.Acquire(InputSupportAsset.Gameplay).AddTo(usage);
            IDisposable menu = leases.AcquireExclusive(InputSupportAsset.Menu);
            InputSystem.Update();
            Press(keyboard.spaceKey);
            // 押している間に、入力のコールバックの中で排他を返す。
            leases.Subscribe(leases.Find("Menu/Cancel"), (phase, _) =>
            {
                if (phase == InputPhase.Started) menu.Dispose();
            });
            PressAndUpdate(keyboard.escapeKey);
            InputSystem.Update();

            Assert.That(log, Does.Not.Contain("fire Started"), "再開時に押しっぱなしだったキーは初期状態として捨てる");
        }

        [Test]
        public void ChangingLeasesInsideTheCanceledOfADisabledMapKeepsExclusiveSingle()
        {
            leases.Acquire(InputSupportAsset.Gameplay);
            Press(keyboard.spaceKey);
            InputSystem.Update();
            // 押している Gameplay を止めると、Charge の canceled が同期で出る。その中でさらに排他を借りる。
            leases.Find("Gameplay/Charge").canceled += _ =>
            {
                if (!leases.IsActive("Pause")) leases.AcquireExclusive("Pause");
            };

            leases.AcquireExclusive(InputSupportAsset.Menu);
            Assert.That(leases.IsActive("Pause"), Is.True);
            Assert.That(leases.IsActive(InputSupportAsset.Menu), Is.False, "排他は最後に借りた1つだけ");
            Assert.That(leases.IsActive(InputSupportAsset.Gameplay), Is.False);
        }

        [Test]
        public void LeasesCreatedInsideAnInputCallbackWaitForTheUpdateToEnd()
        {
            InputMapLeases inner = null;
            bool activeInsideCallback = true;
            leases.Acquire(InputSupportAsset.Gameplay);
            leases.Find("Gameplay/Fire").started += _ =>
            {
                inner = new InputMapLeases(source);
                inner.Acquire(InputSupportAsset.Gameplay);
                activeInsideCallback = inner.IsActive(InputSupportAsset.Gameplay);
            };
            Press(keyboard.spaceKey);
            Assert.That(inner, Is.Not.Null);
            Assert.That(activeInsideCallback, Is.False, "更新の途中では有効にしない");
            Assert.That(inner.IsActive(InputSupportAsset.Gameplay), Is.True, "更新が終わったら有効になる");
            inner.Dispose();
        }

        [Test]
        public void DisposeDisablesAndDestroysTheCopy()
        {
            InputAction fire = leases.Find("Gameplay/Fire");
            leases.Acquire(InputSupportAsset.Gameplay);
            leases.Dispose();
            Assert.That(fire.enabled, Is.False);
            Assert.Throws<ObjectDisposedException>(() => leases.Acquire(InputSupportAsset.Gameplay));
        }
    }
}
