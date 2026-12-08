using NUnit.Framework;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DIecast.Tests.InputExperiments
{
    /// <summary>
    /// UI を押したクリックが、Map に bind した Action にも届くか（貫通）を、実際の EventSystem と
    /// InputSystemUIInputModule で測る。InputTestFixture は使わず、実際のプレイヤーループで入力を更新する。
    /// UI 側の受け手は IPointerClickHandler で、ObservableEventTrigger と同じ EventSystem の受け口を使う。
    /// </summary>
    public class PointerUiExperiments
    {
        GameObject eventSystemObject;
        GameObject canvasObject;
        Mouse mouse;
        InputActionMap map;
        InputSystemUIInputModule module;
        ClickProbe probe;
        readonly List<string> overUiAtCallback = new();
        readonly List<string> raycastAtCallback = new();
        readonly List<string> raycastAllAtCallback = new();
        int gameplayClicks;
        InputSettings.BackgroundBehavior previousBackground;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // NUnit は同じインスタンスを全テストで使い回すので、前のテストの回数を持ち越さない。
            gameplayClicks = 0;
            overUiAtCallback.Clear();
            raycastAtCallback.Clear();
            raycastAllAtCallback.Clear();
            previousBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            mouse = InputSystem.AddDevice<Mouse>("ExperimentMouse");

            eventSystemObject = new GameObject("EventSystem");
            eventSystemObject.SetActive(false);
            eventSystemObject.AddComponent<EventSystem>();
            module = eventSystemObject.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
            eventSystemObject.SetActive(true);

            canvasObject = new GameObject("Canvas", typeof(Canvas), typeof(GraphicRaycaster));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var target = new GameObject("Target", typeof(RectTransform), typeof(Image), typeof(ClickProbe));
            target.transform.SetParent(canvasObject.transform, false);
            var rect = (RectTransform)target.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            probe = target.GetComponent<ClickProbe>();

            // Gameplay Map: UI の上かどうかを知らずに、左ボタンを直接 bind した Action（貫通の再現）。
            map = new InputActionMap("Gameplay");
            InputAction click = map.AddAction("Click", InputActionType.Button, "<Mouse>/leftButton");
            click.performed += _ =>
            {
                gameplayClicks++;
                overUiAtCallback.Add(EventSystem.current.IsPointerOverGameObject().ToString());
                raycastAtCallback.Add(DescribeLastRaycast());
                raycastAllAtCallback.Add(DescribeRaycastAll());
            };
            map.Enable();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            map.Dispose();
            Object.Destroy(canvasObject);
            Object.Destroy(eventSystemObject);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            InputSystem.settings.backgroundBehavior = previousBackground;
            yield return null;
        }

        void Queue(Vector2 position, bool leftDown)
        {
            var state = new MouseState { position = position };
            if (leftDown) state = state.WithButton(MouseButton.Left);
            InputSystem.QueueStateEvent(mouse, state);
        }

        // GetLastRaycastResult は記憶による名前なので、無ければ「なし」と記録するだけにして、コンパイルは守る。
        string DescribeLastRaycast()
        {
            MethodInfo method = typeof(InputSystemUIInputModule).GetMethod("GetLastRaycastResult", new[] { typeof(int) });
            if (method == null) return "GetLastRaycastResult なし";
            var parts = new List<string>();
            foreach (int pointerId in new[] { mouse.deviceId, 0, -1 })
            {
                try
                {
                    var result = (RaycastResult)method.Invoke(module, new object[] { pointerId });
                    parts.Add(pointerId + "=>" + (result.gameObject ? result.gameObject.name : "null"));
                }
                catch (System.Exception exception) { parts.Add(pointerId + "=>例外 " + exception.GetType().Name); }
            }
            return string.Join(" ", parts);
        }

        // callback 内の「いま」の位置で UI を直接判定する。IsPointerOverGameObject と違い、前フレームの状態に頼らない。
        string DescribeRaycastAll()
        {
            var results = new List<RaycastResult>();
            var pointer = new PointerEventData(EventSystem.current) { position = mouse.position.ReadValue() };
            EventSystem.current.RaycastAll(pointer, results);
            return results.Count == 0 ? "なし" : results[0].gameObject.name;
        }

        Vector2 Center => new(Mathf.Max(1, Screen.width) / 2f, Mathf.Max(1, Screen.height) / 2f);

        IEnumerator Click(Vector2 position, bool hoverFirst)
        {
            if (hoverFirst)
            {
                Queue(position, false);
                yield return null;
                yield return null;
            }
            Queue(position, true);
            yield return null;
            Queue(position, false);
            yield return null;
            yield return null;
        }

        // E7: UI の上で、先にホバーしてからクリック（通常の操作）。UI と Gameplay の Action の両方が反応するか。
        [UnityTest]
        public IEnumerator E7_ClickOverUiReachesBothPaths()
        {
            Observations.Write("E7 Screen", Screen.width + "x" + Screen.height);
            yield return Click(Center, hoverFirst: true);
            Observations.Write("E7 UI の受け手（IPointerClickHandler）の回数", probe.Clicks);
            Observations.Write("E7 Gameplay Action（<Mouse>/leftButton）の回数", gameplayClicks);
            Observations.Write("E7 callback 内の IsPointerOverGameObject()", string.Join(",", overUiAtCallback));
            Observations.Write("E7 callback 内の GetLastRaycastResult", string.Join(" | ", raycastAtCallback));
            Observations.Write("E7 callback 内の RaycastAll（先頭）", string.Join(",", raycastAllAtCallback));
            Observations.Write("E7 callback 後（落ち着いた後）の IsPointerOverGameObject()", EventSystem.current.IsPointerOverGameObject());
        }

        // E8: ホバーなしで、移動とクリックを同じフレームに行う。callback 内の UI 判定が前フレームの状態か（警告の根拠）。
        [UnityTest]
        public IEnumerator E8_SameFrameMoveAndClickShowsStaleUiState()
        {
            yield return Click(Center, hoverFirst: false);
            Observations.Write("E8 UI の受け手の回数", probe.Clicks);
            Observations.Write("E8 Gameplay Action の回数", gameplayClicks);
            Observations.Write("E8 callback 内の IsPointerOverGameObject()（false なら前フレームの状態）", string.Join(",", overUiAtCallback));
            Observations.Write("E8 callback 内の GetLastRaycastResult", string.Join(" | ", raycastAtCallback));
            Observations.Write("E8 callback 内の RaycastAll（先頭）", string.Join(",", raycastAllAtCallback));
        }

        // E9: UI が無い場所では UI 側が反応せず、Gameplay だけが反応する（基準値）。
        [UnityTest]
        public IEnumerator E9_ClickWithoutUiReachesGameplayOnly()
        {
            probe.gameObject.SetActive(false);
            yield return null;
            yield return Click(Center, hoverFirst: true);
            Observations.Write("E9 UI の受け手の回数", probe.Clicks);
            Observations.Write("E9 Gameplay Action の回数", gameplayClicks);
            Observations.Write("E9 callback 内の RaycastAll（先頭）", string.Join(",", raycastAllAtCallback));
        }

        // E10: 公開 API の存在確認。GetLastRaycastResult など、ガード演算子の候補が実在するか。
        [Test]
        public void E10_ModuleRaycastApiSurface()
        {
            foreach (MethodInfo method in typeof(InputSystemUIInputModule).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (method.Name.Contains("Raycast") || method.Name.Contains("Pointer") || method.Name.Contains("Hover"))
                    Observations.Write("E10 InputSystemUIInputModule." + method.Name, method.ToString());
            }
        }
    }
}
