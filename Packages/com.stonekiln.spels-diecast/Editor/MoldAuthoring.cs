#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を、中身として使う。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DIecast.Prefabs.Catalogs;
using DIecast.Prefabs.Molds;
using DIecast.Scopes.Messages;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DIecast.Editor
{
    /// <summary>
    /// Mold を、コードから作る・直すための入口。Prefab の YAML を書かずに、部品の追加、参照の設定、事前生成までを1回の保存で行う。
    /// 途中で失敗したときは何も保存しない。Edit Mode で呼ぶ。
    /// </summary>
    public static partial class MoldAuthoring
    {
        const string DefaultName = "NewMold";

        /// <summary>全 Mold と、開いているシーンの事前生成を行う（メニュー <b>SPELs-DIecast &gt; Rebuild open scenes</b> と同じ）。Edit Mode で呼ぶ。</summary>
        public static void RebuildOpenScenes() => MoldBaker.RebuildOpenScenes();

        /// <summary>
        /// 全 Mold と、<paramref name="scenePaths"/> のシーンの事前生成を行う。Build Settings のシーンはビルドの前に自動で生成するので、
        /// それ以外のシーンを <see cref="BuildPipeline.BuildPlayer(BuildPlayerOptions)"/> に渡すときに、先に呼ぶ。
        /// </summary>
        public static void PrepareBuild(IEnumerable<string> scenePaths)
            => MoldBaker.PrepareBuild(scenePaths ?? throw new ArgumentNullException(nameof(scenePaths)));

        /// <summary>
        /// Mold を新しく作る。<paramref name="build"/> にはルートだけの GameObject を渡すので、部品を付け、子はルートの下に作る。
        /// 作った Prefab の資産パスを返す。<paramref name="scopeType"/> が null なら、スコープ型は未設定にする。
        /// </summary>
        public static string Create(string moldPath, Type scopeType, Action<GameObject> build)
        {
            if (build == null) throw new ArgumentNullException(nameof(build));
            RequireEditMode();
            string logicalPath = MoldPath.Normalize(moldPath);
            string assetPath = AssetPathOf(logicalPath);
            if (File.Exists(assetPath))
                throw new InvalidOperationException(SpelsMessage.Format(120, "A Prefab already exists at the Mold path: " + assetPath + ". Change it with MoldAuthoring.Edit."));
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject root = new(Path.GetFileName(logicalPath));
                SceneManager.MoveGameObjectToScene(root, preview);
                build(root);
                Prepare(root, scopeType, logicalPath, assetPath);
                Save(root, assetPath);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
            return assetPath;
        }

        /// <summary>既にある Mold を直す。<paramref name="edit"/> で例外が出たときや、事前生成に失敗したときは、保存しない。</summary>
        public static void Edit(string moldPath, Action<GameObject> edit)
        {
            if (edit == null) throw new ArgumentNullException(nameof(edit));
            RequireEditMode();
            string logicalPath = MoldPath.Normalize(moldPath);
            string assetPath = RequireExisting(logicalPath);
            GameObject root = PrefabUtility.LoadPrefabContents(assetPath);
            try
            {
                edit(root);
                Prepare(root, null, logicalPath, assetPath);
                Save(root, assetPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>
        /// 何も保存せずに、<see cref="Create"/>（Mold が無いとき）か <see cref="Edit"/>（あるとき）で起こる変更と、止まる理由を調べる。
        /// <paramref name="build"/> は実際に呼ぶので、Project や開いているシーンを変える処理は書かない。
        /// </summary>
        public static MoldPlan Plan(string moldPath, Type scopeType, Action<GameObject> build)
        {
            if (build == null) throw new ArgumentNullException(nameof(build));
            RequireEditMode();
            string logicalPath = MoldPath.Normalize(moldPath);
            string assetPath = AssetPathOf(logicalPath);
            bool creates = !File.Exists(assetPath);
            List<string> changes = new();
            List<string> errors = new();
            Scene preview = default;
            GameObject root = null;
            try
            {
                if (creates)
                {
                    preview = EditorSceneManager.NewPreviewScene();
                    root = new GameObject(Path.GetFileName(logicalPath));
                    SceneManager.MoveGameObjectToScene(root, preview);
                }
                else root = PrefabUtility.LoadPrefabContents(assetPath);
                SortedDictionary<string, string> before = creates ? new(StringComparer.Ordinal) : Snapshot(root);
                try
                {
                    build(root);
                    Prepare(root, scopeType, logicalPath, assetPath);
                }
                catch (Exception exception) { errors.Add(exception.Message); }
                Compare(before, Snapshot(root), changes);
            }
            finally
            {
                if (creates)
                {
                    if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
                }
                else if (root) PrefabUtility.UnloadPrefabContents(root);
            }
            return new MoldPlan(assetPath, creates, changes, errors);
        }

        /// <summary>
        /// 部品のシリアライズされた参照を設定する。<paramref name="field"/> は Inspector の項目のフィールド名。
        /// 項目が無い、参照の項目でない、型が合わないときは例外にする（Unity は黙って null にする）。
        /// </summary>
        public static void SetReference(Component component, string field, UnityEngine.Object target)
        {
            if (!component) throw new ArgumentNullException(nameof(component));
            using SerializedObject serialized = new(component);
            SerializedProperty property = serialized.FindProperty(field);
            string location = component.GetType().Name + "." + field;
            if (property == null || property.propertyType != SerializedPropertyType.ObjectReference)
                throw new ArgumentException(SpelsMessage.Format(122, location + " is not a serialized object reference."), nameof(field));
            property.objectReferenceValue = target;
            if (property.objectReferenceValue != target)
                throw new ArgumentException(SpelsMessage.Format(122, location + " cannot hold a " + target.GetType().Name + "."), nameof(target));
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Assets/Create/SPELs-DIecast/Mold")]
        static void CreateFromMenu()
        {
            string folder = SelectedFolder();
            string prefabRoot = MoldBaker.PrefabRoot;
            if (folder != prefabRoot && !folder.StartsWith(prefabRoot + "/", StringComparison.Ordinal)) folder = prefabRoot;
            string prefix = folder == prefabRoot ? string.Empty : folder.Substring(prefabRoot.Length + 1) + "/";
            string name = DefaultName;
            for (int index = 1; File.Exists(AssetPathOf(prefix + name)); index++) name = DefaultName + index;
            UnityEngine.Object created = AssetDatabase.LoadMainAssetAtPath(Create(prefix + name, null, _ => { }));
            Selection.activeObject = created;
            EditorGUIUtility.PingObject(created);
        }

        static string SelectedFolder()
        {
            string path = AssetDatabase.GetAssetPath(Selection.activeObject);
            if (string.IsNullOrEmpty(path)) return string.Empty;
            return AssetDatabase.IsValidFolder(path) ? path : Path.GetDirectoryName(path).Replace('\\', '/');
        }

        internal static string AssetPathOf(string logicalPath) => MoldBaker.PrefabRoot + "/" + logicalPath + ".prefab";

        internal static string RequireExisting(string logicalPath)
        {
            string assetPath = AssetPathOf(logicalPath);
            if (!File.Exists(assetPath))
                throw new InvalidOperationException(SpelsMessage.Format(121, "No Mold was found at " + assetPath + ". Create it with MoldAuthoring.Create."));
            return assetPath;
        }

        static void RequireEditMode()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException(SpelsMessage.Format(78, "Run this in Edit Mode."));
        }

        // スコープ型を設定して事前生成する。失敗は例外で、保存の前に止まる。
        static void Prepare(GameObject root, Type scopeType, string logicalPath, string assetPath)
        {
            foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
            {
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) != 0)
                    throw new BuildFailedException(SpelsMessage.Format(70, assetPath + ": The Mold cannot be baked because it contains a Missing Script."));
            }
            // スクリプトのファイル名とクラス名が違う部品は、Unity が保存できず、黙って欠ける。
            foreach (MonoBehaviour component in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                MonoScript script = MonoScript.FromMonoBehaviour(component);
                if (!script || string.IsNullOrEmpty(AssetDatabase.GetAssetPath(script)))
                    throw new BuildFailedException(SpelsMessage.Format(123, assetPath + ": " + component.GetType().FullName
                        + " cannot be saved in a Prefab. Put the class in a script file with the same name."));
            }
            if (!root.TryGetComponent(out MoldMetadata metadata)) metadata = root.AddComponent<MoldMetadata>();
            if (scopeType != null) metadata.EditorSetScopeType(scopeType);
            Dictionary<string, string> index = MoldBaker.Index();
            MoldBaker.EnsureMetadata(index);
            index.Remove(logicalPath);
            Dictionary<string, Type[]> argumentsByPath = MoldBaker.ArgumentDeclarations(index);
            Type[] declaration = MoldArgumentBaker.ReadDeclaration(metadata, assetPath);
            argumentsByPath[logicalPath] = declaration;
            MoldBaker.BakeRoot(root, assetPath, declaration, argumentsByPath, null);
        }

        static void Save(GameObject root, string assetPath)
        {
            List<string> createdFolders = EnsureFolder(Path.GetDirectoryName(assetPath).Replace('\\', '/'));
            MoldBaker.WrittenPrefabs.Add(assetPath);
            PrefabUtility.SaveAsPrefabAsset(root, assetPath, out bool saved);
            if (!saved)
            {
                MoldBaker.WrittenPrefabs.Remove(assetPath);
                foreach (string folder in createdFolders) AssetDatabase.DeleteAsset(folder);
                throw new BuildFailedException(SpelsMessage.Format(123, "Unity could not save the Mold: " + assetPath + ". See the Console."));
            }
            MoldBaker.ExportDescription();
        }

        // 作ったフォルダーを、深い順で返す。
        static List<string> EnsureFolder(string folder)
        {
            List<string> created = new();
            if (AssetDatabase.IsValidFolder(folder)) return created;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            created.AddRange(EnsureFolder(parent));
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
            created.Insert(0, folder);
            return created;
        }

        // 変更の比較用。GameObject と部品ごとの、保存される内容の写し。
        static SortedDictionary<string, string> Snapshot(GameObject root)
        {
            SortedDictionary<string, string> result = new(StringComparer.Ordinal);
            foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
            {
                string path = node == root.transform ? "." : AnimationUtility.CalculateTransformPath(node, root.transform);
                while (result.ContainsKey(path)) path += " (same name)";
                result.Add(path, EditorJsonUtility.ToJson(node.gameObject));
                Dictionary<Type, int> counts = new();
                foreach (Component component in node.GetComponents<Component>())
                {
                    // MoldMetadata は事前生成が書くので、利用者の変更としては示さない。
                    if (!component || component is MoldMetadata) continue;
                    Type type = component.GetType();
                    counts.TryGetValue(type, out int count);
                    counts[type] = count + 1;
                    result[path + ": " + type.Name + (count == 0 ? string.Empty : " #" + (count + 1))] = EditorJsonUtility.ToJson(component);
                }
            }
            return result;
        }

        static void Compare(SortedDictionary<string, string> before, SortedDictionary<string, string> after, List<string> changes)
        {
            foreach (KeyValuePair<string, string> item in after)
            {
                if (!before.TryGetValue(item.Key, out string previous)) changes.Add("add " + item.Key);
                else if (previous != item.Value) changes.Add("change " + item.Key);
            }
            changes.AddRange(before.Keys.Where(key => !after.ContainsKey(key)).Select(key => "remove " + key));
        }
    }

    /// <summary><see cref="MoldAuthoring.Plan"/> の結果。</summary>
    public sealed class MoldPlan
    {
        /// <summary>対象の Prefab の資産パス。</summary>
        public string AssetPath { get; }
        /// <summary>新しく作るなら true。</summary>
        public bool Creates { get; }
        /// <summary>追加・変更・削除する GameObject と部品。</summary>
        public IReadOnlyList<string> Changes { get; }
        /// <summary>保存の前に止まる理由。空なら保存できる。</summary>
        public IReadOnlyList<string> Errors { get; }

        internal MoldPlan(string assetPath, bool creates, List<string> changes, List<string> errors)
        {
            AssetPath = assetPath;
            Creates = creates;
            Changes = changes.AsReadOnly();
            Errors = errors.AsReadOnly();
        }

        public override string ToString()
            => (Creates ? "create " : "edit ") + AssetPath + "\n" + string.Join("\n", Changes.Concat(Errors.Select(error => "error: " + error)));
    }
}
