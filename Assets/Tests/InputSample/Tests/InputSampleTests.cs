#if UNITY_EDITOR
using NUnit.Framework;
using System;
using System.Collections;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DIecast.Tests.InputSample
{
    /// <summary>デモシーンを実際に読み込み、仮想キーボードで操作する。</summary>
    public sealed class InputSampleTests : InputTestFixture
    {
        const string ScenePath = "Assets/Tests/InputSample/InputDemo.unity";

        Keyboard keyboard;
        Scene scene;
        InputMapLender lender;
        InputDemoPlayer player;

        IEnumerator LoadDemo()
        {
            keyboard = InputSystem.AddDevice<Keyboard>();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
            scene = SceneManager.GetSceneByPath(ScenePath);
            yield return null;
            lender = Object.FindFirstObjectByType<InputMapLender>();
            player = Object.FindFirstObjectByType<InputDemoPlayer>();
            Assert.That((bool)lender, Is.True, "貸し手がありません。");
            Assert.That((bool)player, Is.True, "Player がありません。");
        }

        [UnityTearDown]
        public IEnumerator UnloadDemo()
        {
            if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            yield return null;
        }

        // シーンを読み込んだ後の入力は、Press の中ではなく次のフレームで処理されることがあるので、毎回待つ。
        IEnumerator Down(KeyControl key)
        {
            Press(key);
            yield return null;
        }

        IEnumerator Up(KeyControl key)
        {
            Release(key);
            yield return null;
        }

        IEnumerator Tap(KeyControl key)
        {
            yield return Down(key);
            yield return Up(key);
        }

        [UnityTest]
        public IEnumerator PlacedChildBorrowsFromParentMold()
        {
            yield return LoadDemo();

            Assert.That(lender.IsEnabled("Gameplay"), Is.True);
            Assert.That(lender.IsEnabled("Menu"), Is.False);
            yield return Tap(keyboard.enterKey);
            Assert.That(player.AttackCount, Is.EqualTo(1));

            yield return Down(keyboard.wKey);
            Assert.That(player.Move, Is.EqualTo(Vector2.up));
            yield return Up(keyboard.wKey);
            Assert.That(player.Move, Is.EqualTo(Vector2.zero));
        }

        // 優先順位がない現状の記録。同じキーを bind した Map が両方有効なら、両方に届く。
        [UnityTest]
        public IEnumerator EnterReachesBothMapsWhileMenuIsOpen()
        {
            yield return LoadDemo();

            yield return Tap(keyboard.tabKey);
            InputDemoMenu menu = player.Menu;
            Assert.That(menu.IsOpen, Is.True);
            Assert.That(lender.IsEnabled("Gameplay"), Is.True);
            Assert.That(lender.IsEnabled("Menu"), Is.True);

            yield return Tap(keyboard.enterKey);
            Assert.That(menu.SubmitCount, Is.EqualTo(1));
            Assert.That(player.AttackCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ClosingMenuReturnsOnlyTheMenuMap()
        {
            yield return LoadDemo();

            yield return Tap(keyboard.tabKey);
            Assert.That(player.Menu.IsOpen, Is.True);
            yield return Tap(keyboard.escapeKey);

            Assert.That((bool)player.Menu, Is.False, "Menu が残っています。");
            Assert.That(lender.IsEnabled("Menu"), Is.False);
            Assert.That(lender.IsEnabled("Gameplay"), Is.True);

            // もう一度開ける。
            yield return Tap(keyboard.tabKey);
            Assert.That(player.Menu.IsOpen, Is.True);
            Assert.That(lender.IsEnabled("Menu"), Is.True);
        }

        [UnityTest]
        public IEnumerator MapStaysEnabledUntilTheLastBorrowerReturns()
        {
            yield return LoadDemo();

            IDisposable first = lender.Borrow("Menu");
            IDisposable second = lender.Borrow("Menu");
            first.Dispose();
            first.Dispose(); // 二重の返却は数えない。
            Assert.That(lender.IsEnabled("Menu"), Is.True);
            second.Dispose();
            Assert.That(lender.IsEnabled("Menu"), Is.False);
        }

        // 押下中のままシーンを閉じても、後始末の順でエラーにならない（エラーログはテストの失敗になる）。
        [UnityTest]
        public IEnumerator UnloadingWhileHeldDoesNotFail()
        {
            yield return LoadDemo();

            yield return Tap(keyboard.tabKey);
            yield return Down(keyboard.wKey);
            Assert.That(player.Move, Is.EqualTo(Vector2.up));
            yield return SceneManager.UnloadSceneAsync(scene);
            yield return null;
            yield return Up(keyboard.wKey);
        }
    }
}
#endif
