using DIecast.Lifetimes;
using DIecast.Prefabs;
using DIecast.Prefabs.Catalogs;
using DIecast.Prefabs.Catalogs.Entries;
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using DIecast.Scopes.Roots;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer.Unity;

namespace DIecast.Editor
{
    public static class MoldBaker
    {
        /// <summary>Mold を置くフォルダ。プロジェクトごとに ProjectSettings で変えられる。</summary>
        public static string PrefabRoot => MoldSettings.PrefabRoot;
        /// <summary>シーンごとのカタログの置き場所。どのプロジェクトでも同じ場所に固定する。</summary>
        public const string GeneratedRoot = "Assets/SPELs-DIecast/Generated";
        internal static bool Baking { get; private set; }
        internal static readonly HashSet<string> WrittenPrefabs = new(StringComparer.Ordinal);

        public static IEnumerable<FieldInfo> Fields(Type componentType)
        {
            for (Type current = componentType; current != null && current != typeof(MonoBehaviour); current = current.BaseType)
            {
                foreach (FieldInfo field in current.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)) yield return field;
            }
        }

        public static void ValidateType(Type componentType, ISet<string> knownPaths)
        {
            if (typeof(IViewBindable).IsAssignableFrom(componentType) && typeof(IViewUpdatable).IsAssignableFrom(componentType))
                throw new BuildFailedException(componentType.FullName + ": IViewBindable と IViewUpdatable を同時に実装できません。");

            HashSet<string> factoryNames = new(StringComparer.Ordinal);
            foreach (FieldInfo field in Fields(componentType))
            {
                bool isFactory = typeof(IMoldFactory).IsAssignableFrom(field.FieldType);
                MoldAttribute attribute = field.GetCustomAttribute<MoldAttribute>();
                if (!isFactory && attribute == null) continue;
                string location = componentType.FullName + "." + field.Name;
                if (!isFactory || field.FieldType.IsInterface || field.FieldType.IsAbstract)
                    throw new BuildFailedException(location + ": Mold属性は対応するFactoryフィールドに付けてください。");
                if (!typeof(ILifetimeSpawner).IsAssignableFrom(componentType))
                    throw new BuildFailedException(location + ": 所有コンポーネントにILifetimeSpawnerが必要です。");
                if (field.IsStatic || field.IsInitOnly || field.IsLiteral)
                    throw new BuildFailedException(location + ": Factoryは書き込み可能なインスタンスフィールドにしてください。");
                if (attribute == null) throw new BuildFailedException(location + ": Mold属性がありません。");
                Type definition = field.FieldType.IsGenericType ? field.FieldType.GetGenericTypeDefinition() : field.FieldType;
                bool returnsValue = definition == typeof(Factory<>) || definition == typeof(Factory<,>) ||
                    definition == typeof(Factory<,,>) || definition == typeof(Factory<,,,>);
                bool returnsVoid = definition == typeof(ActionFactory) || definition == typeof(ActionFactory<>) ||
                    definition == typeof(ActionFactory<,>) || definition == typeof(ActionFactory<,,>);
                if (!returnsValue && !returnsVoid) throw new BuildFailedException(location + ": 未対応のFactory型です。");
                Type[] genericArguments = field.FieldType.GetGenericArguments();
                Type[] parameters = returnsValue ? genericArguments.Take(genericArguments.Length - 1).ToArray() : genericArguments;
                if (parameters.Distinct().Count() != parameters.Length)
                    throw new BuildFailedException(location + ": 同じ型の引数は複数指定できません。意味ごとの型で包んでください。");
                if (parameters.Any(parameter => parameter == typeof(global::DIecast.Lifetimes.Pooling.LifetimeArguments) || parameter == typeof(global::DIecast.Lifetimes.LifecycleEventHub)))
                    throw new BuildFailedException(location + ": SPELs-DIecast管理用の型を引数にできません。");
                if (!factoryNames.Add(field.Name)) throw new BuildFailedException(location + ": 基底クラスのFactoryフィールドを同名で隠蔽できません。");
                string logicalPath;
                try { logicalPath = MoldPath.Normalize(attribute.Path); }
                catch (ArgumentException exception) { throw new BuildFailedException(location + ": " + exception.Message); }
                if (!knownPaths.Contains(logicalPath))
                    throw new BuildFailedException(location + ": 対応するPrefabがありません: " + logicalPath + "（Moldを置くフォルダ: " + PrefabRoot
                        + (AssetDatabase.IsValidFolder(PrefabRoot) ? "）" : "、このフォルダがありません）"));
            }
        }

        static Dictionary<string, string> Index()
        {
            Dictionary<string, string> index = new(StringComparer.Ordinal);
            // フォルダが無いのは「Mold をまだ置いていない」状態で、導入直後のプロジェクトは必ずこうなる。
            // ここで止めると Mold を使わないプロジェクトの Play まで止まるので、空として扱う。
            // Mold を参照するのにフォルダが無い場合は、参照ごとの「対応するPrefabがありません」で止まる。
            if (!AssetDatabase.IsValidFolder(PrefabRoot)) return index;
            HashSet<string> portableNames = new(StringComparer.OrdinalIgnoreCase);
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabRoot }))
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                if (!assetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) continue;
                string logicalPath = assetPath.Substring(PrefabRoot.Length + 1);
                logicalPath = logicalPath.Substring(0, logicalPath.Length - ".prefab".Length);
                logicalPath = MoldPath.Normalize(logicalPath);
                if (!portableNames.Add(logicalPath)) throw new BuildFailedException("大小文字だけ異なるMoldパスがあります: " + logicalPath);
                index.Add(logicalPath, assetPath);
            }
            return index;
        }

        static void ValidateAllTypes(Dictionary<string, string> index)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:VContainerSettings"))
            {
                VContainerSettings settings = AssetDatabase.LoadAssetAtPath<VContainerSettings>(AssetDatabase.GUIDToAssetPath(guid));
                if (settings && settings.RootLifetimeScope is RootLifetimeScope)
                    throw new BuildFailedException("VContainerSettingsのRootLifetimeScopeにSPELs-DIecastのRootLifetimeScopeが設定されています。Rootはシーンのデータから作られるため、この設定を解除してください: " + AssetDatabase.GetAssetPath(settings));
            }
            HashSet<string> playerAssemblies = new(CompilationPipeline.GetAssemblies(AssembliesType.Player).Select(assembly => assembly.name));
            HashSet<string> paths = new(index.Keys, StringComparer.Ordinal);
            foreach (Type componentType in TypeCache.GetTypesDerivedFrom<MonoBehaviour>())
            {
                if (!componentType.ContainsGenericParameters && playerAssemblies.Contains(componentType.Assembly.GetName().Name))
                    ValidateType(componentType, paths);
            }
        }

        static FactoryBinding[] Bindings(MonoBehaviour[] targets, Dictionary<string, string> index)
        {
            List<FactoryBinding> bindings = new();
            HashSet<string> paths = new(index.Keys, StringComparer.Ordinal);
            foreach (MonoBehaviour component in targets)
            {
                if (!component) throw new BuildFailedException("Missing ScriptがあるためMoldを生成できません。");
                ValidateType(component.GetType(), paths);
                foreach (FieldInfo field in Fields(component.GetType()))
                {
                    MoldAttribute attribute = field.GetCustomAttribute<MoldAttribute>();
                    if (attribute != null)
                        bindings.Add(new(component, field.Name, field.FieldType.AssemblyQualifiedName, MoldPath.Normalize(attribute.Path)));
                }
            }
            return bindings.ToArray();
        }

        static MonoBehaviour[] Components(GameObject root)
            => root.GetComponentsInChildren<MonoBehaviour>(true)
                .Where(component => component is not MoldMetadata && component is not MoldSceneBootstrap).ToArray();

        static void BakePrefabs(Dictionary<string, string> index)
        {
            foreach (string assetPath in index.Values.OrderBy(path => path, StringComparer.Ordinal))
            {
                GameObject root = PrefabUtility.LoadPrefabContents(assetPath);
                try
                {
                    MonoBehaviour[] components = Components(root);
                    if (components.Any(component => component is global::DIecast.Scopes.LifetimeObject))
                        throw new BuildFailedException(assetPath + ": Mold内にLifetimeObjectを直接配置しないでください。");
                    FactoryBinding[] bindings = Bindings(components, index);
                    bool added = !root.TryGetComponent(out MoldMetadata metadata);
                    if (added) metadata = root.AddComponent<MoldMetadata>();
                    string previous = EditorJsonUtility.ToJson(metadata);
                    metadata.EditorBake(components, bindings, MoldViewInputBaker.Build(metadata, components));
                    if (added || previous != EditorJsonUtility.ToJson(metadata))
                    {
                        WrittenPrefabs.Add(assetPath);
                        PrefabUtility.SaveAsPrefabAsset(root, assetPath);
                    }
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }

        public static MoldEntry[] Collect(IEnumerable<string> roots, IReadOnlyDictionary<string, MoldMetadata> prefabs)
        {
            HashSet<string> visited = new(StringComparer.Ordinal);
            Queue<string> pending = new(roots);
            while (pending.Count != 0)
            {
                string logicalPath = MoldPath.Normalize(pending.Dequeue());
                if (!visited.Add(logicalPath)) continue;
                if (!prefabs.TryGetValue(logicalPath, out MoldMetadata prefab) || !prefab)
                    throw new BuildFailedException("依存先Moldがありません: " + logicalPath);
                foreach (FactoryBinding binding in prefab.Bindings) pending.Enqueue(binding.Path);
            }
            return visited.OrderBy(path => path, StringComparer.Ordinal).Select(path => new MoldEntry(path, prefabs[path])).ToArray();
        }

        static string CatalogPath(Scene scene)
        {
            if (string.IsNullOrEmpty(scene.path)) throw new BuildFailedException("SPELs-DIecastを使うシーンを保存してください。");
            return GeneratedRoot + "/Catalog_" + AssetDatabase.AssetPathToGUID(scene.path) + ".asset";
        }

        static MonoBehaviour[] SceneComponents(Scene scene)
            => scene.GetRootGameObjects().SelectMany(root => Components(root)).ToArray();

        static void StampScene(Scene scene, PrefabCatalog catalog, Dictionary<string, string> index)
        {
            MoldSceneBootstrap bootstrap = scene.GetRootGameObjects().Select(root => root.GetComponent<MoldSceneBootstrap>()).FirstOrDefault(component => component);
            if (!bootstrap)
            {
                GameObject holder = new("[SPELs-DIecast] Scene Data");
                SceneManager.MoveGameObjectToScene(holder, scene);
                bootstrap = holder.AddComponent<MoldSceneBootstrap>();
            }
            if (!bootstrap.TryGetComponent(out MoldMetadata metadata)) metadata = bootstrap.gameObject.AddComponent<MoldMetadata>();
            string previousMetadata = EditorJsonUtility.ToJson(metadata);
            string previousBootstrap = EditorJsonUtility.ToJson(bootstrap);
            MonoBehaviour[] components = SceneComponents(scene);
            metadata.EditorBake(components, Bindings(components, index), MoldViewInputBaker.Build(metadata, components));
            bootstrap.EditorConfigure(metadata, catalog);
            if (previousMetadata != EditorJsonUtility.ToJson(metadata) || previousBootstrap != EditorJsonUtility.ToJson(bootstrap))
            {
                EditorUtility.SetDirty(metadata);
                EditorUtility.SetDirty(bootstrap);
                EditorSceneManager.MarkSceneDirty(scene);
            }
        }

        static void BakeScene(Scene scene, Dictionary<string, string> index, bool stamp = true)
        {
            MonoBehaviour[] components = SceneComponents(scene);
            FactoryBinding[] bindings = Bindings(components, index);
            Dictionary<string, MoldMetadata> prefabs = index.ToDictionary(pair => pair.Key,
                pair => AssetDatabase.LoadAssetAtPath<GameObject>(pair.Value).GetComponent<MoldMetadata>(), StringComparer.Ordinal);
            MoldEntry[] entries = Collect(bindings.Select(binding => binding.Path), prefabs);
            List<MoldDependency> dependencies = new();
            foreach (FactoryBinding binding in bindings)
                dependencies.Add(new("Scene: " + scene.path, HierarchyPath(binding.Owner.transform) + ": " + binding.Owner.GetType().Name + "." + binding.FieldName, binding.Path));
            foreach (MoldEntry entry in entries)
            {
                foreach (FactoryBinding binding in entry.Prefab.Bindings)
                    dependencies.Add(new(entry.Path, HierarchyPath(binding.Owner.transform) + ": " + binding.Owner.GetType().Name + "." + binding.FieldName, binding.Path));
            }
            string catalogPath = CatalogPath(scene);
            PrefabCatalog catalog = AssetDatabase.LoadAssetAtPath<PrefabCatalog>(catalogPath);
            if (!catalog)
            {
                Directory.CreateDirectory(GeneratedRoot);
                AssetDatabase.Refresh();
                catalog = ScriptableObject.CreateInstance<PrefabCatalog>();
                AssetDatabase.CreateAsset(catalog, catalogPath);
            }
            string previous = EditorJsonUtility.ToJson(catalog);
            catalog.EditorSetEntries(entries, dependencies.ToArray());
            if (previous != EditorJsonUtility.ToJson(catalog)) EditorUtility.SetDirty(catalog);
            if (stamp) StampScene(scene, catalog, index);
        }

        static string HierarchyPath(Transform target)
            => target.parent ? HierarchyPath(target.parent) + "/" + target.name : target.name;

        public static void PrepareBuild(IEnumerable<string> scenePaths)
        {
            if (Baking) return;
            Baking = true;
            try
            {
                Dictionary<string, string> index = Index();
                ValidateAllTypes(index);
                BakePrefabs(index);
                foreach (string scenePath in scenePaths.Distinct())
                {
                    Scene preview = EditorSceneManager.OpenPreviewScene(scenePath);
                    try { BakeScene(preview, index, false); }
                    finally { EditorSceneManager.ClosePreviewScene(preview); }
                }
                AssetDatabase.SaveAssets();
            }
            finally { Baking = false; }
        }

        [MenuItem("SPELs-DIecast/Rebuild open scenes")]
        public static void RebuildOpenScenes()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Editモードで実行してください。");
            if (Baking) return;
            Baking = true;
            try
            {
                Dictionary<string, string> index = Index();
                ValidateAllTypes(index);
                BakePrefabs(index);
                for (int sceneIndex = 0; sceneIndex < SceneManager.sceneCount; sceneIndex++)
                {
                    Scene scene = SceneManager.GetSceneAt(sceneIndex);
                    if (scene.isLoaded && !string.IsNullOrEmpty(scene.path)) BakeScene(scene, index);
                    else if (scene.isLoaded && SceneComponents(scene).Any(component => component is ILifetimeSpawner))
                        throw new BuildFailedException("SPELs-DIecastを使うシーンを先に保存してください。");
                }
                AssetDatabase.SaveAssets();
            }
            finally { Baking = false; }
        }

        internal static void RefreshPrefabs()
        {
            if (Baking || !AssetDatabase.IsValidFolder(PrefabRoot)) return;
            Baking = true;
            try
            {
                Dictionary<string, string> index = Index();
                ValidateAllTypes(index);
                BakePrefabs(index);
                AssetDatabase.SaveAssets();
            }
            finally { Baking = false; }
        }

        public static void ProcessScene(Scene scene)
        {
            PrefabCatalog catalog = AssetDatabase.LoadAssetAtPath<PrefabCatalog>(CatalogPath(scene));
            if (!catalog) throw new BuildFailedException("先にMoldBaker.PrepareBuild(options.scenes)を実行してください: " + scene.path);
            Dictionary<string, string> index = Index();
            FactoryBinding[] roots = Bindings(SceneComponents(scene), index);
            Dictionary<string, MoldMetadata> prefabs = index.ToDictionary(pair => pair.Key,
                pair => AssetDatabase.LoadAssetAtPath<GameObject>(pair.Value).GetComponent<MoldMetadata>(), StringComparer.Ordinal);
            MoldEntry[] expected = Collect(roots.Select(binding => binding.Path), prefabs);
            if (!expected.Select(entry => entry.Path).SequenceEqual(catalog.Entries.Select(entry => entry.Path)))
                throw new BuildFailedException("シーンとカタログが一致しません。シーンを保存して再構築してください: " + scene.path);
            StampScene(scene, catalog, index);
        }
    }

    [InitializeOnLoad]
    static class MoldPlayGuard
    {
        static MoldPlayGuard()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.ExitingEditMode) return;
                try
                {
                    if (EditorSettings.enterPlayModeOptionsEnabled && (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableSceneReload) != 0)
                        throw new InvalidOperationException("SPELs-DIecastの起動にはReload Sceneが必要です。Enter Play Mode Settingsを確認してください。");
                    MoldBaker.RebuildOpenScenes();
                }
                catch (Exception exception)
                {
                    EditorApplication.isPlaying = false;
                    Debug.LogException(exception);
                }
            };
        }
    }

    public sealed class MoldBuildGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder => -10000;
        public void OnPreprocessBuild(BuildReport report)
            => MoldBaker.PrepareBuild(EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path));
    }
}
