using DIecast.Lifetimes;
using DIecast.Editor.Inspectors;
using DIecast.Prefabs;
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using NUnit.Framework;
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DIecast.Editor
{
    // シーンに置いた複数の Mold へ重ねるプレビュー（claude-0021）。複製は保存されず、再生に持ち越さず、引数の値で描く。
    public sealed class MoldScenePreviewPlacedTests
    {
        Scene scene;
        string prefabFolder;
        string sceneFolder;
        string catalogPath;

        [SetUp]
        public void SetUp()
        {
            string folder = "MoldScenePreviewPlacedTests-" + Guid.NewGuid().ToString("N");
            catalogPath = null;
            prefabFolder = MoldBaker.PrefabRoot + "/" + folder;
            sceneFolder = "Assets/" + folder;
            AssetDatabase.CreateFolder(MoldBaker.PrefabRoot, folder);
            AssetDatabase.CreateFolder("Assets", folder);
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [TearDown]
        public void TearDown()
        {
            MoldScenePreview.CloseAll();
            if (scene.IsValid()) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (catalogPath != null) AssetDatabase.DeleteAsset(catalogPath);
            AssetDatabase.DeleteAsset(prefabFolder);
            AssetDatabase.DeleteAsset(sceneFolder);
        }

        [Test]
        public void SeveralPlacedMoldsPreviewAtOnceWithTheirOwnArguments()
        {
            GameObject asset = MakePlacedMoldPrefab("Mold");
            MoldMetadata first = Place(asset, "alpha");
            MoldMetadata second = Place(asset, "beta");

            MoldScenePreview.Open(first);
            MoldScenePreview.Open(second);

            Assert.That(MoldScenePreview.PreviewCount, Is.EqualTo(2));
            Assert.That(MoldScenePreview.CloneOf(first).name, Is.EqualTo("Label alpha"));
            Assert.That(MoldScenePreview.CloneOf(second).name, Is.EqualTo("Label beta"));
            Assert.That(MoldScenePreview.FailuresOf(first), Is.Empty);
            // 元には何も書き込まない。
            Assert.That(first.name, Is.EqualTo("Mold"));

            MoldScenePreview.Close(first);
            Assert.That(MoldScenePreview.IsPreviewing(first), Is.False);
            Assert.That(MoldScenePreview.CloneOf(first), Is.Null);
            Assert.That(MoldScenePreview.CloneOf(second), Is.Not.Null);
        }

        [Test]
        public void PartsNeedingOtherDependenciesAreDrawnFromDisplayInputs()
        {
            MoldMetadata placed = Place(MakePlacedMoldPrefab("Mold"), "alpha");
            SetDisplayInput(placed, row: 1, "tinted");

            MoldScenePreview.Open(placed);

            GameObject clone = MoldScenePreview.CloneOf(placed);
            Assert.That(MoldScenePreview.FailuresOf(placed), Is.Empty);
            // 引数だけで決まる部品は実際の見た目。他のサービスを要求する部品は表示入力。
            Assert.That(clone.name, Is.EqualTo("Label alpha"));
            Assert.That(clone.GetComponent<ServiceView>().Applied, Is.EqualTo("tinted"));
            Assert.That(placed.GetComponent<ServiceView>().Applied, Is.Null);
        }

        [Test]
        public void ChangingAnArgumentRebuildsThePreview()
        {
            MoldMetadata placed = Place(MakePlacedMoldPrefab("Mold"), "alpha");
            MoldScenePreview.Open(placed);
            Assert.That(MoldScenePreview.RebuildIfSourceChanged(), Is.False);

            SetArgument(placed, "gamma");

            Assert.That(MoldScenePreview.RebuildIfSourceChanged(), Is.True);
            Assert.That(MoldScenePreview.CloneOf(placed).name, Is.EqualTo("Label gamma"));
        }

        [Test]
        public void ClonesAreExcludedFromTheBakeAndDiscardedBeforePlayMode()
        {
            GameObject asset = MakePlacedMoldPrefab("Mold");
            MoldMetadata first = Place(asset, "alpha");
            MoldMetadata second = Place(asset, "beta");
            int rootCount = scene.GetRootGameObjects().Length;
            MoldScenePreview.Open(first);
            MoldScenePreview.Open(second);
            Assert.That(scene.GetRootGameObjects().Length, Is.EqualTo(rootCount + 2));

            MonoBehaviour[] components = MoldBaker.SceneComponents(scene, out MoldPlacement[] placements);

            Assert.That(components, Is.Empty);
            Assert.That(placements.Select(placement => placement.Metadata), Is.EqualTo(new[] { first, second }));

            MoldScenePreview.HandlePlayModeStateChanged(PlayModeStateChange.ExitingEditMode);

            Assert.That(MoldScenePreview.PreviewCount, Is.EqualTo(0));
            Assert.That(scene.GetRootGameObjects().Length, Is.EqualTo(rootCount));
        }

        [Test]
        public void SavingTheSceneKeepsClonesOutOfTheFileAndRebuildsAfterwards()
        {
            MoldMetadata placed = Place(MakePlacedMoldPrefab("Mold"), "alpha");
            MoldScenePreview.Open(placed);
            string scenePath = sceneFolder + "/Preview.unity";

            Assert.That(EditorSceneManager.SaveScene(scene, scenePath), Is.True);

            // 保存の間は複製が外れるが、プレビューはオンのまま。
            Assert.That(MoldScenePreview.IsPreviewing(placed), Is.True);
            Assert.That(MoldScenePreview.CloneOf(placed), Is.Null);
            Assert.That(File.ReadAllText(scenePath), Does.Not.Contain("(Preview)").And.Not.Contain("Label alpha"));

            MoldScenePreview.Tick();
            Assert.That(MoldScenePreview.CloneOf(placed), Is.Not.Null);
            Assert.That(MoldScenePreview.CloneOf(placed).name, Is.EqualTo("Label alpha"));
        }

        [Test]
        public void ClosingTheSceneClosesOnlyItsPreviews()
        {
            MoldMetadata placed = Place(MakePlacedMoldPrefab("Mold"), "alpha");
            MoldScenePreview.Open(placed);

            Scene other = EditorSceneManager.NewPreviewScene();
            try
            {
                MoldScenePreview.CloseIn(other);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(other);
            }
            Assert.That(MoldScenePreview.PreviewCount, Is.EqualTo(1));

            MoldScenePreview.CloseIn(scene);
            Assert.That(MoldScenePreview.PreviewCount, Is.EqualTo(0));
        }

        [Test]
        public void OnlyPlacedMoldsInTheSceneCanBePreviewed()
        {
            GameObject asset = MakePlacedMoldPrefab("Mold");
            MoldMetadata placed = Place(asset, "alpha");
            var holder = new GameObject("Scene data");
            SceneManager.MoveGameObjectToScene(holder, scene);
            var notPrefab = holder.AddComponent<MoldMetadata>();

            Assert.That(MoldScenePreview.IsPlacedInScene(placed), Is.True);
            Assert.That(MoldScenePreview.IsPlacedInScene(notPrefab), Is.False);
            Assert.That(MoldScenePreview.IsPlacedInScene(asset.GetComponent<MoldMetadata>()), Is.False);

            MoldScenePreview.Open(placed);
            Assert.That(MoldScenePreview.IsPlacedInScene(MoldScenePreview.CloneOf(placed).GetComponent<MoldMetadata>()), Is.False);
        }

        [Test]
        public void ArgumentRunSkipsPartsThatDoNotUseArguments()
        {
            var arguments = new System.Collections.Generic.Dictionary<Type, object> { [typeof(string)] = "alpha" };
            var service = new GameObject("Service");
            var unrelated = new GameObject("Unrelated");
            try
            {
                Assert.That(DIecast.Lifetimes.Lifecycle.ViewPreviewRunner.TryRunFromArguments(service.AddComponent<ServiceView>(), arguments), Is.False);
                Assert.That(DIecast.Lifetimes.Lifecycle.ViewPreviewRunner.TryRunFromArguments(unrelated.AddComponent<ConstantView>(), arguments), Is.False);
                Assert.That(DIecast.Lifetimes.Lifecycle.ViewPreviewRunner.TryRunFromArguments(unrelated.AddComponent<ArgumentView>(), arguments), Is.True);
                Assert.That(unrelated.name, Is.EqualTo("Label alpha"));
            }
            finally
            {
                Object.DestroyImmediate(service);
                Object.DestroyImmediate(unrelated);
            }
        }

        GameObject MakePlacedMoldPrefab(string name)
        {
            var source = new GameObject(name);
            SceneManager.MoveGameObjectToScene(source, scene);
            var components = new MonoBehaviour[] { source.AddComponent<ArgumentView>(), source.AddComponent<ServiceView>() };
            var metadata = source.AddComponent<MoldMetadata>();
            using (var serialized = new SerializedObject(metadata))
            {
                serialized.FindProperty("scopeTypeName").stringValue = typeof(LabelScope).AssemblyQualifiedName;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            MoldArgumentBaker.BakeSlots(metadata, MoldArgumentBaker.ReadDeclaration(metadata, name));
            metadata.EditorBake(components, Array.Empty<FactoryBinding>(), MoldViewInputBaker.Build(metadata, components));
            GameObject asset = PrefabUtility.SaveAsPrefabAsset(source, prefabFolder + "/" + name + ".prefab");
            Object.DestroyImmediate(source);
            return asset;
        }

        MoldMetadata Place(GameObject asset, string label)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
            var metadata = instance.GetComponent<MoldMetadata>();
            SetArgument(metadata, label);
            return metadata;
        }

        static void SetArgument(MoldMetadata metadata, string label)
        {
            using var serialized = new SerializedObject(metadata);
            using SerializedProperty slot = serialized.FindProperty("argumentSlots").GetArrayElementAtIndex(0);
            slot.FindPropertyRelative("assigned").boolValue = true;
            slot.FindPropertyRelative("slot").FindPropertyRelative("value").stringValue = label;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetDisplayInput(MoldMetadata metadata, int row, string value)
        {
            using var serialized = new SerializedObject(metadata);
            using var input = serialized.FindProperty($"viewInputs.Array.data[{row}].inputs.Array.data[0].slot.value");
            Assert.That(input, Is.Not.Null);
            input.stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [MoldArgument(typeof(string))]
        public sealed class LabelScope : LifetimeObject
        {
            protected override void Install(ContainerInstaller installer) { }
            protected override void Register(ComponentRegister register) { }
        }

        // 引数（string）だけで source が決まる部品。
        public sealed class ArgumentView : MonoBehaviour, IViewBindable, IInjectable
        {
            string label;
            public void Injection(InjectableResolver resolver) => resolver.Inject(out label);
            public ViewBinding View => ViewBinding.Of(() => label, text => name = "Label " + text);
        }

        public sealed class PreviewService { public string Label => "service"; }

        // 引数以外のサービスに依存する部品。プレビューでは実物が作れないので、表示入力で描く。
        public sealed class ServiceView : MonoBehaviour, IViewBindable, IInjectable
        {
            PreviewService service;
            public string Applied { get; private set; }
            public void Injection(InjectableResolver resolver) => resolver.Inject(out service);
            public ViewBinding View => ViewBinding.Of(() => service.Label, text => Applied = text);
        }

        // 何も注入しない部品。引数を使わないので、引数でなく表示入力の側で描く。
        public sealed class ConstantView : MonoBehaviour, IViewBindable
        {
            public ViewBinding View => ViewBinding.Of(() => 1, value => name = "Constant " + value);
        }
    }
}
