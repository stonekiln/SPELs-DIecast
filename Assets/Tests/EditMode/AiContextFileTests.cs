using DIecast.Editor.Reports;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DIecast.Editor
{
    // 指示ファイルの目印の間だけを書き換える（L8）。
    public class AiContextFileTests
    {
        const string SettingsPath = MoldSettings.FilePath;
        const string ContextPath = "Temp_AiContextTest.md";
        string previousSettings;

        [SetUp]
        public void SetUp()
        {
            string path = MoldSettings.FullPath(SettingsPath);
            previousSettings = File.Exists(path) ? File.ReadAllText(path) : null;
        }

        [TearDown]
        public void TearDown()
        {
            File.Delete(MoldSettings.FullPath(ContextPath));
            if (previousSettings == null) File.Delete(MoldSettings.FullPath(SettingsPath));
            else File.WriteAllText(MoldSettings.FullPath(SettingsPath), previousSettings);
        }

        [Test]
        public void ReplacesOnlyTheMarkedBlockAndKeepsNewlines()
        {
            string text = "before\r\n" + AiContextFile.Begin + "\r\nold\r\n" + AiContextFile.End + "\r\nafter\r\n";
            Assert.That(AiContextFile.Replace(text, new List<string> { "new", "list" }),
                Is.EqualTo("before\r\n" + AiContextFile.Begin + "\r\nnew\r\nlist\r\n" + AiContextFile.End + "\r\nafter\r\n"));
            Assert.That(AiContextFile.Replace("no markers", new List<string>()), Is.Null);
            Assert.That(AiContextFile.Replace(AiContextFile.Begin + AiContextFile.Begin + AiContextFile.End, new List<string>()), Is.Null);
        }

        [Test]
        public void WritesTheMoldListOnceAndLeavesUnmarkedFilesAlone()
        {
            MoldSettings.SaveAiContextFile(ContextPath);
            string fullPath = MoldSettings.FullPath(ContextPath);
            File.WriteAllText(fullPath, "hand written\n");
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("context file was not changed"));
            Assert.That(AiContextFile.Update(), Is.EqualTo(AiContextResult.MarkerMissing));
            Assert.That(File.ReadAllText(fullPath), Is.EqualTo("hand written\n"));

            File.WriteAllText(fullPath, "hand written\n" + AiContextFile.Begin + "\n" + AiContextFile.End + "\n");
            Assert.That(AiContextFile.Update(), Is.EqualTo(AiContextResult.Written));
            string written = File.ReadAllText(fullPath);
            Assert.That(written, Does.StartWith("hand written\n").And.Contain("| Recipes/Shot | DIecast.Tests.Fixtures.Recipes.ShotLifetime |"));
            Assert.That(written.Split('\n').Length, Is.LessThanOrEqualTo(AiContextFile.MaxLines + 2));
            Assert.That(AiContextFile.Update(), Is.EqualTo(AiContextResult.Unchanged));
        }

        [TestCase("../outside.md")]
        [TestCase("Library/notes.md")]
        [TestCase("C:/notes.md")]
        public void RejectsPathsOutsideTheProjectsOwnFiles(string path)
            => Assert.That(() => MoldSettings.SaveAiContextFile(path), Throws.ArgumentException);

        [Test]
        public void AcceptsFoldersThatStartWithADot()
        {
            MoldSettings.SaveAiContextFile(".codex\\AGENTS.md");
            Assert.That(MoldSettings.AiContextFile, Is.EqualTo(".codex/AGENTS.md"));
        }
    }
}
