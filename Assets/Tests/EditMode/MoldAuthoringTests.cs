using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using DIecast.Tests.Fixtures.Authoring;
using NUnit.Framework;
using System;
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

        // 名前の違うファイルにある型は、Prefab に保存できない。
        public class UnsavedView : MonoBehaviour { }
    }
}
