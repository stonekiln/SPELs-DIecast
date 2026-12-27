using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DIecast.Editor.Json;
using DIecast.Editor.Reports;
using DIecast.Scopes.Messages;
using NUnit.Framework;

namespace DIecast.Editor
{
    public sealed class ReportTests
    {
        [Test]
        public void FindingReadsTheIdAndUrlEvenAfterALocationPrefix()
        {
            var finding = new MoldFinding(FindingSeverity.Error, "Assets/A.prefab", "Root: Part", "Part.factory: " + SpelsMessage.Format(66, "No Prefab matches (Mold folder: Assets/M)"));
            Assert.That(finding.Id, Is.EqualTo(66));
            Assert.That(finding.Url, Does.EndWith("#spels0066"));
            JsonObject json = finding.ToJson();
            Assert.That(json["id"], Is.EqualTo("SPELS0066"));
            Assert.That(json["next"], Does.Contain("[Mold(...)]"));
            Assert.That(json["message"], Is.EqualTo(finding.Message));
        }

        [Test]
        public void FindingFromAnotherSourceIsKeptWithoutAnId()
        {
            MoldFinding finding = MoldFinding.From(new InvalidOperationException("Something else"), "Assets/A.prefab");
            Assert.That(finding.ToJson()["id"], Is.Null);
            Assert.That(finding.ToJson()["next"], Is.Null);
            Assert.That(finding.Message, Is.EqualTo("Something else"));
        }

        // 辞書の列挙や検索の順番に依らず、同じ問題からは同じ文字列になること（git の差分のため）。
        [Test]
        public void ReportIsSortedDeduplicatedAndStable()
        {
            var findings = new[]
            {
                new MoldFinding(FindingSeverity.Info, "Assets/A.prefab", "x", SpelsMessage.Format(113, "none")),
                new MoldFinding(FindingSeverity.Error, "Assets/B.prefab", "x", SpelsMessage.Format(70, "b")),
                new MoldFinding(FindingSeverity.Error, "Assets/A.prefab", "x", SpelsMessage.Format(70, "a")),
                new MoldFinding(FindingSeverity.Error, "Assets/A.prefab", "x", SpelsMessage.Format(70, "a"))
            };
            var checkedAssets = new[] { "Assets/B.prefab", "Assets/A.prefab", "Assets/A.prefab" };
            var report = new ValidationReport(findings, checkedAssets);
            Assert.That(report.Findings.Select(finding => finding.Asset), Is.EqualTo(new[] { "Assets/A.prefab", "Assets/B.prefab", "Assets/A.prefab" }));
            Assert.That(report.HasErrors, Is.True);
            Assert.That(JsonText.Write(new ValidationReport(findings.Reverse(), checkedAssets.Reverse()).ToJson("1.2.0")), Is.EqualTo(JsonText.Write(report.ToJson("1.2.0"))));
        }

        [Test]
        public void UnassignedReferencesAloneDoNotFailTheCheck()
        {
            var report = new ValidationReport(new[] { new MoldFinding(FindingSeverity.Info, "Assets/A.prefab", "x", SpelsMessage.Format(113, "none")) }, new[] { "Assets/A.prefab" });
            Assert.That(report.HasErrors, Is.False);
            Assert.That(report.ToJson("1.2.0")["ok"], Is.True);
        }

        [Test]
        public void EveryAdviceIsOneSentenceOrTwo()
            => Assert.That(FindingAdvice.Ids.Select(FindingAdvice.For), Is.All.Matches<string>(text => text.EndsWith(".", StringComparison.Ordinal) && text.Length < 160));
    }

    public sealed class OutputFolderTests
    {
        string root;

        [SetUp]
        public void CreateRoot() => root = Path.Combine(Path.GetTempPath(), "spels-ai-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void DeleteRoot()
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        int Synchronize(params string[] names)
            => OutputFolder.Synchronize(root, new JsonObject { { "kind", "index" } },
                names.ToDictionary(name => name, name => new JsonObject { { "name", name } }), name => File.Delete(Path.Combine(root, name)));

        [Test]
        public void SecondRunWithTheSameContentChangesNothing()
        {
            Assert.That(Synchronize("molds/a.json", "molds/b.json"), Is.EqualTo(3));
            Assert.That(Synchronize("molds/b.json", "molds/a.json"), Is.Zero);
        }

        [Test]
        public void FilesOfRemovedMoldsAreDeletedButOthersAreKept()
        {
            Synchronize("molds/a.json", "molds/b.json");
            string note = Path.Combine(root, "molds", "note.json");
            File.WriteAllText(note, "{}");
            Synchronize("molds/a.json");
            Assert.That(File.Exists(Path.Combine(root, "molds/b.json")), Is.False);
            Assert.That(File.Exists(note), Is.True);
        }

        // index.json はコミットされ、手でも編集できる。書かれた名前を信じて、フォルダの外を消さない。
        [Test]
        public void NamesOutsideTheFolderAreNeverDeleted()
        {
            Synchronize("molds/a.json");
            string outside = root + "-outside.json";
            File.WriteAllText(outside, "{}");
            try
            {
                File.WriteAllText(Path.Combine(root, "index.json"), "{\"files\":[\"../" + Path.GetFileName(outside) + "\",\"molds/a.json\"]}");
                Synchronize("molds/a.json");
                Assert.That(File.Exists(outside), Is.True);
            }
            finally { File.Delete(outside); }
        }

        [Test]
        public void BrokenIndexDeletesNothingAndIsRewritten()
        {
            Synchronize("molds/a.json", "molds/b.json");
            File.WriteAllText(Path.Combine(root, "index.json"), "<<<<<<< HEAD");
            Synchronize("molds/a.json");
            Assert.That(File.Exists(Path.Combine(root, "molds/b.json")), Is.True);
            Assert.That(JsonText.Parse(File.ReadAllText(Path.Combine(root, "index.json"))), Is.TypeOf<JsonObject>());
        }

        [Test]
        public void SourceHashIgnoresTheLineEndingOfTheCheckout()
        {
            Directory.CreateDirectory(root);
            string unix = Path.Combine(root, "unix");
            string windows = Path.Combine(root, "windows");
            File.WriteAllText(unix, "a\nb\n");
            File.WriteAllText(windows, "a\r\nb\r\n");
            Assert.That(OutputFolder.SourceHash(windows), Is.EqualTo(OutputFolder.SourceHash(unix)).And.Length.EqualTo(16));
        }
    }
}
