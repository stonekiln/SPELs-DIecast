#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using DIecast.Tests.Fixtures.MoldInspector;
using NUnit.Framework;
using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DIecast.Editor
{
    /// <summary>Prefab の中に Mold を入れ子で入れる配置を、Bake が止めること（claude-0017）。</summary>
    public sealed class MoldNestingTests
    {
        Scene scene;
        string prefabFolder;
        string outsideFolder;

        [SetUp]
        public void SetUp()
        {
            string folder = "MoldNestingTests-" + Guid.NewGuid().ToString("N");
            prefabFolder = MoldBaker.PrefabRoot + "/" + folder;
            outsideFolder = "Assets/" + folder;
            AssetDatabase.CreateFolder(MoldBaker.PrefabRoot, folder);
            AssetDatabase.CreateFolder("Assets", folder);
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [TearDown]
        public void TearDown()
        {
            if (scene.IsValid()) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // 2つのフォルダの Prefab は互いを入れ子で参照する。1つずつ消すと、残った側が再インポートされて
            // 「入れ子先が無い」Error ログを出し、テストが失敗する。まとめて消す。
            AssetDatabase.DeleteAssets(new[] { prefabFolder, outsideFolder }, new System.Collections.Generic.List<string>());
        }

        [Test]
        public void BakeStopsWhenAMoldContainsAnotherMold()
        {
            string inner = SavePrefab(prefabFolder, "Inner");
            SavePrefab(prefabFolder, "Outer", inner);

            string message = Assert.Throws<BuildFailedException>(() => MoldBaker.PrepareBuild(Array.Empty<string>())).Message;
            Assert.That(message, Does.Contain(inner));
            Assert.That(message, Does.Contain("SPELS0071"));
            Assert.That(message, Does.Contain(prefabFolder + "/Outer.prefab"));
        }

        [Test]
        public void MoldNestedThroughAnOrdinaryPrefabIsAlsoRejected()
        {
            string inner = SavePrefab(prefabFolder, "Inner");
            string ordinary = SavePrefab(outsideFolder, "Ordinary", inner);
            string outer = SavePrefab(prefabFolder, "Outer", ordinary);

            Assert.That(Assert.Throws<BuildFailedException>(() => Validate(outer)).Message, Does.Contain(inner));
        }

        [Test]
        public void OrdinaryPrefabOutsideTheMoldFolderCanBeNested()
        {
            string ordinary = SavePrefab(outsideFolder, "Ordinary");
            string outer = SavePrefab(prefabFolder, "Outer", ordinary);

            Assert.DoesNotThrow(() => Validate(outer));
        }

        [Test]
        public void VariantOfAMoldIsNotANestedMold()
        {
            string baseMold = SavePrefab(prefabFolder, "Base");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(baseMold), scene);
            string variant = prefabFolder + "/Variant.prefab";
            PrefabUtility.SaveAsPrefabAsset(instance, variant);
            Object.DestroyImmediate(instance);

            Assert.DoesNotThrow(() => Validate(variant));
        }

        static void Validate(string assetPath)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(assetPath);
            try { MoldBaker.ValidateNoNestedMold(root, assetPath); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // nestedAssetPath があれば、それを子として入れ子にした Prefab を保存する。
        string SavePrefab(string folder, string name, string nestedAssetPath = null)
        {
            var source = new GameObject(name);
            SceneManager.MoveGameObjectToScene(source, scene);
            source.AddComponent<MoldInspectorDemoView>();
            if (nestedAssetPath != null)
                PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(nestedAssetPath), source.transform);
            string path = folder + "/" + name + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(source, path);
            Object.DestroyImmediate(source);
            return path;
        }
    }
}
