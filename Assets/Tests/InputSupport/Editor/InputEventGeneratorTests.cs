using DIecast.Editor.InputSystem;
using DIecast.Events;
using NUnit.Framework;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DIecast.Tests.InputSupport.Editor
{
    public class InputEventGeneratorTests
    {
        InputActionAsset asset;

        [SetUp]
        public void SetUp()
        {
            asset = ScriptableObject.CreateInstance<InputActionAsset>();
            InputActionMap gameplay = asset.AddActionMap("Gameplay");
            gameplay.AddAction("Confirm", InputActionType.Button, "<Keyboard>/enter");
            gameplay.AddAction("Aim Speed", InputActionType.Value, expectedControlLayout: "Axis").AddBinding("<Gamepad>/rightTrigger");
            gameplay.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2").AddBinding("<Gamepad>/leftStick");
            gameplay.AddAction("Raw", InputActionType.PassThrough, "<Keyboard>/f1");
            gameplay.AddAction("Untyped", InputActionType.Value, "<Keyboard>/f2");
            InputActionMap menu = asset.AddActionMap("main-menu");
            menu.AddAction("Confirm", InputActionType.Button, "<Keyboard>/enter");
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(asset);

        [Test]
        public void GeneratesOneEventPerSupportedAction()
        {
            InputEventGenerator.Result result = InputEventGenerator.Build(asset, "Sample", "Game.Input");
            Assert.That(result.EventTypes, Is.EquivalentTo(new[]
            {
                "GameplayConfirmInputEvent", "GameplayAimSpeedInputEvent", "GameplayMoveInputEvent", "MainMenuConfirmInputEvent",
            }));
        }

        [Test]
        public void ValueTypesFollowExpectedControlType()
        {
            string source = InputEventGenerator.Build(asset, "Sample", "Game.Input").Source;
            Assert.That(source, Does.Contain("public record GameplayConfirmInputEvent(InputPhase Phase) : EventObject;"));
            Assert.That(source, Does.Contain("public record GameplayAimSpeedInputEvent(InputPhase Phase, float Value) : EventObject;"));
            Assert.That(source, Does.Contain("public record GameplayMoveInputEvent(InputPhase Phase, Vector2 Value) : EventObject;"));
            Assert.That(source, Does.Contain("input.ReadValue<Vector2>()"));
        }

        [Test]
        public void PassThroughAndUntypedValueAreSkippedWithWarnings()
        {
            InputEventGenerator.Result result = InputEventGenerator.Build(asset, "Sample", "Game.Input");
            Assert.That(result.Warnings.Any(warning => warning.StartsWith("Gameplay/Raw")), Is.True);
            Assert.That(result.Warnings.Any(warning => warning.StartsWith("Gameplay/Untyped")), Is.True);
        }

        [Test]
        public void GeneratorReportsBindingsSharedByTwoMaps()
        {
            var warnings = InputEventGenerator.Build(asset, "Sample", "Game.Input").Warnings;
            Assert.That(warnings.Count(warning =>
                warning.Contains("Gameplay") && warning.Contains("main-menu") && warning.Contains("<Keyboard>/enter")), Is.EqualTo(1));
        }

        [Test]
        public void GeneratesInstallerBridgeAndScopeType()
        {
            string source = InputEventGenerator.Build(asset, "Sample", "Game.Input").Source;
            Assert.That(source, Does.Contain("namespace Game.Input"));
            Assert.That(source, Does.Contain("class SampleInputEventInstaller : IInstaller"));
            Assert.That(source, Does.Contain("builder.RegisterEvent<GameplayMoveInputEvent>();"));
            Assert.That(source, Does.Contain("class SampleInputBridge : MonoBehaviour, ISubscriberComponent"));
            Assert.That(source, Does.Contain("leases.Find(\"main-menu/Confirm\")"));
            Assert.That(source, Does.Contain("class SampleInputLifetime : InputSystemLifetime"));
        }

        [Test]
        public void MonoBehavioursAndScopeTypeAreInSeparateFilesNamedAfterTheType()
        {
            var files = InputEventGenerator.Build(asset, "Sample", "Game.Input").Files;
            Assert.That(files.Keys, Is.EquivalentTo(new[] { "InputEvents.cs", "InputBridge.cs", "InputLifetime.cs" }));
            Assert.That(files["InputBridge.cs"], Does.Contain("class SampleInputBridge").And.Not.Contain("class SampleInputLifetime"));
            Assert.That(files["InputLifetime.cs"], Does.Contain("class SampleInputLifetime").And.Not.Contain("class SampleInputBridge"));
        }

        [Test]
        public void EmptyNamespaceGeneratesGlobalTypes()
        {
            string source = InputEventGenerator.Build(asset, "Sample", string.Empty).Source;
            Assert.That(source, Does.Not.Contain("namespace "));
        }

        [TestCase("main-menu", "MainMenu")]
        [TestCase("Aim Speed", "AimSpeed")]
        [TestCase("2ndPlayer", "_2ndPlayer")]
        [TestCase("Confirm", "Confirm")]
        public void IdentifierMakesPascalCaseNames(string name, string expected)
        {
            Assert.That(InputEventGenerator.Identifier(name), Is.EqualTo(expected));
        }

        [Test]
        public void OverlapFindsSameKeyInTwoMapsAndOrdersByPriority()
        {
            InputMapPriority priority = InputMapPriority.Create("main-menu", "Gameplay");
            var overlaps = InputBindingOverlap.Find(asset, priority);
            Assert.That(overlaps.Count, Is.EqualTo(1));
            Assert.That(overlaps[0].HigherMap, Is.EqualTo("main-menu"));
            Assert.That(overlaps[0].LowerMap, Is.EqualTo("Gameplay"));
            Assert.That(overlaps[0].IsTied, Is.False);
            Object.DestroyImmediate(priority);
        }

        [Test]
        public void OverlapWithoutPriorityIsTied()
        {
            var overlaps = InputBindingOverlap.Find(asset, null);
            Assert.That(overlaps.Count, Is.EqualTo(1));
            Assert.That(overlaps[0].IsTied, Is.True);
        }

        // .inputactions は JSON なので、Map 名・Action 名に引用符や改行を書ける。名前が文字列リテラルを抜けて、コードとして読まれてはいけない。
        [Test]
        public void NamesAreEscapedInsideTheStringLiteral()
        {
            InputActionMap hostile = asset.AddActionMap("Evil");
            hostile.AddAction("A\"); Injected(); x", InputActionType.Button, "<Keyboard>/f5");
            hostile.AddAction("Back\\slash\nLine", InputActionType.Button, "<Keyboard>/f6");

            string source = InputEventGenerator.Build(asset, "Sample", "Game.Input").Source;

            Assert.That(source, Does.Contain("leases.Find(\"Evil/A\\\"); Injected(); x\")"));
            Assert.That(source, Does.Contain("leases.Find(\"Evil/Back\\\\slash\\nLine\")"));
            Assert.That(source, Does.Not.Contain("Find(\"Evil/A\"); Injected(); x"));
            Assert.That(source, Does.Not.Contain("slash\nLine"));
        }

        [Test]
        public void ActionsThatBecomeTheSameIdentifierAreSkippedWithAWarning()
        {
            InputActionMap first = asset.AddActionMap("A B");
            first.AddAction("C", InputActionType.Button, "<Keyboard>/f7");
            InputActionMap second = asset.AddActionMap("A");
            second.AddAction("B C", InputActionType.Button, "<Keyboard>/f8");

            InputEventGenerator.Result result = InputEventGenerator.Build(asset, "Sample", "Game.Input");

            Assert.That(result.EventTypes.Count(type => type == "ABCInputEvent"), Is.EqualTo(1));
            Assert.That(result.Warnings.Any(warning => warning.Contains("SPELS0093") && warning.Contains("A/B C")), Is.True);
        }

        [Test]
        public void GeneratedFilesStartWithTheOwnershipMarker()
        {
            foreach (string content in InputEventGenerator.Build(asset, "Sample", "Game.Input").Files.Values)
                Assert.That(content, Does.Contain(InputEventGenerator.GeneratedMarker));
        }

        // 1.1.1 以前は日本語の印だった。更新後も、既に生成されたファイルを生成器の所有物として作り直せることを守る。
        [TestCase("// Generated by the SPELs-DIecast Input System integration from an .inputactions asset.", true)]
        [TestCase("// SPELs-DIecast の Input System 連携が .inputactions から生成した。", true)]
        [TestCase("// my own file", false)]
        public void OwnershipMarkerIsRecognizedInCurrentAndLegacyForms(string firstLine, bool expected)
        {
            string assetPath = "Temp/SpelsMarkerTest.cs";
            string fullPath = System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Directory.GetParent(Application.dataPath).FullName, assetPath));
            System.IO.File.WriteAllText(fullPath, "// <auto-generated>\n" + firstLine + " rest\n");
            try { Assert.That(InputEventGeneratorMenu.IsGeneratedFile(assetPath), Is.EqualTo(expected)); }
            finally { System.IO.File.Delete(fullPath); }
        }
    }
}
