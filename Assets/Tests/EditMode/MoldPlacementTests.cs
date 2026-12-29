#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using DIecast.Editor.Processing;
using DIecast.Prefabs;
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using DIecast.Tests.Fixtures.MoldInspector;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DIecast.Editor
{
    public sealed class MoldPlacementTests
    {
        Scene scene;
        string prefabFolder;
        string sceneFolder;
        string catalogPath;

        [SetUp]
        public void SetUp()
        {
            string folder = "MoldPlacementTests-" + Guid.NewGuid().ToString("N");
            catalogPath = null;
            prefabFolder = MoldBaker.PrefabRoot + "/" + folder;
            sceneFolder = "Assets/" + folder;
            AssetDatabase.CreateFolder(MoldBaker.PrefabRoot, folder);
            AssetDatabase.CreateFolder("Assets", folder);
            // batchmode の起動時は未保存の無題シーンがあり、Additive では作れない。Single で作り直して使う。
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [TearDown]
        public void TearDown()
        {
            // 最後の1つのシーンは閉じられないので、空のシーンに置き換えて、このテストのシーンを手放す。
            if (scene.IsValid()) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (catalogPath != null) AssetDatabase.DeleteAsset(catalogPath);
            AssetDatabase.DeleteAsset(prefabFolder);
            AssetDatabase.DeleteAsset(sceneFolder);
        }

        [Test]
        public void SceneBakeSavesPlacementsInHierarchyOrderAndKeepsRootComponentsSeparate()
        {
            GameObject mold = MakePrefab(prefabFolder, "Mold", typeof(NoArgumentsScope));
            GameObject outside = MakePrefab(sceneFolder, "Ordinary", typeof(NoArgumentsScope));
            GameObject root = Instantiate(outside);
            GameObject parent = Instantiate(mold, root.transform);
            GameObject gap = MakeObject("Gap");
            gap.transform.SetParent(parent.transform);
            GameObject child = Instantiate(mold, gap.transform);
            GameObject preview = Instantiate(mold);
            preview.hideFlags = HideFlags.HideAndDontSave;
            GameObject previewPart = MakeObject("Preview part");
            previewPart.AddComponent<MoldInspectorDemoView>();
            previewPart.transform.SetParent(root.transform);
            previewPart.hideFlags = HideFlags.HideAndDontSave;

            MonoBehaviour[] components = MoldBaker.SceneComponents(scene, out MoldPlacement[] placements);
            Assert.That(components, Is.EqualTo(new[] { root.GetComponent<MoldInspectorDemoView>() }));
            Assert.That(placements.Select(placement => placement.Metadata.gameObject), Is.EqualTo(new[] { parent, child }));
            Assert.That(placements[0].Parent, Is.Null);
            Assert.That(placements[1].Parent, Is.SameAs(placements[0].Metadata));

            string scenePath = sceneFolder + "/Placement.unity";
            Assert.That(EditorSceneManager.SaveScene(scene, scenePath), Is.True);
            catalogPath = MoldBaker.GeneratedRoot + "/Catalog_" + AssetDatabase.AssetPathToGUID(scenePath) + ".asset";
            MoldBaker.PrepareBuild(new[] { scenePath });
            MoldBaker.ProcessScene(scene);
            var metadata = scene.GetRootGameObjects().Single(instance => instance.GetComponent<MoldSceneBootstrap>()).GetComponent<MoldMetadata>();
            Assert.That(metadata.Components, Is.EqualTo(components));
            Assert.That(metadata.PlacedMolds.Select(placement => placement.Metadata.gameObject), Is.EqualTo(new[] { parent, child }));
            Assert.That(metadata.PlacedMolds[1].Parent, Is.SameAs(parent.GetComponent<MoldMetadata>()));
        }

        // Play Mode に入るたびに開いているシーンを Bake するので、Unity のテスト用の一時シーン（InitTestScene<GUID>.unity）には、
        // 毎回別の名前の空の Catalog と Scene Data を作らない。
        [Test]
        public void RebuildOpenScenesLeavesAUnityTestSceneWithoutSpelsContentAlone()
        {
            // テストの実行役の MonoBehaviour だけがあるシーン（SPELs とは無関係）。
            new GameObject("Code-based tests runner").AddComponent<UnrelatedBehaviour>();
            string scenePath = sceneFolder + "/InitTestScene" + System.Guid.NewGuid().ToString("N") + ".unity";
            Assert.That(EditorSceneManager.SaveScene(scene, scenePath), Is.True);
            catalogPath = MoldBaker.GeneratedRoot + "/Catalog_" + AssetDatabase.AssetPathToGUID(scenePath) + ".asset";
            MoldBaker.RebuildOpenScenes();
            Assert.That(AssetDatabase.LoadMainAssetAtPath(catalogPath), Is.Null, "テスト用の一時シーンに Catalog が作られた");
            Assert.That(scene.GetRootGameObjects().Any(root => root.GetComponent<MoldSceneBootstrap>()), Is.False, "テスト用の一時シーンに Scene Data が作られた");
        }

        // 挙動は変えない: テスト用の一時シーンでない普通のシーンは、SPELs と無関係でも空の Catalog を作る
        // （Build Settings にないシーンを BuildPlayer に直接渡す呼び出しが、この Catalog に頼っている）。
        [Test]
        public void RebuildOpenScenesStillCreatesAnEmptyCatalogForAnOrdinarySceneWithoutSpelsContent()
        {
            new GameObject("Unrelated").AddComponent<UnrelatedBehaviour>();
            string scenePath = sceneFolder + "/Ordinary.unity";
            Assert.That(EditorSceneManager.SaveScene(scene, scenePath), Is.True);
            catalogPath = MoldBaker.GeneratedRoot + "/Catalog_" + AssetDatabase.AssetPathToGUID(scenePath) + ".asset";
            MoldBaker.RebuildOpenScenes();
            Assert.That(AssetDatabase.LoadMainAssetAtPath(catalogPath), Is.Not.Null);
        }

        // テスト用の一時シーンでも、置いた Mold があれば従来どおり Bake する。
        [Test]
        public void RebuildOpenScenesStillBakesAUnityTestSceneWithAPlacedMold()
        {
            Instantiate(MakePrefab(prefabFolder, "Mold", typeof(NoArgumentsScope)));
            string scenePath = sceneFolder + "/InitTestScene" + System.Guid.NewGuid().ToString("N") + ".unity";
            Assert.That(EditorSceneManager.SaveScene(scene, scenePath), Is.True);
            catalogPath = MoldBaker.GeneratedRoot + "/Catalog_" + AssetDatabase.AssetPathToGUID(scenePath) + ".asset";
            MoldBaker.RebuildOpenScenes();
            Assert.That(AssetDatabase.LoadMainAssetAtPath(catalogPath), Is.Not.Null);
        }

        public sealed class UnrelatedBehaviour : MonoBehaviour { }

        [Test]
        public void RebuildOpenScenesStillBakesASceneWithAPlacedMold()
        {
            Instantiate(MakePrefab(prefabFolder, "Mold", typeof(NoArgumentsScope)));
            string scenePath = sceneFolder + "/Placed.unity";
            Assert.That(EditorSceneManager.SaveScene(scene, scenePath), Is.True);
            catalogPath = MoldBaker.GeneratedRoot + "/Catalog_" + AssetDatabase.AssetPathToGUID(scenePath) + ".asset";
            MoldBaker.RebuildOpenScenes();
            Assert.That(AssetDatabase.LoadMainAssetAtPath(catalogPath), Is.Not.Null);
            Assert.That(scene.GetRootGameObjects().Any(root => root.GetComponent<MoldSceneBootstrap>()), Is.True);
        }

        [Test]
        public void BuildKeepsPlacementsAfterPrefabLinksAndEditorOnlyObjectsAreStripped()
        {
            GameObject mold = MakePrefab(prefabFolder, "Mold", typeof(NoArgumentsScope));
            GameObject removedRoot = MakeObject("Editor only");
            removedRoot.tag = "EditorOnly";
            GameObject holder = MakeObject("Holder");
            GameObject removedSibling = Instantiate(mold, holder.transform);
            removedSibling.tag = "EditorOnly";
            GameObject plain = MakeObject("Mold");
            plain.transform.SetParent(holder.transform);
            plain.AddComponent<MoldInspectorDemoView>();
            GameObject parent = Instantiate(mold, holder.transform);
            GameObject child = Instantiate(mold, parent.transform);
            string scenePath = sceneFolder + "/Stripped.unity";
            Assert.That(EditorSceneManager.SaveScene(scene, scenePath), Is.True);
            catalogPath = MoldBaker.GeneratedRoot + "/Catalog_" + AssetDatabase.AssetPathToGUID(scenePath) + ".asset";
            MoldBaker.PrepareBuild(new[] { scenePath });

            // ビルドが渡すシーンと同じく、EditorOnly を取り除き、Prefab のつながりを外す。
            Object.DestroyImmediate(removedRoot);
            Object.DestroyImmediate(removedSibling);
            PrefabUtility.UnpackPrefabInstance(parent, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            if (PrefabUtility.IsAnyPrefabInstanceRoot(child))
                PrefabUtility.UnpackPrefabInstance(child, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            Assert.That(PrefabUtility.IsPartOfPrefabInstance(parent) || PrefabUtility.IsPartOfPrefabInstance(child), Is.False);

            MoldBaker.ProcessScene(scene);
            var metadata = scene.GetRootGameObjects().Single(instance => instance.GetComponent<MoldSceneBootstrap>()).GetComponent<MoldMetadata>();
            Assert.That(metadata.PlacedMolds.Select(placement => placement.Metadata.gameObject), Is.EqualTo(new[] { parent, child }));
            Assert.That(metadata.PlacedMolds[1].Parent, Is.SameAs(parent.GetComponent<MoldMetadata>()));
            Assert.That(metadata.Components, Is.EqualTo(new MonoBehaviour[] { plain.GetComponent<MoldInspectorDemoView>() }));
        }

        [Test]
        public void PlacedMoldsAreRecognizedWithoutMetadataAndRejectSceneAddedComponents()
        {
            GameObject unbaked = Instantiate(MakePrefab(prefabFolder, "Unbaked", null));
            Assert.That(Assert.Throws<BuildFailedException>(() => MoldBaker.SceneComponents(scene, out _)).Message,
                Does.Contain("SPELS0010"));
            Object.DestroyImmediate(unbaked);

            GameObject placed = Instantiate(MakePrefab(prefabFolder, "Mold", typeof(NoArgumentsScope)));
            placed.AddComponent<MoldInspectorDemoView>();
            Assert.That(Assert.Throws<BuildFailedException>(() => MoldBaker.SceneComponents(scene, out _)).Message,
                Does.Contain("SPELS0075"));
        }

        [Test]
        public void PlacedMoldRejectsUnassignedArgumentsButAcceptsAnExplicitZero()
        {
            var placed = Instantiate(MakePrefab(prefabFolder, "Mold", typeof(TwoArgumentsScope))).GetComponent<MoldMetadata>();
            Assert.That(placed.ScopeType, Is.EqualTo(typeof(TwoArgumentsScope)));
            Assert.That(placed.ArgumentSlots.Count, Is.EqualTo(2));
            Assert.That(Assert.Throws<BuildFailedException>(() => MoldBaker.SceneComponents(scene, out _)).Message, Does.Contain("SPELS0012"));
            using (var serialized = new SerializedObject(placed))
            {
                using SerializedProperty slots = serialized.FindProperty("argumentSlots");
                for (int i = 0; i < slots.arraySize; i++)
                {
                    using SerializedProperty slot = slots.GetArrayElementAtIndex(i);
                    using SerializedProperty assigned = slot.FindPropertyRelative("assigned");
                    assigned.boolValue = true;
                    using SerializedProperty payload = slot.FindPropertyRelative("slot");
                    using SerializedProperty value = payload.FindPropertyRelative("value");
                    if (value.propertyType == SerializedPropertyType.String) value.stringValue = "明示入力";
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            MoldArgumentBaker.BakeSlots(placed, new[] { typeof(string), typeof(int) });
            Assert.That(placed.ArgumentSlots[1].Value, Is.EqualTo(0));
            Assert.That(placed.ArgumentSlots[1].IsAssigned, Is.True);
            Assert.DoesNotThrow(() => MoldBaker.SceneComponents(scene, out _));
        }

        [Test]
        public void RuntimeOnlyArgumentsCanBeDeclaredButHaveNoSlot()
        {
            var metadata = MakeObject("RuntimeOnly").AddComponent<MoldMetadata>();
            SetScopeType(metadata, typeof(UnsupportedArgumentScope));
            Type[] declaration = MoldArgumentBaker.ReadDeclaration(metadata, "RuntimeOnly");
            Assert.That(declaration, Is.EqualTo(new[] { typeof(Dictionary<int, string>) }));
            MoldArgumentBaker.BakeSlots(metadata, declaration);
            Assert.That(metadata.ArgumentSlots, Is.Empty);
        }

        [Test]
        public void RuntimeOnlyArgumentsMakeThePlacementAnError()
        {
            GameObject mold = MakePrefab(prefabFolder, "RuntimeOnlyMold", typeof(UnsupportedArgumentScope));
            Instantiate(mold);
            Assert.That(Assert.Throws<BuildFailedException>(() => MoldBaker.SceneComponents(scene, out _)).Message,
                Does.Contain("SPELS0058"));
        }

        [Test]
        public void DiagnoseRuntimeOnlyGivesTheSameReasonAsTheBakeWithoutThrowing()
        {
            var runtimeOnly = MakeObject("RuntimeOnly").AddComponent<MoldMetadata>();
            SetScopeType(runtimeOnly, typeof(UnsupportedArgumentScope));
            Assert.That(MoldArgumentBaker.DiagnoseRuntimeOnly(runtimeOnly, out bool invalid), Does.Contain("SPELS0058").And.Contain("Dictionary"));
            Assert.That(invalid, Is.False);

            var ordinary = MakeObject("Ordinary").AddComponent<MoldMetadata>();
            SetScopeType(ordinary, typeof(TwoArgumentsScope));
            Assert.That(MoldArgumentBaker.DiagnoseRuntimeOnly(ordinary, out _), Is.Null);

            // スコープ型が未設定の間は、型の問題とは別の話なので、ここでは何も言わない。
            var unset = MakeObject("Unset").AddComponent<MoldMetadata>();
            Assert.That(MoldArgumentBaker.DiagnoseRuntimeOnly(unset, out _), Is.Null);
        }

        [Test]
        public void PlacedMoldCheckReportsRuntimeOnlyArgumentsOnceUntilTheyAreFixed()
        {
            GameObject runtimeOnly = MakePrefab(prefabFolder, "RuntimeOnlyMold", typeof(UnsupportedArgumentScope));
            GameObject ordinary = MakePrefab(prefabFolder, "OrdinaryMold", typeof(NoArgumentsScope));
            Instantiate(ordinary);
            Assert.That(PlacedMoldChecker.Check(), Is.Zero);

            GameObject placed = Instantiate(runtimeOnly);
            LogAssert.Expect(LogType.Error, new Regex("SPELS0058"));
            Assert.That(PlacedMoldChecker.Check(), Is.EqualTo(1));
            // 同じ内容は繰り返さない。2回目にもエラーが出れば、LogAssert の期待が無いのでこのテストは失敗する。
            Assert.That(PlacedMoldChecker.Check(), Is.EqualTo(1));

            Object.DestroyImmediate(placed);
            Assert.That(PlacedMoldChecker.Check(), Is.Zero);
        }

        [Test]
        public void PlacedMoldCheckIgnoresPreviewClones()
        {
            GameObject runtimeOnly = MakePrefab(prefabFolder, "RuntimeOnlyMold", typeof(UnsupportedArgumentScope));
            // プレビューの複製は HideAndDontSave で、保存も Bake もされない。
            Instantiate(runtimeOnly).hideFlags = HideFlags.HideAndDontSave;
            Assert.That(PlacedMoldChecker.Check(), Is.Zero);
        }

        [Test]
        public void PlacedMoldCheckLeavesFactoryOnlyMoldsInThePrefabFolderAlone()
        {
            // Factory で生成するだけの Mold は、同じ型の引数でも問題ない。シーンに置かない限り報告しない。
            MakePrefab(prefabFolder, "RuntimeOnlyMold", typeof(UnsupportedArgumentScope));
            Assert.That(PlacedMoldChecker.Check(), Is.Zero);
        }

        [Test]
        public void FactoryMatchesUnorderedParametersWithoutTheResultType()
        {
            var paths = new HashSet<string> { "Mold" };
            var declarations = new Dictionary<string, Type[]> { ["Mold"] = new[] { typeof(string), typeof(int) } };
            Assert.DoesNotThrow(() => MoldBaker.ValidateType(typeof(FactoryOwner), paths, declarations));
            declarations["Mold"] = new[] { typeof(int), typeof(float) };
            string error = Assert.Throws<BuildFailedException>(() => MoldBaker.ValidateType(typeof(FactoryOwner), paths, declarations)).Message;
            Assert.That(error, Does.Contain("System.Single").And.Contain("System.String"));
            declarations["Mold"] = null;
            Assert.That(Assert.Throws<BuildFailedException>(() => MoldBaker.ValidateType(typeof(FactoryOwner), paths, declarations)).Message,
                Does.Contain("SPELS0004"));
        }

        GameObject MakeObject(string name)
        {
            var instance = new GameObject(name);
            SceneManager.MoveGameObjectToScene(instance, scene);
            return instance;
        }

        GameObject MakePrefab(string folder, string name, Type scope)
        {
            GameObject source = MakeObject(name);
            var view = source.AddComponent<MoldInspectorDemoView>();
            if (scope != null)
            {
                var metadata = source.AddComponent<MoldMetadata>();
                SetScopeType(metadata, scope);
                MoldArgumentBaker.BakeSlots(metadata, MoldArgumentBaker.ReadDeclaration(metadata, name));
                metadata.EditorBake(new MonoBehaviour[] { view }, Array.Empty<FactoryBinding>());
            }
            GameObject asset = PrefabUtility.SaveAsPrefabAsset(source, folder + "/" + name + ".prefab");
            Object.DestroyImmediate(source);
            return asset;
        }

        GameObject Instantiate(GameObject asset, Transform parent = null)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
            if (parent) instance.transform.SetParent(parent);
            return instance;
        }

        static void SetScopeType(MoldMetadata metadata, Type scope)
        {
            using var serialized = new SerializedObject(metadata);
            serialized.FindProperty("scopeTypeName").stringValue = scope.AssemblyQualifiedName;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public class NoArgumentsScope : LifetimeObject
        {
            protected override void Install(ContainerInstaller installer) { }
            protected override void Register(ComponentRegister register) { }
        }

        [MoldArgument(typeof(int))]
        [MoldArgument(typeof(string))]
        public sealed class TwoArgumentsScope : NoArgumentsScope { }

        [MoldArgument(typeof(Dictionary<int, string>))]
        public sealed class UnsupportedArgumentScope : NoArgumentsScope { }

        public sealed class FactoryOwner : MonoBehaviour, ILifetimeSpawner
        {
            [Mold("Mold")] Factory<Func<int, string, MoldInspectorDemoView>> factory;

            public void SpawnConfigure(SpawnerBuilder builder)
                => builder.Register().Inject(out factory);
        }
    }
}
