#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using DIecast.Tests.Fixtures.Authoring;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DIecast.Editor
{
    // コードから Mold を作る・直す（F1）。失敗したときに何も残らないことを含む。
    public class MoldAuthoringTests
    {
        const string Folder = "__MoldAuthoringTest";
        static string FolderPath => MoldBaker.PrefabRoot + "/" + Folder;

        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(FolderPath);
            MoldBaker.WrittenPrefabs.Clear();
        }

        [Test]
        public void CreateSavesABakedMoldWithReferences()
        {
            string path = MoldAuthoring.Create(Folder + "/Card", typeof(AuthoringLifetime), root =>
            {
                AuthoringView view = root.AddComponent<AuthoringView>();
                GameObject child = new("child");
                child.transform.SetParent(root.transform, false);
                MoldAuthoring.SetReference(view, "target", child.transform);
            });
            Assert.That(path, Is.EqualTo(FolderPath + "/Card.prefab"));
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            MoldMetadata metadata = asset.GetComponent<MoldMetadata>();
            Assert.That(metadata.IsBaked, Is.True);
            Assert.That(metadata.ScopeType, Is.EqualTo(typeof(AuthoringLifetime)));
            Assert.That(metadata.Components.Count, Is.EqualTo(1));
            Assert.That(asset.GetComponent<AuthoringView>().target, Is.SameAs(asset.transform.GetChild(0)));
        }

        [Test]
        public void EditKeepsTheScopeTypeAndRebakes()
        {
            MoldAuthoring.Create(Folder + "/Card", typeof(AuthoringLifetime), _ => { });
            MoldAuthoring.Edit(Folder + "/Card", root => root.AddComponent<AuthoringView>());
            MoldMetadata metadata = AssetDatabase.LoadAssetAtPath<GameObject>(FolderPath + "/Card.prefab").GetComponent<MoldMetadata>();
            Assert.That(metadata.ScopeType, Is.EqualTo(typeof(AuthoringLifetime)));
            Assert.That(metadata.Components.Count, Is.EqualTo(1));
        }

        [Test]
        public void FailureSavesNothing()
        {
            Assert.That(() => MoldAuthoring.Create(Folder + "/Broken", null, _ => throw new InvalidOperationException("stop")), Throws.InvalidOperationException);
            Assert.That(() => MoldAuthoring.Create(Folder + "/Broken", typeof(string), _ => { }), Throws.Exception.With.Message.Contains("SPELS0006"));
            Assert.That(AssetDatabase.IsValidFolder(FolderPath), Is.False);
            MoldAuthoring.Create(Folder + "/Card", null, _ => { });
            Assert.That(() => MoldAuthoring.Edit(Folder + "/Card", root => root.AddComponent<AuthoringStrayScope>()), Throws.Exception.With.Message.Contains("SPELS0072"));
            Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(FolderPath + "/Card.prefab").GetComponent<LifetimeObject>(), Is.Null);
            Assert.That(() => MoldAuthoring.Create(Folder + "/Card", null, _ => { }), Throws.Exception.With.Message.Contains("SPELS0120"));
            Assert.That(() => MoldAuthoring.Edit(Folder + "/Missing", _ => { }), Throws.Exception.With.Message.Contains("SPELS0121"));
        }

        [Test]
        public void ComponentsThatCannotBeSavedAreRejected()
        {
            Assert.That(() => MoldAuthoring.Create(Folder + "/Card", null, root => root.AddComponent<UnsavedView>()),
                Throws.Exception.With.Message.Contains("SPELS0123"));
            Assert.That(AssetDatabase.IsValidFolder(FolderPath), Is.False);
        }

        [Test]
        public void SetReferenceRejectsWrongFieldsAndTypes()
        {
            GameObject root = new("reference");
            try
            {
                AuthoringView view = root.AddComponent<AuthoringView>();
                Assert.That(() => MoldAuthoring.SetReference(view, "missing", root.transform), Throws.ArgumentException);
                Assert.That(() => MoldAuthoring.SetReference(view, "target", root), Throws.ArgumentException);
                Assert.That(view.target, Is.Null);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void PlanListsChangesAndErrorsWithoutSaving()
        {
            MoldPlan create = MoldAuthoring.Plan(Folder + "/Card", null, root => root.AddComponent<AuthoringView>());
            Assert.That(create.Creates, Is.True);
            Assert.That(create.Errors, Is.Empty);
            Assert.That(create.Changes, Does.Contain("add .: AuthoringView"));
            Assert.That(AssetDatabase.IsValidFolder(FolderPath), Is.False);

            MoldAuthoring.Create(Folder + "/Card", null, root => root.AddComponent<AuthoringView>());
            MoldPlan edit = MoldAuthoring.Plan(Folder + "/Card", null, root => root.AddComponent<AuthoringStrayScope>());
            Assert.That(edit.Creates, Is.False);
            Assert.That(edit.Errors, Has.Count.EqualTo(1));
            Assert.That(edit.Changes, Does.Contain("add .: AuthoringStrayScope"));
            Assert.That(MoldAuthoring.Plan(Folder + "/Card", null, _ => { }).Changes, Is.Empty);
        }

        [Test]
        public void StateFollowsTheMetadataAndSuggestsTheMatchingType()
        {
            MoldAuthoring.Create(Folder + "/Authoring", null, _ => { });
            MoldMetadata metadata = AssetDatabase.LoadAssetAtPath<GameObject>(FolderPath + "/Authoring.prefab").GetComponent<MoldMetadata>();
            Assert.That(MoldAuthoring.StateOf(metadata, Folder + "/Authoring", new HashSet<string>(), out Type candidate), Is.EqualTo(MoldScriptState.CandidateFound));
            Assert.That(candidate, Is.EqualTo(typeof(AuthoringLifetime)));
            Assert.That(MoldAuthoring.GenerateScripts(Folder + "/Authoring", new MoldScriptOptions { ExistingScopeType = candidate }), Is.Empty);
            metadata = AssetDatabase.LoadAssetAtPath<GameObject>(FolderPath + "/Authoring.prefab").GetComponent<MoldMetadata>();
            Assert.That(MoldAuthoring.StateOf(metadata, Folder + "/Authoring", new HashSet<string>(), out _), Is.EqualTo(MoldScriptState.Configured));
        }

        [Test]
        public void PendingScriptIsAppliedOnceItsTypeExists()
        {
            MoldAuthoring.Create(Folder + "/Card", null, _ => { });
            MoldAuthoring.WritePending(new List<MoldAuthoring.PendingScript>
            {
                new() { MoldPath = Folder + "/Card", TypeName = typeof(AuthoringLifetime).FullName, Files = new[] { "Assets/missing.cs" } },
                new() { MoldPath = Folder + "/Gone", TypeName = "Missing.GoneLifetime", Files = new[] { "Assets/missing.cs" } }
            });
            Assert.That(MoldAuthoring.ApplyPendingScripts(), Is.EqualTo(1));
            Assert.That(MoldAuthoring.PendingMolds(), Is.Empty);
            Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(FolderPath + "/Card.prefab").GetComponent<MoldMetadata>().ScopeType,
                Is.EqualTo(typeof(AuthoringLifetime)));
        }

        [Test]
        public void SourcesContainOnlyWhatWasChosen()
        {
            SortedDictionary<string, string> plain = MoldAuthoring.BuildSources("CardLifetime", string.Empty, null, false);
            Assert.That(plain.Keys, Is.EqualTo(new[] { "CardLifetime.cs" }));
            Assert.That(plain["CardLifetime.cs"], Is.EqualTo("using DIecast.Scopes;\n\npublic class CardLifetime : LifetimeObject\n{\n}\n"));
            SortedDictionary<string, string> events = MoldAuthoring.BuildSources("CardLifetime", "Game.Card", new[] { typeof(AuthoringView) }, true);
            Assert.That(events.Keys, Is.EquivalentTo(new[] { "CardEvent.cs", "CardEventInstaller.cs", "CardLifetime.cs" }));
            Assert.That(events["CardLifetime.cs"], Does.Contain("[MoldArgument(typeof(global::DIecast.Tests.Fixtures.Authoring.AuthoringView))]")
                .And.Contain("namespace Game.Card").And.Contain("installer.Install<CardEventInstaller>();"));
        }

        [Test]
        public void GenerationStopsWithoutWritingWhenTheNameIsTaken()
        {
            MoldAuthoring.Create(Folder + "/Card", null, _ => { });
            MoldScriptOptions taken = new() { ClassName = "AuthoringLifetime", Namespace = "DIecast.Tests.Fixtures.Authoring", Folder = FolderPath };
            Assert.That(() => MoldAuthoring.GenerateScripts(Folder + "/Card", taken), Throws.Exception.With.Message.Contains("SPELS0124"));
            Assert.That(() => MoldAuthoring.GenerateScripts(Folder + "/Card", new MoldScriptOptions { ClassName = "1 bad", Folder = FolderPath }),
                Throws.ArgumentException);
            Assert.That(Directory.GetFiles(FolderPath, "*.cs"), Is.Empty);
            Assert.That(MoldAuthoring.PendingMolds(), Is.Empty);
        }

        [Test]
        public void CatalogRowsShowStateAndPath()
        {
            MoldAuthoring.Create(Folder + "/Card", typeof(AuthoringLifetime), _ => { });
            MoldAuthoring.Create(Folder + "/Other", null, _ => { });
            List<DIecast.Editor.Inspectors.MoldRow> rows = DIecast.Editor.Inspectors.MoldCatalogModel.Collect()
                .Where(row => row.Path.StartsWith(Folder + "/", StringComparison.Ordinal)).ToList();
            Assert.That(rows.Select(row => row.Path), Is.EqualTo(new[] { Folder + "/Card", Folder + "/Other" }));
            Assert.That(rows.Select(row => row.State), Is.EqualTo(new[] { MoldScriptState.Configured, MoldScriptState.NotGenerated }));
            Assert.That(DIecast.Editor.Inspectors.MoldCatalogModel.ScriptOf(typeof(AuthoringLifetime)).name, Is.EqualTo(nameof(AuthoringLifetime)));
        }

        // 同じ型の部品が2つあると自動登録しないので、検査で知らせる。
        [Test]
        public void DuplicatedComponentsAreReportedAsAFindingToIgnoreOrFix()
        {
            string path = MoldAuthoring.Create(Folder + "/Card", typeof(AuthoringLifetime), root =>
            {
                root.AddComponent<AuthoringView>();
                GameObject child = new("child");
                child.transform.SetParent(root.transform, false);
                child.AddComponent<AuthoringView>();
            });
            DIecast.Editor.Reports.MoldFinding finding = DIecast.Editor.Reports.MoldValidator.ValidateAssets(new[] { path }).Findings.Single(item => item.Id == 119);
            Assert.That(finding.Severity, Is.EqualTo(DIecast.Editor.Reports.FindingSeverity.Info));
            Assert.That(finding.Component, Is.EqualTo(nameof(AuthoringView)));
        }

        // クラスを開かなくても、登録が自動か手書きかと、飛ばした型が分かる。
        [Test]
        public void RegistrationIsDescribedForTheWindow()
        {
            string path = MoldAuthoring.Create(Folder + "/Card", typeof(AuthoringLifetime), root =>
            {
                root.AddComponent<AuthoringView>();
                GameObject child = new("child");
                child.transform.SetParent(root.transform, false);
                child.AddComponent<AuthoringView>();
            });
            MoldMetadata metadata = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<MoldMetadata>();
            string text = DIecast.Editor.Inspectors.MoldCatalogModel.DescribeRegistration(metadata);
            Assert.That(text, Does.StartWith("Automatic: no component"));
            Assert.That(text, Does.EndWith("two or more: " + nameof(AuthoringView)));
        }

        // Prefab Variant は、元の Mold のスコープ型を引き継ぐ。
        [Test]
        public void VariantInheritsTheScopeType()
        {
            string path = MoldAuthoring.Create(Folder + "/Card", typeof(AuthoringLifetime), _ => { });
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            try
            {
                GameObject variant = PrefabUtility.SaveAsPrefabAsset(instance, FolderPath + "/CardVariant.prefab");
                Assert.That(PrefabUtility.GetPrefabAssetType(variant), Is.EqualTo(PrefabAssetType.Variant));
                Assert.That(variant.GetComponent<MoldMetadata>().ScopeType, Is.EqualTo(typeof(AuthoringLifetime)));
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); }
        }

        // 名前の違うファイルにある型は、Prefab に保存できない。
        public class UnsavedView : MonoBehaviour { }
    }
}
