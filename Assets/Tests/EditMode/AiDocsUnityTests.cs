using System.IO;
using DIecast.Editor.Reports;
using NUnit.Framework;

namespace DIecast.Editor
{
    // このプロジェクトの設定を書き換えるので、必ず元へ戻す。出力は Assets の外に書いて消す。
    public sealed class AiDocsUnityTests
    {
        const string OutputRoot = "SpelsAiDocsTest";
        string settingsPath;
        string originalSettings;

        [SetUp]
        public void TurnOnAi()
        {
            settingsPath = MoldSettings.FullPath(MoldSettings.FilePath);
            originalSettings = File.Exists(settingsPath) ? File.ReadAllText(settingsPath) : null;
            MoldSettings.SaveAi(true, false, OutputRoot);
        }

        [TearDown]
        public void Restore()
        {
            if (originalSettings == null) File.Delete(settingsPath);
            else File.WriteAllText(settingsPath, originalSettings);
            string output = MoldSettings.FullPath(OutputRoot);
            if (Directory.Exists(output)) Directory.Delete(output, true);
        }

        [Test]
        public void DocumentsAndTemplateAreCopiedWithThisProjectsFolders()
        {
            Assert.That(AiDocsExport.Export(), Is.GreaterThan(0));
            string docs = MoldSettings.FullPath(OutputRoot + "/" + AiDocsExport.FolderName);
            foreach (string name in new[] { "Contract.md", "Lifecycle.md", "Pooling.md", "Batch.md", "InputSystem.md" })
            {
                Assert.That(File.Exists(Path.Combine(docs, "ja", name)), Is.True, "ja/" + name);
                Assert.That(File.Exists(Path.Combine(docs, "en", name)), Is.True, "en/" + name);
            }
            string template = File.ReadAllText(Path.Combine(docs, "ai", "AGENTS.template.md"));
            Assert.That(template, Does.Contain(OutputRoot + "/docs/en/Contract.md"));
            Assert.That(template, Does.Contain(MoldSettings.PrefabRoot));
            Assert.That(template, Does.Not.Contain("<docs>").And.Not.Contain("<prefabRoot>").And.Not.Contain("<generatedRoot>").And.Not.Contain("<aiOutputRoot>"));
            Assert.That(AiDocsExport.Export(), Is.Zero, "内容が同じなら書き直さない");
        }

        // 日英は同じファイル名で、同じ数の見出しを持つ。片方だけの更新に気づくための確認。
        [Test]
        public void JapaneseAndEnglishDocumentsHaveTheSameHeadings()
        {
            AiDocsExport.Export();
            string docs = MoldSettings.FullPath(OutputRoot + "/" + AiDocsExport.FolderName);
            foreach (string file in Directory.GetFiles(Path.Combine(docs, "ja")))
            {
                string name = Path.GetFileName(file);
                Assert.That(Headings(Path.Combine(docs, "en", name)), Is.EqualTo(Headings(file)), name);
            }
            Assert.That(Directory.GetFiles(Path.Combine(docs, "en")).Length, Is.EqualTo(Directory.GetFiles(Path.Combine(docs, "ja")).Length));
        }

        static int Headings(string path)
        {
            int count = 0;
            bool inCode = false;
            foreach (string line in File.ReadAllLines(path))
            {
                if (line.StartsWith("```")) inCode = !inCode;
                else if (!inCode && line.StartsWith("#")) count++;
            }
            return count;
        }
    }
}
