using System;
using DIecast.Editor.Json;
using DIecast.Editor.Settings;
using NUnit.Framework;

namespace DIecast.Editor
{
    public sealed class JsonTextTests
    {
        // 設定ファイルは人も書き換える。読んで書き戻すだけで、順番・数値の表記・日本語が変わらないこと。
        [Test]
        public void RoundTripKeepsOrderNumbersAndText()
        {
            const string text = "{\n    \"z\": 1.50,\n    \"a\": [\n        true,\n        null,\n        -2e+3\n    ],\n    \"名前\": \"体力ゲージ𠮷 \\\"x\\\"\\n\",\n    \"empty\": {},\n    \"none\": []\n}\n";
            Assert.That(JsonText.Write(JsonText.Parse(text)), Is.EqualTo(text));
        }

        [TestCase("")]
        [TestCase("{")]
        [TestCase("{\"a\":1,}")]
        [TestCase("{\"a\":1} x")]
        [TestCase("{\"a\":1,\"a\":2}")]
        [TestCase("{\"a\":01}")]
        [TestCase("{\"a\":\"\\q\"}")]
        [TestCase("{\"a\":\"line\nbreak\"}")]
        [TestCase("{'a':1}")]
        public void BrokenTextIsRejectedWithItsPosition(string text)
            => Assert.That(() => JsonText.Parse(text), Throws.TypeOf<FormatException>().With.Message.Contains("line "));

        // 深い入れ子で StackOverflow になると、例外では止まらず Editor ごと落ちる。
        [Test]
        public void DeepNestingIsRejectedInsteadOfOverflowing()
            => Assert.That(() => JsonText.Parse(new string('[', 100000)), Throws.TypeOf<FormatException>());

        [Test]
        public void LoneSurrogateIsEscaped()
            => Assert.That(JsonText.Write("\ud800"), Is.EqualTo("\"\\ud800\"\n"));

        [Test]
        public void ByteOrderMarkIsAccepted()
            => Assert.That(((JsonObject)JsonText.Parse("\uFEFF{\"a\":true}"))["a"], Is.True);
    }

    public sealed class SettingsDocumentTests
    {
        const string Existing = "{\n    \"future\": {\n        \"x\": 1\n    },\n    \"prefabRoot\": \"Assets/A\"\n}\n";

        [Test]
        public void UnknownKeysSurviveAnEdit()
        {
            SettingsDocument document = SettingsDocument.Parse(Existing);
            document.Set("prefabRoot", "Assets/B");
            Assert.That(document.ToText(), Is.EqualTo(Existing.Replace("Assets/A", "Assets/B")));
        }

        // 既定値へ戻す操作は、その項目だけを消す。以前はファイルごと消していた。
        [Test]
        public void ResetRemovesOnlyTheGivenKey()
        {
            SettingsDocument document = SettingsDocument.Parse(Existing);
            document.Reset("prefabRoot");
            Assert.That(document.IsEmpty, Is.False);
            Assert.That(document.ToText(), Does.Contain("future").And.Not.Contain("prefabRoot"));
        }

        [Test]
        public void ResettingTheLastNestedKeyRemovesItsGroup()
        {
            SettingsDocument document = SettingsDocument.Empty();
            document.Set("ai.enabled", true);
            Assert.That(document.TryGet("ai.enabled", out bool isEnabled) && isEnabled, Is.True);
            document.Reset("ai.enabled");
            Assert.That(document.IsEmpty, Is.True);
        }

        [Test]
        public void WrongTypeIsReportedInsteadOfIgnored()
        {
            SettingsDocument document = SettingsDocument.Parse("{\"ai\":{\"enabled\":\"yes\"},\"prefabRoot\":3}");
            Assert.That(() => document.TryGet("ai.enabled", out bool _), Throws.TypeOf<FormatException>().With.Message.Contains("true or false"));
            Assert.That(() => document.TryGet("prefabRoot", out string _), Throws.TypeOf<FormatException>().With.Message.Contains("a string"));
        }

        [Test]
        public void GroupThatIsNotAnObjectIsNotOverwritten()
            => Assert.That(() => SettingsDocument.Parse("{\"ai\":true}").Set("ai.enabled", true), Throws.TypeOf<FormatException>());
    }
}
