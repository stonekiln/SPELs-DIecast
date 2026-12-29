#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using System;
using System.IO;
using System.Linq;
using DIecast.Editor.Json;
using DIecast.Editor.Reports;
using DIecast.Prefabs;
using DIecast.Prefabs.Catalogs.Entries;
using DIecast.Prefabs.Molds;
using DIecast.Tests.Fixtures;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DIecast.Editor
{
    // 本物の資産で、検査（Validate Molds）と状態の読み取りを確かめる。資産を変えないことも確かめる。
    public sealed class MoldReportUnityTests
    {
        Scene scene;
        string folder;

        [SetUp]
        public void SetUp()
        {
            string name = "MoldReportTests-" + Guid.NewGuid().ToString("N");
            folder = MoldBaker.PrefabRoot + "/" + name;
            AssetDatabase.CreateFolder(MoldBaker.PrefabRoot, name);
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [TearDown]
        public void TearDown()
        {
            if (scene.IsValid()) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(folder);
        }

        string MakeMold(string name, Action<ReportTarget> configure, Type scope)
        {
            var source = new GameObject(name);
            try
            {
                var child = new GameObject("Part");
                child.transform.SetParent(source.transform);
                var component = child.AddComponent<ReportTarget>();
                configure(component);
                var metadata = source.AddComponent<MoldMetadata>();
                if (scope != null)
                {
                    using var serialized = new SerializedObject(metadata);
                    serialized.FindProperty("scopeTypeName").stringValue = scope.AssemblyQualifiedName;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                metadata.EditorBake(new MonoBehaviour[] { component }, Array.Empty<FactoryBinding>());
                string path = folder + "/" + name + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(source, path);
                return path;
            }
            finally { Object.DestroyImmediate(source); }
        }

        static MoldFinding[] Validate(string path) => MoldValidator.ValidateAssets(new[] { path }).Findings.Where(finding => finding.Asset == path).ToArray();

        // Prefab Variant の元にするだけの Mold はスコープ型が無くてよいので、使われていなければ誤りにしない。
        [Test]
        public void MoldWithoutScopeTypeThatNothingUsesIsOnlyANote()
        {
            string path = MakeMold("Base", component => component.Assign(component.gameObject, "note"), null);
            MoldFinding finding = Validate(path).Single();
            Assert.That(finding.Id, Is.EqualTo(4));
            Assert.That(finding.Severity, Is.EqualTo(FindingSeverity.Info));
        }

        [Test]
        public void ValidationDoesNotChangeTheAsset()
        {
            string path = MakeMold("Clean", component => component.Assign(component.gameObject, "note"), typeof(MoldPlacementTests.NoArgumentsScope));
            string before = File.ReadAllText(MoldSettings.FullPath(path));
            Assert.That(Validate(path), Is.Empty);
            Assert.That(File.ReadAllText(MoldSettings.FullPath(path)), Is.EqualTo(before));
        }

        // 参照先を先に壊してから保存すると、参照は空のまま残り、YAML を読むまで気づけない（層2 で起きた例）。
        [Test]
        public void ReferenceToADestroyedObjectIsReportedWithItsField()
        {
            string path = MakeMold("Empty", component =>
            {
                var temporary = new GameObject("Temporary");
                component.Assign(temporary, "note");
                Object.DestroyImmediate(temporary);
            }, typeof(MoldPlacementTests.NoArgumentsScope));
            MoldFinding finding = Validate(path).Single();
            Assert.That(finding.Id, Is.EqualTo(113).Or.EqualTo(112));
            Assert.That(finding.Message, Does.Contain("Part: ReportTarget.target"));
        }

        [Test]
        public void ReferenceToADeletedAssetIsAnError()
        {
            string referenced = folder + "/Referenced.prefab";
            var other = new GameObject("Referenced");
            GameObject asset = PrefabUtility.SaveAsPrefabAsset(other, referenced);
            Object.DestroyImmediate(other);
            string path = MakeMold("Missing", component => component.Assign(asset, "note"), typeof(MoldPlacementTests.NoArgumentsScope));
            AssetDatabase.DeleteAsset(referenced);
            MoldFinding finding = Validate(path).Single(item => item.Severity == FindingSeverity.Error);
            Assert.That(finding.Id, Is.EqualTo(112));
        }

        [Test]
        public void MissingScopeTypeIsAnError()
        {
            string path = MakeMold("NoScope", component => component.Assign(component.gameObject, "note"), null);
            Assert.That(Validate(path).Select(finding => finding.Id), Does.Contain(4));
        }

        // 1つの資産の誤りで止めずに、残りも調べること。
        [Test]
        public void EveryMoldIsCheckedEvenAfterAnError()
        {
            string first = MakeMold("A", component => component.Assign(component.gameObject, "note"), null);
            string second = MakeMold("B", component => component.Assign(component.gameObject, "note"), null);
            string[] failed = MoldValidator.ValidateAssets(new[] { first, second }).Findings.Where(finding => finding.Id == 4).Select(finding => finding.Asset).ToArray();
            Assert.That(failed, Is.EquivalentTo(new[] { first, second }));
        }

        // 文字列は鍵や個人の情報が入りうるので、中身を書き出さない。
        [Test]
        public void StringValuesAreNotWrittenOut()
        {
            string path = MakeMold("Secret", component => component.Assign(component.gameObject, "p4ssw0rd"), typeof(MoldPlacementTests.NoArgumentsScope));
            string text = JsonText.Write(new JsonObject { { "objects", MoldStateReader.ReadObjects(AssetDatabase.LoadAssetAtPath<GameObject>(path)) } });
            Assert.That(text, Does.Not.Contain("p4ssw0rd"));
            Assert.That(text, Does.Contain("(string, 8 characters)"));
            Assert.That(text, Does.Contain("\"path\": \"Secret/Part\""));
        }
    }
}
