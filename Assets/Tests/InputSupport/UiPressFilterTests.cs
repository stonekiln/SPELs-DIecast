#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using DIecast.Events;
using DIecast.Lifetimes;
using NUnit.Framework;
using R3;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DIecast.Tests.InputSupport
{
    /// <summary>UI の上で始まったクリックが、Map の Action に貫通しないことを確かめる。RaycastAll を使うので、実際の Canvas と EventSystem を置く。</summary>
    public class UiPressFilterTests : InputTestFixture
    {
        GameObject eventSystem;
        GameObject canvas;
        Mouse mouse;
        InputActionAsset source;
        InputMapLeases leases;
        EventPort<TestInputEvent> port;
        UsageLifetime usage;
        readonly List<string> log = new();

        public override void Setup()
        {
            base.Setup();
            mouse = InputSystem.AddDevice<Mouse>();
            eventSystem = new GameObject("EventSystem", typeof(EventSystem));
            canvas = new GameObject("Canvas", typeof(Canvas), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

            source = ScriptableObject.CreateInstance<InputActionAsset>();
            source.AddActionMap("Pointer").AddAction("Click", InputActionType.Button, "<Mouse>/leftButton");
            leases = new InputMapLeases(source);
            port = new EventPort<TestInputEvent>();
            usage = new UsageLifetime();
            log.Clear();
            port.Subscribe(received => log.Add(received.Name + " " + received.Phase));
            InputActionBridge.Publish(leases, leases.Find("Pointer/Click"), port, (phase, _) => new TestInputEvent("click", phase)).AddTo(usage);
            leases.Acquire("Pointer").AddTo(usage);
            InputSystem.Update();
        }

        public override void TearDown()
        {
            usage.Dispose();
            leases.Dispose();
            Object.DestroyImmediate(source);
            Object.DestroyImmediate(canvas);
            Object.DestroyImmediate(eventSystem);
            base.TearDown();
        }

        GameObject AddFullScreenPanel(bool interactive)
        {
            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(canvas.transform, false);
            var rect = (RectTransform)panel.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            if (interactive) panel.AddComponent<ClickTarget>();
            Canvas.ForceUpdateCanvases();
            return panel;
        }

        // 作った直後の Canvas は当たり判定に出ないので、フレームを進めてから押す。
        IEnumerator Click()
        {
            yield return null;
            Set(mouse.position, new Vector2(Mathf.Max(1, Screen.width) / 2f, Mathf.Max(1, Screen.height) / 2f));
            Press(mouse.leftButton);
            InputSystem.Update();
            yield return null;
            Release(mouse.leftButton);
            InputSystem.Update();
            yield return null;
        }

        [UnityTest]
        public IEnumerator WithoutFilterTheClickReachesTheActionThroughUi()
        {
            AddFullScreenPanel(interactive: true);
            yield return Click();
            Assert.That(log, Does.Contain("click Started"), "貫通の再現（フィルターなし）");
        }

        [UnityTest]
        public IEnumerator ClickStartedOnInteractiveUiIsBlocked()
        {
            AddFullScreenPanel(interactive: true);
            leases.AddFilter(new UiPressFilter()).AddTo(usage);
            yield return Click();
            Assert.That(log, Is.Empty);
        }

        [UnityTest]
        public IEnumerator FilterStillBlocksUiAfterTheEventSystemIsRecreated()
        {
            AddFullScreenPanel(interactive: true);
            leases.AddFilter(new UiPressFilter()).AddTo(usage);
            yield return Click();
            Assert.That(log, Is.Empty);

            // フィルターは PointerEventData を持ち回すので、EventSystem が作り直されても新しい方で判定する。
            Object.DestroyImmediate(eventSystem);
            eventSystem = new GameObject("EventSystem", typeof(EventSystem));
            yield return Click();
            Assert.That(log, Is.Empty);
        }

        [UnityTest]
        public IEnumerator PassiveBackgroundIsIgnoredWhenOnlyInteractive()
        {
            AddFullScreenPanel(interactive: false);
            leases.AddFilter(new UiPressFilter(onlyInteractive: true)).AddTo(usage);
            yield return Click();
            Assert.That(log, Does.Contain("click Started"));
        }

        [UnityTest]
        public IEnumerator PassiveBackgroundBlocksWhenNotOnlyInteractive()
        {
            AddFullScreenPanel(interactive: false);
            leases.AddFilter(new UiPressFilter(onlyInteractive: false)).AddTo(usage);
            yield return Click();
            Assert.That(log, Is.Empty);
        }

        [UnityTest]
        public IEnumerator ClickOnEmptyScreenPasses()
        {
            leases.AddFilter(new UiPressFilter()).AddTo(usage);
            yield return Click();
            Assert.That(log, Does.Contain("click Started"));
        }
    }
}
