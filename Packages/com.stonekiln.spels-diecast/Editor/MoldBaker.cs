#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を、中身として使う。
using DIecast.Editor.Settings;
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
using DIecast.Scopes.Messages;

namespace DIecast.Editor
{
    [Obsolete("Use MoldAuthoring.RebuildOpenScenes or PrepareBuild, MoldBatch, and MoldSettings (PrefabRoot, GeneratedRoot). MoldBaker becomes internal in 2.0.0.")]
    public static class MoldBaker
    {
        /// <summary>Mold を置くフォルダ。プロジェクトごとに ProjectSettings で変えられる。</summary>
        public static string PrefabRoot => MoldSettings.PrefabRoot;
        /// <summary>シーンごとのカタログの置き場所。プロジェクトごとに ProjectSettings で変えられる。</summary>
        public static string GeneratedRoot => MoldSettings.GeneratedRoot;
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
            => ValidateType(componentType, knownPaths, null);

        internal static void ValidateType(Type componentType, ISet<string> knownPaths, IReadOnlyDictionary<string, Type[]> argumentsByPath)
        {
            if (typeof(IViewBindable).IsAssignableFrom(componentType) && typeof(IViewUpdatable).IsAssignableFrom(componentType))
                throw new BuildFailedException(SpelsMessage.Format(27, componentType.FullName + ": cannot implement both IViewBindable and IViewUpdatable."));

            HashSet<string> factoryNames = new(StringComparer.Ordinal);
            foreach (FieldInfo field in Fields(componentType))
            {
                bool isFactory = typeof(IMoldFactory).IsAssignableFrom(field.FieldType);
                MoldAttribute attribute = field.GetCustomAttribute<MoldAttribute>();
                if (!isFactory && attribute == null) continue;
                string location = componentType.FullName + "." + field.Name;
                if (!isFactory || field.FieldType.IsInterface || field.FieldType.IsAbstract)
                    throw new BuildFailedException(SpelsMessage.Format(59, location + ": The Mold attribute must be placed on a Factory field."));
                if (!typeof(ILifetimeSpawner).IsAssignableFrom(componentType))
                    throw new BuildFailedException(SpelsMessage.Format(60, location + ": The owning component must implement ILifetimeSpawner."));
                if (field.IsStatic || field.IsInitOnly || field.IsLiteral)
                    throw new BuildFailedException(SpelsMessage.Format(61, location + ": A Factory must be a writable instance field."));
                if (attribute == null) throw new BuildFailedException(SpelsMessage.Format(62, location + ": The Mold attribute is missing."));
                Type definition = field.FieldType.IsGenericType ? field.FieldType.GetGenericTypeDefinition() : field.FieldType;
                if (definition != typeof(Factory<>) && definition != typeof(PooledFactory<>))
                    throw new BuildFailedException(SpelsMessage.Format(63, location + ": Unsupported Factory type. Use Factory<TDelegate> or PooledFactory<TDelegate>."));
                if (!TryFactoryParameters(field.FieldType.GetGenericArguments()[0], out Type[] parameters))
                    throw new BuildFailedException(SpelsMessage.Format(64, location + ": The Factory type argument must be an Action or Func with 0 to 3 parameters."));
                if (parameters.Distinct().Count() != parameters.Length)
                    throw new BuildFailedException(SpelsMessage.Format(33, location + ": The same argument type cannot appear twice. Wrap each value in a type that names its meaning."));
                if (parameters.Any(parameter => parameter == typeof(global::DIecast.Lifetimes.Pooling.LifetimeArguments) || parameter == typeof(global::DIecast.Lifetimes.LifecycleEventHub)))
                    throw new BuildFailedException(SpelsMessage.Format(32, location + ": A type managed by SPELs-DIecast cannot be a Factory argument."));
                if (!factoryNames.Add(field.Name)) throw new BuildFailedException(SpelsMessage.Format(65, location + ": A Factory field of a base class cannot be hidden by a field with the same name."));
                string logicalPath;
                try { logicalPath = MoldPath.Normalize(attribute.Path); }
                catch (ArgumentException exception) { throw new BuildFailedException(location + ": " + exception.Message); }
                if (!knownPaths.Contains(logicalPath))
                    throw new BuildFailedException(SpelsMessage.Format(66, location + ": No Prefab matches the Mold path: " + logicalPath + " (Mold folder: " + PrefabRoot
                        + (AssetDatabase.IsValidFolder(PrefabRoot) ? ")" : "; this folder does not exist. You can create it in Project Settings > SPELs-DIecast.)")));
                if (argumentsByPath != null) ValidateFactoryArguments(location, logicalPath, parameters, argumentsByPath[logicalPath]);
            }
        }

        // Factory<TDelegate> の型引数から、Mold の引数にあたる型（Func の戻り値の型を除く）を取り出す。
        // 対応するのは Action 系列と Func 系列の、引数0〜3個。独自のデリゲート型や4個以上は対象外。
        static bool TryFactoryParameters(Type delegateType, out Type[] parameters)
        {
            parameters = null;
            if (delegateType == typeof(Action))
            {
                parameters = Type.EmptyTypes;
                return true;
            }
            if (!delegateType.IsGenericType) return false;
            Type definition = delegateType.GetGenericTypeDefinition();
            Type[] arguments = delegateType.GetGenericArguments();
            if (definition == typeof(Action<>) || definition == typeof(Action<,>) || definition == typeof(Action<,,>))
            {
                parameters = arguments;
                return true;
            }
            if (definition == typeof(Func<>) || definition == typeof(Func<,>) || definition == typeof(Func<,,>) || definition == typeof(Func<,,,>))
            {
                parameters = arguments.Take(arguments.Length - 1).ToArray();
                return true;
            }
            return false;
        }

        static void ValidateFactoryArguments(string location, string logicalPath, Type[] parameters, Type[] declaration)
        {
            if (declaration == null)
                throw new BuildFailedException(SpelsMessage.Format(4, location + ": The scope type of the Mold " + logicalPath + " referenced by the Factory is not set."));
            if (new HashSet<Type>(declaration).SetEquals(parameters)) return;

            string missing = string.Join(", ", declaration.Except(parameters).Select(type => type.FullName));
            string extra = string.Join(", ", parameters.Except(declaration).Select(type => type.FullName));
            throw new BuildFailedException(SpelsMessage.Format(67, location + ": The [MoldArgument] declarations of Mold " + logicalPath + " do not match the Factory arguments. "
                + "Missing: [" + missing + "], undeclared: [" + extra + "]."));
        }

        /// <summary>Mold のパス（拡張子なし）と、Prefab の資産パスの対応表。</summary>
        internal static Dictionary<string, string> Index()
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
                if (!portableNames.Add(logicalPath)) throw new BuildFailedException(SpelsMessage.Format(68, "There are Mold paths that differ only by case: " + logicalPath));
                index.Add(logicalPath, assetPath);
            }
            return index;
        }

        // 1回の Bake の中で、同じ（パス一覧・引数の宣言）に対して検査に通った型を覚え、同じ型を2度検査しない。
        // 失敗は例外で止まるので入らない。Bake をまたいでは持たない（呼び出し側が Bake ごとに作る）。
        internal static void ValidateOnce(Type componentType, ISet<string> knownPaths, IReadOnlyDictionary<string, Type[]> argumentsByPath, ISet<Type> validatedTypes)
        {
            if (validatedTypes != null && validatedTypes.Contains(componentType)) return;
            ValidateType(componentType, knownPaths, argumentsByPath);
            validatedTypes?.Add(componentType);
        }

        static void ValidateAllTypes(Dictionary<string, string> index, IReadOnlyDictionary<string, Type[]> argumentsByPath, ISet<Type> validatedTypes)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:VContainerSettings"))
            {
                VContainerSettings settings = AssetDatabase.LoadAssetAtPath<VContainerSettings>(AssetDatabase.GUIDToAssetPath(guid));
                if (settings && settings.RootLifetimeScope is RootLifetimeScope)
                    throw new BuildFailedException(SpelsMessage.Format(69, "The RootLifetimeScope of SPELs-DIecast is set in VContainerSettings. Clear this setting, because the Root is created from the scene data: " + AssetDatabase.GetAssetPath(settings)));
            }
            HashSet<string> playerAssemblies = new(CompilationPipeline.GetAssemblies(AssembliesType.Player).Select(assembly => assembly.name));
            HashSet<string> paths = new(index.Keys, StringComparer.Ordinal);
            foreach (Type componentType in TypeCache.GetTypesDerivedFrom<MonoBehaviour>())
            {
                if (!componentType.ContainsGenericParameters && playerAssemblies.Contains(componentType.Assembly.GetName().Name))
                    ValidateOnce(componentType, paths, argumentsByPath, validatedTypes);
            }
        }

        static FactoryBinding[] Bindings(MonoBehaviour[] targets, IReadOnlyDictionary<string, Type[]> argumentsByPath, ISet<Type> validatedTypes = null)
        {
            List<FactoryBinding> bindings = new();
            HashSet<string> paths = new(argumentsByPath.Keys, StringComparer.Ordinal);
            foreach (MonoBehaviour component in targets)
            {
                if (!component) throw new BuildFailedException(SpelsMessage.Format(70, "The Mold cannot be baked because it contains a Missing Script."));
                ValidateOnce(component.GetType(), paths, argumentsByPath, validatedTypes);
                foreach (FieldInfo field in Fields(component.GetType()))
                {
                    MoldAttribute attribute = field.GetCustomAttribute<MoldAttribute>();
                    if (attribute != null)
                        bindings.Add(new(component, field.Name, field.FieldType.AssemblyQualifiedName, MoldPath.Normalize(attribute.Path)));
                }
            }
            return bindings.ToArray();
        }

        // Mold は単一のスコープで、部品は Components が子孫を全部集めて親の Mold のものとして注入する。
        // 別の Mold を Prefab の入れ子で入れると、境界が無いまま平坦化され、子のスコープが作られず静かに誤動作する。
        // 判定は入れ子インスタンスの元アセットが PrefabRoot 配下かで行い、Bake の順序（MoldMetadata が付く前後）に左右されない。
        // ルート自身の元（Variant の親 Mold）は入れ子ではないので対象外。
        internal static void ValidateNoNestedMold(GameObject root, string assetPath)
        {
            string prefabFolder = PrefabRoot + "/";
            foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
            {
                if (node == root.transform || !PrefabUtility.IsAnyPrefabInstanceRoot(node.gameObject)) continue;
                string nestedMoldPath = NestedMoldInSourceChain(node.gameObject, prefabFolder);
                if (nestedMoldPath != null)
                    throw new BuildFailedException(SpelsMessage.Format(71, assetPath + ": " + HierarchyPath(node) + ": A Mold is nested inside a Mold as a nested Prefab (" + nestedMoldPath
                        + "). Move the nested Prefab outside " + PrefabRoot + ", or place it as an independent Mold."));
            }
        }

        // 普通の Prefab を経由して入っている Mold も見つけるため、元をたどって、根の Prefab が PrefabRoot 配下のものを探す。
        static string NestedMoldInSourceChain(GameObject instance, string prefabFolder)
        {
            for (GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(instance); source; source = PrefabUtility.GetCorrespondingObjectFromSource(source))
            {
                string moldPath = source.transform.parent ? null : MoldAssetPath(source, prefabFolder);
                if (moldPath != null) return moldPath;
            }
            return null;
        }

        static MonoBehaviour[] Components(GameObject root)
            => root.GetComponentsInChildren<MonoBehaviour>(true)
                .Where(component => component is not MoldMetadata && component is not MoldSceneBootstrap).ToArray();

        /// <summary>全 Mold が持つスコープ型。型名の文字列だけで参照されるので、ビルドの保持設定に渡す。</summary>
        internal static IReadOnlyList<Type> ScopeTypes()
            => Index().Values.Select(path => AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<MoldMetadata>())
                .Where(metadata => metadata).Select(metadata => metadata.ScopeType).Where(type => type != null).Distinct().ToArray();

        internal static Dictionary<string, Type[]> ArgumentDeclarations(Dictionary<string, string> index)
            => index.ToDictionary(pair => pair.Key,
                pair => MoldArgumentBaker.ReadDeclaration(AssetDatabase.LoadAssetAtPath<GameObject>(pair.Value).GetComponent<MoldMetadata>(), pair.Value),
                StringComparer.Ordinal);

        // 事前生成より先に、全 Mold へ MoldMetadata を付ける。スコープ型が未設定だと検査が止まるが、
        // 型は MoldMetadata の Inspector で設定するので、止まる前に付いていないと設定する場所が無くなる。
        internal static void EnsureMetadata(Dictionary<string, string> index)
        {
            foreach (string assetPath in index.Values.OrderBy(path => path, StringComparer.Ordinal))
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(assetPath).TryGetComponent(out MoldMetadata _)) continue;
                GameObject root = PrefabUtility.LoadPrefabContents(assetPath);
                try
                {
                    if (!root.TryGetComponent(out MoldMetadata _)) root.AddComponent<MoldMetadata>();
                    WrittenPrefabs.Add(assetPath);
                    PrefabUtility.SaveAsPrefabAsset(root, assetPath);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }

        static Dictionary<string, Type[]> BakePrefabs(Dictionary<string, string> index, ISet<Type> validatedTypes)
        {
            EnsureMetadata(index);
            Dictionary<string, Type[]> argumentsByPath = ArgumentDeclarations(index);
            ValidateAllTypes(index, argumentsByPath, validatedTypes);
            foreach (var pair in index.OrderBy(entry => entry.Value, StringComparer.Ordinal))
            {
                string assetPath = pair.Value;
                GameObject root = PrefabUtility.LoadPrefabContents(assetPath);
                try
                {
                    if (BakeRoot(root, assetPath, argumentsByPath[pair.Key], argumentsByPath, validatedTypes))
                    {
                        WrittenPrefabs.Add(assetPath);
                        PrefabUtility.SaveAsPrefabAsset(root, assetPath);
                    }
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            return argumentsByPath;
        }

        // 1つの Mold の中身を事前生成する。保存は呼び出し側が行う。保存が要るなら true。
        internal static bool BakeRoot(GameObject root, string assetPath, Type[] declaration,
            IReadOnlyDictionary<string, Type[]> argumentsByPath, ISet<Type> validatedTypes)
        {
            ValidateNoNestedMold(root, assetPath);
            MonoBehaviour[] components = Components(root);
            if (components.Any(component => component is global::DIecast.Scopes.LifetimeObject))
                throw new BuildFailedException(SpelsMessage.Format(72, assetPath + ": Do not place a LifetimeObject directly inside a Mold."));
            FactoryBinding[] bindings = Bindings(components, argumentsByPath, validatedTypes);
            bool added = !root.TryGetComponent(out MoldMetadata metadata);
            if (added) metadata = root.AddComponent<MoldMetadata>();
            string previous = EditorJsonUtility.ToJson(metadata);
            MoldArgumentBaker.BakeSlots(metadata, declaration, clearAssigned: true);
            metadata.EditorBake(components, bindings, MoldViewInputBaker.Build(metadata, components));
            return added || previous != EditorJsonUtility.ToJson(metadata);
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
                    throw new BuildFailedException(SpelsMessage.Format(73, "The dependency Mold is missing: " + logicalPath));
                foreach (FactoryBinding binding in prefab.Bindings) pending.Enqueue(binding.Path);
            }
            return visited.OrderBy(path => path, StringComparer.Ordinal).Select(path => new MoldEntry(path, prefabs[path])).ToArray();
        }

        static string CatalogPath(Scene scene)
        {
            if (string.IsNullOrEmpty(scene.path)) throw new BuildFailedException(SpelsMessage.Format(74, "Save the scene that uses SPELs-DIecast first."));
            return GeneratedCatalogs.PathFor(GeneratedRoot, scene.path);
        }

        // forBuild はビルドに残らないものを除く。builtRoots は、ビルドが渡す Prefab の情報が無いシーンを調べるときの、
        // 置いた Mold の根と元の資産パス（保存したシーンを調べた結果）。
        internal static MonoBehaviour[] SceneComponents(Scene scene, out MoldPlacement[] placedMolds,
            bool forBuild = false, IReadOnlyDictionary<GameObject, string> builtRoots = null)
        {
            var components = new List<MonoBehaviour>();
            var placements = new List<MoldPlacement>();
            string prefabFolder = PrefabRoot + "/";
            foreach (GameObject root in scene.GetRootGameObjects())
                Visit(root.transform, null, null);
            placedMolds = placements.ToArray();
            return components.ToArray();

            void Visit(Transform node, MoldMetadata parent, string parentAssetPath)
            {
                GameObject instance = node.gameObject;
                if (IsDontSave(instance) || (forBuild && IsEditorOnly(instance))) return;
                // 置いた Mold の中で、Prefab の入れ子として入っている Mold は、親の部品として平坦化できず、
                // 子スコープにもならない。曖昧に動かすより、Mold を PrefabRoot の外へ出すよう止める。
                string nestedMoldPath = parent ? NestedMoldAssetPath(instance, prefabFolder) : null;
                if (nestedMoldPath != null)
                    throw new BuildFailedException(SpelsMessage.Format(71, scene.path + ": " + HierarchyPath(node) + ": A Mold is nested inside a placed Mold as a nested Prefab (" + nestedMoldPath
                        + "). Move the nested Prefab outside " + PrefabRoot + ", or place it in the scene as an independent Mold."));
                string moldAssetPath;
                if (builtRoots == null)
                    moldAssetPath = PlacedMoldAssetPath(instance, prefabFolder);
                else
                    builtRoots.TryGetValue(instance, out moldAssetPath);
                if (moldAssetPath != null)
                {
                    var metadata = instance.GetComponent<MoldMetadata>();
                    MoldArgumentBaker.ValidatePlaced(metadata, scene.path + ": " + HierarchyPath(node), moldAssetPath);
                    placements.Add(new MoldPlacement(metadata, parent));
                    parent = metadata;
                    parentAssetPath = moldAssetPath;
                }

                foreach (MonoBehaviour component in instance.GetComponents<MonoBehaviour>())
                {
                    if (component is MoldMetadata || component is MoldSceneBootstrap || (component && IsDontSave(component))) continue;
                    if (!parent)
                        components.Add(component);
                    else if (builtRoots == null && (!component || !PrefabUtility.GetCorrespondingObjectFromSourceAtPath(component, parentAssetPath)))
                        throw new BuildFailedException(SpelsMessage.Format(75, scene.path + ": " + HierarchyPath(node) + ": Add components of a placed Mold to the original Prefab."));
                }
                foreach (Transform child in node)
                    Visit(child, parent, parentAssetPath);
            }
        }

        static bool IsDontSave(UnityEngine.Object item)
            => (item.hideFlags & (HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild)) != 0;

        static bool IsEditorOnly(GameObject instance) => instance.CompareTag("EditorOnly");

        // ビルド中に渡されるシーンは Prefab の情報が外れていて、置いた Mold を見分けられない。
        // 保存したシーンをプレビューで開いて調べ（Prefab の検査もここで行う）、渡されたシーンの同じ位置に対応させる。
        static Dictionary<GameObject, string> BuiltPlacedMolds(Scene built)
        {
            Scene source = EditorSceneManager.OpenPreviewScene(built.path);
            try
            {
                SceneComponents(source, out MoldPlacement[] placements, forBuild: true);
                return placements.ToDictionary(placement => Counterpart(placement.Metadata.transform, built),
                    placement => PlacedMoldAssetPath(placement.Metadata.gameObject, PrefabRoot + "/"));
            }
            finally { EditorSceneManager.ClosePreviewScene(source); }
        }

        // ビルドは EditorOnly などのオブジェクトを取り除くので、両方のシーンとも、残るものだけを数えて位置を合わせる。
        static GameObject Counterpart(Transform source, Scene built)
        {
            IEnumerable<GameObject> sourceSiblings = source.parent
                ? source.parent.Cast<Transform>().Select(child => child.gameObject)
                : source.gameObject.scene.GetRootGameObjects();
            IEnumerable<GameObject> builtSiblings = source.parent
                ? Counterpart(source.parent, built).transform.Cast<Transform>().Select(child => child.gameObject)
                : built.GetRootGameObjects();
            int position = sourceSiblings.Where(IsBuilt).ToList().IndexOf(source.gameObject);
            GameObject found = builtSiblings.Where(IsBuilt).ElementAtOrDefault(position);
            if (!found || found.name != source.name)
                throw new BuildFailedException(SpelsMessage.Format(76, built.path + ": " + HierarchyPath(source)
                    + ": The placed Mold cannot be identified because the hierarchy of the scene being built differs from the saved scene. "
                    + "Check for build steps that change the scene hierarchy before SPELs-DIecast runs."));
            return found;

            static bool IsBuilt(GameObject instance) => !IsDontSave(instance) && !IsEditorOnly(instance);
        }

        // 置いた Mold とは、シーンへ直接置いた Prefab インスタンスの根で、元が PrefabRoot 配下のもの。
        // 別の Prefab の中に入れ子で入っているインスタンス（例: PlayerMock の中の psb）は、
        // GetCorrespondingObjectFromSource が外側の Prefab を返すので、元の資産パスだけでは Mold と区別できない。
        // 元の根が別の Prefab の子（親を持つ）なら入れ子とみなし、置いた Mold からは除く。
        static string PlacedMoldAssetPath(GameObject instance, string prefabFolder)
        {
            if (!PrefabUtility.IsAnyPrefabInstanceRoot(instance)) return null;
            GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(instance);
            if (!source || source.transform.parent) return null;
            return MoldAssetPath(source, prefabFolder);
        }

        // シーン上の GameObject が置いた Mold の根か。置いた時点の検査が、Bake と同じ判定を使うための入口。
        internal static bool IsPlacedMold(GameObject instance)
            => instance && PlacedMoldAssetPath(instance, PrefabRoot + "/") != null;

        // 入れ子の Prefab インスタンスの根のうち、入れ子にした側の元が PrefabRoot 配下（Mold）のものの資産パス。
        static string NestedMoldAssetPath(GameObject instance, string prefabFolder)
        {
            if (!PrefabUtility.IsAnyPrefabInstanceRoot(instance)) return null;
            GameObject outerSource = PrefabUtility.GetCorrespondingObjectFromSource(instance);
            if (!outerSource || !outerSource.transform.parent) return null;
            GameObject nestedSource = PrefabUtility.GetCorrespondingObjectFromSource(outerSource);
            return nestedSource ? MoldAssetPath(nestedSource, prefabFolder) : null;
        }

        static string MoldAssetPath(GameObject source, string prefabFolder)
        {
            string path = AssetDatabase.GetAssetPath(source);
            return path.StartsWith(prefabFolder, StringComparison.OrdinalIgnoreCase) && path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)
                ? path : null;
        }

        static void StampScene(Scene scene, PrefabCatalog catalog, MonoBehaviour[] components, FactoryBinding[] bindings, MoldPlacement[] placements)
        {
            MoldSceneBootstrap bootstrap = scene.GetRootGameObjects().Where(root => !IsDontSave(root))
                .Select(root => root.GetComponent<MoldSceneBootstrap>()).FirstOrDefault(component => component);
            if (!bootstrap)
            {
                GameObject holder = new("[SPELs-DIecast] Scene Data");
                SceneManager.MoveGameObjectToScene(holder, scene);
                bootstrap = holder.AddComponent<MoldSceneBootstrap>();
            }
            if (!bootstrap.TryGetComponent(out MoldMetadata metadata)) metadata = bootstrap.gameObject.AddComponent<MoldMetadata>();
            string previousMetadata = EditorJsonUtility.ToJson(metadata);
            string previousBootstrap = EditorJsonUtility.ToJson(bootstrap);
            metadata.EditorBake(components, bindings, MoldViewInputBaker.Build(metadata, components), placements);
            bootstrap.EditorConfigure(metadata, catalog);
            if (previousMetadata != EditorJsonUtility.ToJson(metadata) || previousBootstrap != EditorJsonUtility.ToJson(bootstrap))
            {
                EditorUtility.SetDirty(metadata);
                EditorUtility.SetDirty(bootstrap);
                EditorSceneManager.MarkSceneDirty(scene);
            }
        }

        // Prefab のパスと MoldMetadata の対応表。Prefab の事前生成が終わってから作り、同じ Bake の複数シーンで共有する。
        static Dictionary<string, MoldMetadata> LoadPrefabs(Dictionary<string, string> index)
            => index.ToDictionary(pair => pair.Key,
                pair => AssetDatabase.LoadAssetAtPath<GameObject>(pair.Value).GetComponent<MoldMetadata>(), StringComparer.Ordinal);

        static void BakeScene(Scene scene, IReadOnlyDictionary<string, MoldMetadata> prefabs, IReadOnlyDictionary<string, Type[]> argumentsByPath,
            ISet<Type> validatedTypes, bool stamp = true)
        {
            // stamp しないのは PrepareBuild だけ。カタログをビルドに残るものと揃える。
            MonoBehaviour[] components = SceneComponents(scene, out MoldPlacement[] placements, forBuild: !stamp);
            FactoryBinding[] bindings = Bindings(components, argumentsByPath, validatedTypes);
            FactoryBinding[] sceneBindings = bindings.Concat(placements.SelectMany(placement => placement.Metadata.Bindings)).ToArray();
            MoldEntry[] entries = Collect(sceneBindings.Select(binding => binding.Path), prefabs);
            List<MoldDependency> dependencies = new();
            foreach (FactoryBinding binding in sceneBindings)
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
                // 型付きの読み込みに失敗しても、別の型の資産が同じパスにあるかもしれない。CreateAsset は既存の資産を上書きするので、先に確かめる。
                if (AssetDatabase.LoadMainAssetAtPath(catalogPath))
                    throw new BuildFailedException(SpelsMessage.Format(77, catalogPath + " holds an asset that is not a PrefabCatalog. Stopped to avoid overwriting it. Move or delete it, then run again."));
                WarnStrayCatalog(scene, catalogPath);
                Directory.CreateDirectory(MoldSettings.FullPath(GeneratedRoot));
                AssetDatabase.Refresh();
                catalog = ScriptableObject.CreateInstance<PrefabCatalog>();
                AssetDatabase.CreateAsset(catalog, catalogPath);
            }
            string previous = EditorJsonUtility.ToJson(catalog);
            catalog.EditorSetEntries(entries, dependencies.ToArray());
            if (previous != EditorJsonUtility.ToJson(catalog)) EditorUtility.SetDirty(catalog);
            if (stamp) StampScene(scene, catalog, components, bindings, placements);
        }

        // 設定ファイルだけを書き換えると、同じシーンのカタログが古い場所に残る。黙って2つに増やさず、移し方を知らせる。
        // カタログを新しく作るときだけ通るので、プロジェクト全体の検索をここで行ってよい。
        static void WarnStrayCatalog(Scene scene, string catalogPath)
        {
            string fileName = Path.GetFileName(catalogPath);
            string stray = GeneratedCatalogs.FindStray(GeneratedRoot).FirstOrDefault(path => Path.GetFileName(path) == fileName);
            if (stray != null)
                Debug.LogWarning(SpelsMessage.Format(108, scene.path + ": A catalog for this scene is outside the generated folder: " + stray + ". A new one is created at " + catalogPath
                    + ". Delete the old one if it is no longer used. To change the folder and keep the catalogs, use Project Settings > SPELs-DIecast."));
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
                HashSet<Type> validatedTypes = new();
                Dictionary<string, Type[]> argumentsByPath = BakePrefabs(index, validatedTypes);
                Dictionary<string, MoldMetadata> prefabs = null;
                foreach (string scenePath in scenePaths.Distinct())
                {
                    prefabs ??= LoadPrefabs(index);
                    Scene preview = EditorSceneManager.OpenPreviewScene(scenePath);
                    try { BakeScene(preview, prefabs, argumentsByPath, validatedTypes, false); }
                    finally { EditorSceneManager.ClosePreviewScene(preview); }
                }
                AssetDatabase.SaveAssets();
            }
            finally { Baking = false; }
        }

        [MenuItem("SPELs-DIecast/Rebuild open scenes")]
        public static void RebuildOpenScenes()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException(SpelsMessage.Format(78, "Run this in Edit Mode."));
            if (Baking) return;
            Baking = true;
            try
            {
                Dictionary<string, string> index = Index();
                HashSet<Type> validatedTypes = new();
                Dictionary<string, Type[]> argumentsByPath = BakePrefabs(index, validatedTypes);
                Dictionary<string, MoldMetadata> prefabs = null;
                for (int sceneIndex = 0; sceneIndex < SceneManager.sceneCount; sceneIndex++)
                {
                    Scene scene = SceneManager.GetSceneAt(sceneIndex);
                    if (!scene.isLoaded) continue;
                    if (!string.IsNullOrEmpty(scene.path))
                    {
                        // Unity のテスト用の一時シーン（InitTestScene<GUID>.unity）で、SPELs の対象が何もないものは Bake しない。
                        // Play Mode に入るたびにここを通るので、毎回別の名前の空の Catalog と Scene Data がそのシーンに作られ、
                        // シーンが消えたあとも残っていた。それ以外の保存済みのシーンは、従来どおり空の Catalog を作る
                        // （Build Settings にないシーンを BuildPlayer に直接渡す呼び出しが、この Catalog に頼っている）。
                        if (IsUnityTestTemporaryScene(scene) && IsWithoutSpelsContent(scene)) continue;
                        prefabs ??= LoadPrefabs(index);
                        BakeScene(scene, prefabs, argumentsByPath, validatedTypes);
                    }
                    else
                    {
                        MonoBehaviour[] components = SceneComponents(scene, out MoldPlacement[] placements);
                        if (placements.Length != 0 || components.Any(component => component is ILifetimeSpawner))
                            throw new BuildFailedException(SpelsMessage.Format(74, "Save the scene that uses SPELs-DIecast first."));
                    }
                }
                AssetDatabase.SaveAssets();
                ExportDescription();
            }
            finally { Baking = false; }
        }

        // 設定で有効なときだけ、AI 向けの出力を同じ内容に揃える。ビルド（PrepareBuild）では行わない（CI が作業ツリーを変えないように）。
        // 出力に失敗しても、事前生成の結果は正しいので、Play を止めない。
        internal static void ExportDescription()
        {
            if (!MoldSettings.AiEnabled) return;
            try
            {
                if (MoldSettings.AiExportOnBake) Reports.MoldDescriber.Export();
                Reports.AiContextFile.Update();
            }
            catch (Exception exception) { Debug.LogException(exception); }
        }

        // Unity Test Framework が Play Mode のテストごとに作る一時シーン（Assets/InitTestScene<GUID>.unity）。
        static bool IsUnityTestTemporaryScene(Scene scene)
            => Path.GetFileName(scene.path).StartsWith("InitTestScene", StringComparison.Ordinal);

        // SPELs が扱う対象が何もないシーン（置いた Mold も、SPELs の部品も無く、過去の Scene Data もない）。
        // テスト用の一時シーンは、テストの実行役の MonoBehaviour（PlaymodeTestsController）を持つので、MonoBehaviour の有無では判定できない。
        // Missing Script は、Bake が止めるべきエラーなので「対象あり」とする。
        static bool IsWithoutSpelsContent(Scene scene)
        {
            MonoBehaviour[] components = SceneComponents(scene, out MoldPlacement[] placements);
            if (placements.Length != 0 || components.Any(component => !component || IsSpelsComponent(component))) return false;
            return !scene.GetRootGameObjects().Any(root => !IsDontSave(root) && root.GetComponent<MoldSceneBootstrap>());
        }

        // MoldMetadata.EditorBake が参加者として分けて持つ型と、Mold を参照するフィールド（Factory）を持つ部品。
        internal static bool IsSpelsComponent(MonoBehaviour component)
            => component is ILifetimeSpawner or IInjectable or IViewUpdatable or IViewBindable or IUsageSubscriber or IReleasable
                || Fields(component.GetType()).Any(field => field.GetCustomAttribute<MoldAttribute>() != null);

        internal static void RefreshPrefabs()
        {
            if (Baking || !AssetDatabase.IsValidFolder(PrefabRoot)) return;
            Baking = true;
            try
            {
                Dictionary<string, string> index = Index();
                BakePrefabs(index, new HashSet<Type>());
                AssetDatabase.SaveAssets();
                ExportDescription();
            }
            finally { Baking = false; }
        }

        public static void ProcessScene(Scene scene)
        {
            PrefabCatalog catalog = AssetDatabase.LoadAssetAtPath<PrefabCatalog>(CatalogPath(scene));
            if (!catalog) throw new BuildFailedException(SpelsMessage.Format(79, "Run MoldAuthoring.PrepareBuild(options.scenes) first: " + scene.path));
            Dictionary<string, string> index = Index();
            MonoBehaviour[] components = SceneComponents(scene, out MoldPlacement[] placements,
                forBuild: true, builtRoots: BuiltPlacedMolds(scene));
            FactoryBinding[] roots = Bindings(components, ArgumentDeclarations(index));
            Dictionary<string, MoldMetadata> prefabs = LoadPrefabs(index);
            var sceneBindings = roots.Concat(placements.SelectMany(placement => placement.Metadata.Bindings));
            MoldEntry[] expected = Collect(sceneBindings.Select(binding => binding.Path), prefabs);
            if (!expected.Select(entry => entry.Path).SequenceEqual(catalog.Entries.Select(entry => entry.Path)))
                throw new BuildFailedException(SpelsMessage.Format(80, "The scene and its catalog do not match. Save the scene and rebuild: " + scene.path));
            StampScene(scene, catalog, components, roots, placements);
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
                        throw new InvalidOperationException(SpelsMessage.Format(81, "SPELs-DIecast needs Reload Scene on entering Play Mode. Check Enter Play Mode Settings."));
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

    [Obsolete("It runs automatically on every build; do not refer to it. MoldBuildGuard becomes internal in 2.0.0.")]
    public sealed class MoldBuildGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder => -10000;
        public void OnPreprocessBuild(BuildReport report)
            => MoldBaker.PrepareBuild(EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path));
    }
}
