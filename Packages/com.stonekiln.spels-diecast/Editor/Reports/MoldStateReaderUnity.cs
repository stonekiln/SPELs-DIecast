#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を、中身として使う。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DIecast.Editor.Json;
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using DIecast.Scopes.Messages;
using UnityEditor;
using UnityEngine;

namespace DIecast.Editor.Reports
{
    /// <summary>
    /// Prefab・置いた Mold の、階層・部品・保存された値を読む。参照が空か、切れているか、入っているかを区別する。
    /// YAML の fileID を追わなくても、Inspector で見えるのと同じことが分かるようにする。
    /// </summary>
    internal static class MoldStateReader
    {
        // 大きな配列（タイルの表など）や深い入れ子で、出力が読めない大きさになるのを防ぐ。省いたことは件数で示す。
        const int MaxItems = 16;
        const int MaxDepth = 4;

        /// <summary>部品ごとに呼ばれ、切れた参照と空の参照を知らせる。</summary>
        internal delegate void ReferenceVisitor(string objectPath, MonoBehaviour component, string field, bool isMissing);

        internal static JsonArray ReadObjects(GameObject root, ReferenceVisitor visit = null)
        {
            var objects = new JsonArray();
            foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
                objects.Add(ReadObject(node, root.transform, visit));
            return objects;
        }

        static JsonObject ReadObject(Transform node, Transform root, ReferenceVisitor visit)
        {
            string path = RelativePath(node, root);
            var components = new JsonArray();
            foreach (Component component in node.GetComponents<Component>())
            {
                if (component is MoldMetadata or MoldSceneBootstrap or Transform) continue;
                if (!component) components.Add(new JsonObject { { "type", null }, { "missingScript", true } });
                else if (component is MonoBehaviour behaviour) components.Add(ReadBehaviour(path, behaviour, visit));
                // Unity の標準の部品は、何が付いているかだけを示す。値まで出すと、肝心の部品が埋もれる。
                else components.Add(new JsonObject { { "type", component.GetType().FullName } });
            }
            var result = new JsonObject { { "path", path } };
            if (!node.gameObject.activeSelf) result["active"] = false;
            result["components"] = components;
            return result;
        }

        static JsonObject ReadBehaviour(string path, MonoBehaviour component, ReferenceVisitor visit)
        {
            Type type = component.GetType();
            var result = new JsonObject { { "type", type.FullName } };
            string script = AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(component));
            if (script.Length != 0) result["script"] = script;
            JsonArray roles = Roles(component);
            if (roles.Count != 0) result["roles"] = roles;

            var fields = new JsonObject();
            using var serialized = new SerializedObject(component);
            SerializedProperty property = serialized.GetIterator();
            for (bool enterChildren = true; property.NextVisible(enterChildren); enterChildren = false)
            {
                if (property.propertyPath == "m_Script") continue;
                fields[property.name] = ReadValue(property, 0, (field, isMissing) => visit?.Invoke(path, component, field, isMissing));
            }
            if (fields.Count != 0) result["fields"] = fields;
            return result;
        }

        // 部品がライフサイクルのどの段階に参加するか。ソースを開かずに、呼ばれるメソッドが分かる。
        static JsonArray Roles(MonoBehaviour component)
        {
            var roles = new JsonArray();
            if (component is IInjectable) roles.Add(nameof(IInjectable));
            if (component is DIecast.Prefabs.ILifetimeSpawner) roles.Add(nameof(DIecast.Prefabs.ILifetimeSpawner));
            foreach (Type contract in component.GetType().GetInterfaces().Where(item => item.Namespace == "DIecast.Lifetimes").OrderBy(item => item.Name, StringComparer.Ordinal))
                roles.Add(contract.Name);
            return roles;
        }

        static object ReadValue(SerializedProperty property, int depth, Action<string, bool> visitReference)
        {
            switch (property.propertyType)
            {
                case SerializedPropertyType.Boolean: return property.boolValue;
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.LayerMask:
                case SerializedPropertyType.Character: return new JsonNumber(property.longValue);
                case SerializedPropertyType.Float: return ReadFloat(property.doubleValue);
                // 文字列は、鍵や個人の情報が入りうるので中身を出さない。空かどうかが分かれば、設定漏れは見つかる。
                case SerializedPropertyType.String: return property.stringValue.Length == 0 ? string.Empty : "(string, " + property.stringValue.Length + " characters)";
                case SerializedPropertyType.Enum:
                    return property.enumValueIndex >= 0 && property.enumValueIndex < property.enumNames.Length
                        ? property.enumNames[property.enumValueIndex] : new JsonNumber(property.intValue);
                case SerializedPropertyType.ObjectReference: return ReadReference(property, visitReference);
                case SerializedPropertyType.ManagedReference:
                    return property.managedReferenceFullTypename.Length == 0 ? null : "(managed reference, " + property.managedReferenceFullTypename + ")";
                case SerializedPropertyType.Generic: return ReadGroup(property, depth, visitReference);
                // Vector・Color・Rect など。
                default: return Convert.ToString(property.boxedValue, CultureInfo.InvariantCulture);
            }
        }

        static object ReadFloat(double value)
            => double.IsNaN(value) || double.IsInfinity(value) ? value.ToString(CultureInfo.InvariantCulture)
                : new JsonNumber(((float)value).ToString("R", CultureInfo.InvariantCulture));

        static object ReadGroup(SerializedProperty property, int depth, Action<string, bool> visitReference)
        {
            if (depth == MaxDepth) return "(omitted)";
            if (property.isArray)
            {
                var items = new JsonArray();
                int count = Math.Min(property.arraySize, MaxItems);
                for (int index = 0; index < count; index++) items.Add(ReadValue(property.GetArrayElementAtIndex(index), depth + 1, visitReference));
                if (count != property.arraySize) items.Add("(" + (property.arraySize - count) + " more)");
                return items;
            }
            var group = new JsonObject();
            SerializedProperty child = property.Copy();
            SerializedProperty end = property.GetEndProperty();
            for (bool enterChildren = true; child.NextVisible(enterChildren) && !SerializedProperty.EqualContents(child, end); enterChildren = false)
                group[child.name] = ReadValue(child, depth + 1, visitReference);
            return group;
        }

        static object ReadReference(SerializedProperty property, Action<string, bool> visitReference)
        {
            UnityEngine.Object target = property.objectReferenceValue;
            if (!target)
            {
                // 参照の番号が残っているのに対象が無いものが、Inspector の Missing。番号が 0 のものは None。
                bool isMissing = property.objectReferenceInstanceIDValue != 0;
                visitReference(property.propertyPath, isMissing);
                return new JsonObject { { "reference", isMissing ? "missing" : "none" } };
            }
            string asset = AssetDatabase.GetAssetPath(target);
            var result = new JsonObject { { "reference", asset.Length == 0 ? "scene" : "asset" }, { "type", target.GetType().FullName } };
            if (asset.Length != 0) result["asset"] = asset;
            Transform node = target is GameObject instance ? instance.transform : target is Component component ? component.transform : null;
            result["name"] = node ? RelativePath(node, node.root) : target.name;
            return result;
        }

        internal static string RelativePath(Transform node, Transform root)
            => node == root || !node.parent ? node.name : RelativePath(node.parent, root) + "/" + node.name;

        /// <summary>切れた参照は誤り、空の参照は、任意かもしれないので知らせるだけにする。</summary>
        internal static MoldFinding ToFinding(string asset, string objectPath, MonoBehaviour component, string field, bool isMissing)
        {
            string location = objectPath + ": " + component.GetType().Name;
            return isMissing
                ? new MoldFinding(FindingSeverity.Error, asset, location, SpelsMessage.Format(112, asset + ": " + location + "." + field + ": The referenced object is missing (it was deleted, or its file was not imported)."))
                : new MoldFinding(FindingSeverity.Info, asset, location, SpelsMessage.Format(113, asset + ": " + location + "." + field + ": No object is assigned."));
        }
    }
}
