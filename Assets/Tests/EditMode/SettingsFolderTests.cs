using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DIecast.Editor.Settings;
using NUnit.Framework;

namespace DIecast.Editor
{
    public sealed class SettingsFolderTests
    {
        [TestCase("Assets/Project/Generated/", "Assets/Project/Generated")]
        [TestCase(" Assets\\Project\\Generated ", "Assets/Project/Generated")]
        public void SeparatorsAreUnified(string raw, string expected)
        {
            Assert.That(ProjectFolder.TryNormalize(raw, "Assets/X", out string normalized, out string _), Is.True);
            Assert.That(normalized, Is.EqualTo(expected));
        }

        [TestCase("Assets", "SPELS0083")]
        [TestCase("Packages/x", "SPELS0083")]
        [TestCase(null, "SPELS0083")]
        [TestCase("Assets/../x", "SPELS0084")]
        [TestCase("Assets//x", "SPELS0084")]
        public void FolderOutsideAssetsIsRejected(string raw, string id)
        {
            Assert.That(ProjectFolder.TryNormalize(raw, "Assets/X", out string _, out string error), Is.False);
            Assert.That(error, Does.StartWith(id));
        }

        [TestCase("Assets/Editor/Generated", "SPELS0100")]
        [TestCase("Assets/A/resources/B", "SPELS0100")]
        [TestCase("Assets/StreamingAssets", "SPELS0100")]
        [TestCase("Assets/.hidden", "SPELS0101")]
        [TestCase("Assets/Docs~", "SPELS0101")]
        [TestCase("Assets/a?b", "SPELS0102")]
        [TestCase("Assets/a.", "SPELS0102")]
        public void GeneratedFolderMustBeImportedAndBuiltNormally(string path, string id)
            => Assert.That(ProjectFolder.DiagnoseGenerated(path), Does.StartWith(id));

        [Test]
        public void OrdinaryGeneratedFolderIsAccepted()
            => Assert.That(ProjectFolder.DiagnoseGenerated("Assets/Project/DIecastGenerated"), Is.Null);

        [TestCase("Assets/A", "Assets/A", true)]
        [TestCase("Assets/A", "Assets/a/B", true)]
        [TestCase("Assets/A/B", "Assets/A", true)]
        [TestCase("Assets/A", "Assets/AB", false)]
        public void OverlapIgnoresCaseAndLooksBothWays(string left, string right, bool expected)
            => Assert.That(ProjectFolder.Overlaps(left, right), Is.EqualTo(expected));

        [TestCase("Docs/spels", true)]
        [TestCase("Assets/SPELs-DIecast/Generated/ai", true)]
        [TestCase("Library/x", false)]
        [TestCase("ProjectSettings", false)]
        [TestCase(".git/x", false)]
        [TestCase("../outside", false)]
        [TestCase("/etc", false)]
        [TestCase("C:/x", false)]
        [TestCase("Assets", false)]
        [TestCase("", false)]
        public void OutputFolderStaysInsideTheProject(string raw, bool expected)
            => Assert.That(ProjectFolder.TryNormalizeOutput(raw, out string _, out string _), Is.EqualTo(expected));
    }

    public sealed class AtomicTextFileTests
    {
        string folder;

        [SetUp]
        public void CreateFolder() => folder = Path.Combine(Path.GetTempPath(), "spels-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void DeleteFolder()
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        [Test]
        public void WriteCreatesReplacesAndLeavesNoTemporaryFile()
        {
            string path = Path.Combine(folder, "settings.json");
            Assert.That(AtomicTextFile.Write(path, "one\n"), Is.True);
            Assert.That(AtomicTextFile.Write(path, "二\n"), Is.True);
            Assert.That(File.ReadAllBytes(path)[0], Is.Not.EqualTo(0xEF), "BOM は付けない");
            Assert.That(File.ReadAllText(path), Is.EqualTo("二\n"));
            Assert.That(Directory.GetFiles(folder), Has.Length.EqualTo(1));
        }

        // 更新日時が動くと、取り込みと git の表示が無駄に動く。
        [Test]
        public void SameTextDoesNotTouchTheFile()
        {
            string path = Path.Combine(folder, "settings.json");
            AtomicTextFile.Write(path, "one\n");
            var stamp = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(path, stamp);
            Assert.That(AtomicTextFile.Write(path, "one\n"), Is.False);
            Assert.That(File.GetLastWriteTimeUtc(path), Is.EqualTo(stamp));
        }
    }

    public sealed class AssetMoveBatchTests
    {
        static readonly (string From, string To)[] Moves = { ("old/1", "new/1"), ("old/2", "new/2"), ("old/3", "new/3") };
        HashSet<string> assets;
        string refusedMove;

        [SetUp]
        public void CreateAssets()
        {
            assets = new HashSet<string> { "old/1", "old/2", "old/3" };
            refusedMove = null;
        }

        string Validate(string from, string to) => assets.Contains(to) ? "exists" : string.Empty;

        string Move(string from, string to)
        {
            if (from == refusedMove) return "locked";
            assets.Remove(from);
            assets.Add(to);
            return string.Empty;
        }

        [Test]
        public void EverythingMovesBeforeTheSettingIsSaved()
        {
            string[] seenBySave = null;
            new AssetMoveBatch(Validate, Move).Run(Moves, () => seenBySave = assets.OrderBy(path => path).ToArray());
            Assert.That(seenBySave, Is.EqualTo(new[] { "new/1", "new/2", "new/3" }));
        }

        [Test]
        public void ConflictStopsBeforeAnythingChanges()
        {
            assets.Add("new/3");
            bool isSaved = false;
            Assert.That(() => new AssetMoveBatch(Validate, Move).Run(Moves, () => isSaved = true),
                Throws.InvalidOperationException.With.Message.Contains("SPELS0104").And.Message.Contains("old/3"));
            Assert.That(assets, Is.EquivalentTo(new[] { "old/1", "old/2", "old/3", "new/3" }));
            Assert.That(isSaved, Is.False);
        }

        [Test]
        public void FailureInTheMiddleMovesTheRestBack()
        {
            refusedMove = "old/3";
            Assert.That(() => new AssetMoveBatch(Validate, Move).Run(Moves, () => { }), Throws.InvalidOperationException.With.Message.Contains("locked"));
            Assert.That(assets, Is.EquivalentTo(new[] { "old/1", "old/2", "old/3" }));
        }

        [Test]
        public void FailureToSaveMovesEverythingBackAndKeepsTheCause()
        {
            Assert.That(() => new AssetMoveBatch(Validate, Move).Run(Moves, () => throw new IOException("disk")), Throws.TypeOf<IOException>());
            Assert.That(assets, Is.EquivalentTo(new[] { "old/1", "old/2", "old/3" }));
        }

        [Test]
        public void FailureToMoveBackReportsWhatIsLeft()
        {
            void Fail()
            {
                refusedMove = "new/2";
                throw new IOException("disk");
            }
            var exception = Assert.Throws<InvalidOperationException>(() => new AssetMoveBatch(Validate, Move).Run(Moves, Fail));
            Assert.That(exception.Message, Does.Contain("SPELS0105").And.Contain("new/2 -> old/2").And.Not.Contain("new/1 ->"));
            Assert.That(exception.InnerException, Is.TypeOf<IOException>());
        }
    }
}
