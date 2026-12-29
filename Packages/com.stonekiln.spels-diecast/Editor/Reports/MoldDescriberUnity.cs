#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を、中身として使う。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DIecast.Editor.Json;
using DIecast.Editor.Settings;
using DIecast.Events;
using DIecast.Prefabs;
using DIecast.Prefabs.Catalogs;
using DIecast.Prefabs.Molds;
using DIecast.Scopes.Roots;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DIecast.Editor.Reports
{
    /// <summary>
    /// Mold と、Mold を使うシーンの一覧と中身を JSON にする。
    /// 一覧（index.json）は小さく保ち、読む側が必要な Mold のファイルだけを開けるように分ける。
    /// </summary>
    internal static class MoldDescriber
    {
        internal const int SchemaVersion = 1;

        /// <summary>設定の置き場所へ書き出し、変わったファイルの数を返す。</summary>
        internal static int Export()
        {
            var files = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
            var molds = new JsonArray();
            foreach (KeyValuePair<string, string> mold in MoldBaker.Index().OrderBy(item => item.Key, StringComparer.Ordinal))
            {
                string name = "molds/" + mold.Key + ".json";
                JsonObject description = DescribeMold(mold.Key, mold.Value);
                files.Add(name, description);
                molds.Add(new JsonObject
                {
                    { "path", mold.Key },
                    { "scopeType", description["scopeType"] },
                    { "arguments", description["arguments"] },
                    { "file", name }
                });
            }
            var scenes = new JsonArray();
            foreach (string scenePath in ScenesWithCatalog())
            {
                string name = "scenes/" + scenePath.Substring("Assets/".Length, scenePath.Length - "Assets/".Length - ".unity".Length) + ".json";
                files.Add(name, DescribeScene(scenePath));
                scenes.Add(new JsonObject { { "path", scenePath }, { "file", name } });
            }
            var index = new JsonObject
            {
                { "schemaVersion", SchemaVersion },
                { "kind", "index" },
                { "packageVersion", PackageVersion },
                { "prefabRoot", MoldBaker.PrefabRoot },
                { "generatedRoot", MoldBaker.GeneratedRoot },
                { "molds", molds },
                { "scenes", scenes }
            };
            string root = MoldSettings.AiOutputRoot;
            string fullRoot = MoldSettings.FullPath(root);
            bool isAsset = ProjectFolder.IsInside(root, "Assets");
            int changed = OutputFolder.Synchronize(fullRoot, index, files,
                name => { if (!isAsset || !AssetDatabase.DeleteAsset(root + "/" + name)) File.Delete(Path.Combine(fullRoot, name)); });
            // Play の開始時にも通るので、全体の Refresh（スクリプトの再コンパイルを始めうる）ではなく、出力したフォルダだけを取り込む。
            if (changed != 0 && isAsset) AssetDatabase.ImportAsset(root, ImportAssetOptions.ImportRecursive);
            return changed;
        }

        internal static string PackageVersion => UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(MoldMetadata).Assembly)?.version ?? "unknown";

        static JsonObject DescribeMold(string logicalPath, string assetPath)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            prefab.TryGetComponent(out MoldMetadata metadata);
            Type scopeType = metadata ? metadata.ScopeType : null;
            var description = new JsonObject
            {
                { "schemaVersion", SchemaVersion },
                { "kind", "mold" },
                { "path", logicalPath },
                { "asset", assetPath },
                { "guid", AssetDatabase.AssetPathToGUID(assetPath) },
                { "sourceHash", OutputFolder.SourceHash(MoldSettings.FullPath(assetPath)) },
                { "baked", metadata && metadata.IsBaked },
                { "scopeType", scopeType?.FullName },
                { "arguments", Arguments(scopeType) },
                { "factories", metadata ? Factories(metadata.Bindings, prefab.transform) : new JsonArray() },
                { "events", metadata ? Events(metadata.Components) : new JsonArray() },
                { "objects", MoldStateReader.ReadObjects(prefab) }
            };
            // 既定の形の Mold では出さない。版を上げただけで、書き出し済みの説明が全部変わらないようにする。
            if (metadata && metadata.RootIsScope) description["rootIsScope"] = true;
            return description;
        }

        static JsonObject DescribeScene(string scenePath)
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(scenePath);
            try
            {
                MonoBehaviour[] components = MoldBaker.SceneComponents(scene, out MoldPlacement[] placements);
                var placed = new JsonArray();
                foreach (MoldPlacement placement in placements)
                {
                    GameObject instance = placement.Metadata.gameObject;
                    string assetPath = AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(instance));
                    placed.Add(new JsonObject
                    {
                        { "position", MoldStateReader.RelativePath(instance.transform, instance.transform.root) },
                        { "mold", LogicalPath(assetPath) },
                        { "parent", placement.Parent ? MoldStateReader.RelativePath(placement.Parent.transform, placement.Parent.transform.root) : null },
                        { "missingArguments", new JsonArray(placement.Metadata.ArgumentSlots.Where(slot => slot != null && !slot.IsAssigned).Select(slot => (object)TypeName(slot.TypeId))) },
                        { "objects", MoldStateReader.ReadObjects(instance) }
                    });
                }
                var factories = new JsonArray();
                foreach (MonoBehaviour component in components)
                {
                    if (component) AddDeclaredFactories(component, factories);
                }
                return new JsonObject
                {
                    { "schemaVersion", SchemaVersion },
                    { "kind", "scene" },
                    { "path", scenePath },
                    { "guid", AssetDatabase.AssetPathToGUID(scenePath) },
                    { "sourceHash", OutputFolder.SourceHash(MoldSettings.FullPath(scenePath)) },
                    { "placedMolds", placed },
                    { "factories", factories }
                };
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        // カタログがあるシーンだけを対象にする。カタログは、SPELs が扱う対象のあるシーンにだけ作られる。
        static IEnumerable<string> ScenesWithCatalog()
            => AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => AssetDatabase.LoadAssetAtPath<PrefabCatalog>(GeneratedCatalogs.PathFor(MoldBaker.GeneratedRoot, path)))
                .OrderBy(path => path, StringComparer.Ordinal);

        static JsonArray Arguments(Type scopeType)
            => new((scopeType?.GetCustomAttributes<MoldArgumentAttribute>(inherit: true) ?? Enumerable.Empty<MoldArgumentAttribute>())
                .Where(argument => argument.Type != null).Select(argument => (object)argument.Type.FullName));

        static JsonArray Factories(IReadOnlyList<FactoryBinding> bindings, Transform root)
        {
            var result = new JsonArray();
            foreach (FactoryBinding binding in bindings)
            {
                if (binding.Owner) result.Add(Factory(MoldStateReader.RelativePath(binding.Owner.transform, root), binding.Owner.GetType(), binding.FieldName, binding.Path));
            }
            return result;
        }

        static void AddDeclaredFactories(MonoBehaviour component, JsonArray result)
        {
            foreach (FieldInfo field in MoldBaker.Fields(component.GetType()))
            {
                MoldAttribute attribute = field.GetCustomAttribute<MoldAttribute>();
                if (attribute != null)
                    result.Add(Factory(MoldStateReader.RelativePath(component.transform, component.transform.root), component.GetType(), field.Name, attribute.Path));
            }
        }

        static JsonObject Factory(string objectPath, Type owner, string fieldName, string moldPath)
        {
            Type fieldType = MoldBaker.Fields(owner).FirstOrDefault(field => field.Name == fieldName)?.FieldType;
            return new JsonObject
            {
                { "object", objectPath },
                { "component", owner.FullName },
                { "field", fieldName },
                { "type", fieldType == null ? null : ReadableName(fieldType) },
                { "mold", moldPath }
            };
        }

        // 部品が持つイベントの口。フィールドの宣言だけを見る（注入の中身は、実行しないと分からない）。
        static JsonArray Events(IReadOnlyList<MonoBehaviour> components)
        {
            var names = new SortedSet<string>(StringComparer.Ordinal);
            foreach (MonoBehaviour component in components)
            {
                if (!component) continue;
                foreach (FieldInfo field in MoldBaker.Fields(component.GetType()))
                {
                    if (IsPort(field.FieldType) || field.FieldType.IsDefined(typeof(EventHubAttribute), false)) names.Add(ReadableName(field.FieldType));
                }
            }
            return new JsonArray(names);
        }

        static bool IsPort(Type type) => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(EventPort<>);

        static string LogicalPath(string assetPath)
        {
            string root = MoldBaker.PrefabRoot + "/";
            return assetPath.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? assetPath.Substring(root.Length, assetPath.Length - root.Length - ".prefab".Length) : assetPath;
        }

        static string TypeName(string assemblyQualifiedName) => Type.GetType(assemblyQualifiedName, false)?.FullName ?? assemblyQualifiedName;

        // Factory`1[[System.Func`2[[...]]]] ではなく、ソースに書く形（Factory<Func<Card, CardView>>）にする。
        internal static string ReadableName(Type type)
        {
            if (!type.IsGenericType) return type.FullName ?? type.Name;
            string name = type.Name;
            int arity = name.IndexOf('`');
            return (arity < 0 ? name : name.Substring(0, arity)) + "<" + string.Join(", ", type.GetGenericArguments().Select(ReadableName)) + ">";
        }
    }
}
