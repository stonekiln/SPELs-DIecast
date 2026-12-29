#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using DIecast.Editor.Reports;
using DIecast.Lifetimes.Pooling;
using DIecast.Prefabs;
using DIecast.Prefabs.Molds;
using DIecast.Tests.Fixtures.Recipes;
using NUnit.Framework;
using System;
using System.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DIecast.Editor
{
    // 文書のコード例（Assets/Tests/Fixtures/Recipes）を、利用者と同じ手順で通す。
    // Rebuild → 型付きの Func で生成 → End → プールから再び貸し出す → 画面なしの検査。
    [Category("UnityEditor")]
    public class RecipeUnityTests
    {
        const string SceneFolder = "Assets/RecipeUnityTests";
        const string ScenePath = SceneFolder + "/Recipe.unity";

        // Mold はこのプロジェクトに置いた資産（ShotSpawner の [Mold] が指すので、常に必要）。
        const string MoldPath = "Assets/DIecastMolds/Recipes/Shot.prefab";

        [UnityTest]
        public IEnumerator SpawnEndAndReuseAShot()
        {
            CreateSpawnerScene();
            yield return new EnterPlayMode();

            ShotSpawner spawner = Object.FindFirstObjectByType<ShotSpawner>();
            Shot first = spawner.Fire(new ShotOrder(Vector2.up, 10f));
            Assert.That(first.Order, Is.EqualTo(new ShotOrder(Vector2.up, 10f)));
            Assert.That(first.gameObject.activeInHierarchy, Is.True);

            first.Finish();
            Assert.That(first.gameObject.activeInHierarchy, Is.False);
            Assert.That(first.Order, Is.Null, "プールへ返すと、引数は default に戻る");

            Shot second = spawner.Fire(new ShotOrder(Vector2.right, 20f));
            Assert.That(second, Is.SameAs(first));
            Assert.That(second.Order, Is.EqualTo(new ShotOrder(Vector2.right, 20f)));

            yield return new ExitPlayMode();
        }

        [Test]
        public void TheRecipeMoldAndSceneValidateWithoutErrors()
        {
            CreateSpawnerScene();
            ValidationReport report = MoldValidator.ValidateAssets(new[] { MoldPath, ScenePath });
            Assert.That(report.HasErrors, Is.False, string.Join("\n", report.Findings));
        }

        // よくある間違いは、この ID で知らせる（文書の表と同じ）。
        [Test]
        public void TwoFactoriesOfTheSameTypeWithoutAFieldNameReportSpels0007()
        {
            var owner = new GameObject("Owner");
            try
            {
                ShotSpawner spawner = owner.AddComponent<ShotSpawner>();
                MoldMetadata metadata = owner.AddComponent<MoldMetadata>();
                Type factory = typeof(PooledFactory<Func<ShotOrder, Shot>>);
                metadata.EditorBake(new MonoBehaviour[] { spawner }, new[]
                {
                    new FactoryBinding(spawner, "first", factory.AssemblyQualifiedName, "Recipes/Shot"),
                    new FactoryBinding(spawner, "second", factory.AssemblyQualifiedName, "Recipes/Shot")
                });
                Assert.That(Assert.Throws<InvalidOperationException>(() => MoldTestTools.CallMetadata(metadata, spawner, factory, null)).Message,
                    Does.StartWith("SPELS0007"));
            }
            finally { Object.DestroyImmediate(owner); }
        }

        [Test]
        public void AFactoryWithoutABakedBindingReportsSpels0008()
        {
            var owner = new GameObject("Owner");
            try
            {
                ShotSpawner spawner = owner.AddComponent<ShotSpawner>();
                MoldMetadata metadata = owner.AddComponent<MoldMetadata>();
                metadata.EditorBake(new MonoBehaviour[] { spawner }, Array.Empty<FactoryBinding>());
                Assert.That(Assert.Throws<InvalidOperationException>(
                    () => MoldTestTools.CallMetadata(metadata, spawner, typeof(PooledFactory<Func<ShotOrder, Shot>>), null)).Message,
                    Does.StartWith("SPELS0008"));
            }
            finally { Object.DestroyImmediate(owner); }
        }

        [Test]
        public void AComponentThatIsNotOnTheMoldReportsSpels0025()
        {
            var owner = new GameObject("Shot without the component");
            try
            {
                owner.SetActive(false);
                MoldMetadata metadata = owner.AddComponent<MoldMetadata>();
                metadata.EditorBake(Array.Empty<MonoBehaviour>(), Array.Empty<FactoryBinding>());
                ShotLifetime scope = owner.AddComponent<ShotLifetime>();
                var arguments = LifetimeArguments.Create();
                Exception thrown = Assert.Catch(() =>
                {
                    MoldTestTools.Call(scope, "Prepare", null, metadata, null, arguments, null, null, false);
                    MoldTestTools.Call(scope, "BuildPrepared");
                });
                Assert.That(thrown.ToString(), Does.Contain("SPELS0025"));
            }
            finally { Object.DestroyImmediate(owner); }
        }

        static void CreateSpawnerScene()
        {
            if (!AssetDatabase.IsValidFolder(SceneFolder)) AssetDatabase.CreateFolder("Assets", "RecipeUnityTests");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Spawner").AddComponent<ShotSpawner>();
            Assert.That(EditorSceneManager.SaveScene(scene, ScenePath), Is.True);
            MoldBaker.RebuildOpenScenes();
            EditorSceneManager.SaveScene(scene);
        }

        [TearDown]
        public void TearDown() => Delete();

        [UnityTearDown]
        public IEnumerator LeavePlayMode()
        {
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
            Delete();
        }

        static void Delete()
        {
            if (EditorApplication.isPlaying) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string catalogPath = MoldBaker.GeneratedRoot + "/Catalog_" + AssetDatabase.AssetPathToGUID(ScenePath) + ".asset";
            if (AssetDatabase.AssetPathExists(ScenePath)) AssetDatabase.DeleteAsset(catalogPath);
            AssetDatabase.DeleteAsset(SceneFolder);
        }
    }
}
