using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DIecast.Editor.Inspectors
{
    // プレビューの複製と元の Prefab のシリアライズ値を比べ、選んだ差分だけを元へ書き戻す。
    // 元では Injection・Initialize・update を動かさない。複製が持つ結果の値を、SerializedObject で写すだけにする。
    // 写せるのは「元と複製の両方にある GameObject・部品」の値に限る。子や部品の増減、複製の中でだけ作られた
    // オブジェクトへの参照（マテリアルのインスタンスなど）は、元の構造を勝手に変えないため反映せず、理由を一覧に出す。
    sealed class MoldPreviewDiff
    {
        // 階層や識別のための値で、「表示の結果」ではないので比べない。
        static readonly HashSet<string> IgnoredProperties = new(StringComparer.Ordinal)
        {
            "m_ObjectHideFlags", "m_CorrespondingSourceObject", "m_PrefabInstance", "m_PrefabAsset", "m_GameObject",
            "m_EditorHideFlags", "m_EditorClassIdentifier", "m_Script", "m_Children", "m_Father", "m_RootOrder",
            "m_LocalEulerAnglesHint", "m_Component"
        };

        static readonly string[] GameObjectProperties = { "m_Name", "m_Layer", "m_IsActive", "m_TagString", "m_StaticEditorFlags" };

        internal sealed class Change
        {
            internal string Key { get; }
            internal string Where { get; }
            internal string Label { get; }
            internal string PropertyPath { get; }
            internal string Before { get; }
            internal string After { get; }
            internal Object Original { get; }
            internal Object Clone { get; }

            // 同じ型の部品が同じ GameObject に複数あっても区別できるよう、部品の順番をキーに含める。
            internal Change(string where, string label, int ordinal, string propertyPath, string before, string after, Object original, Object clone)
            {
                Key = where + "|" + label + "#" + ordinal + "|" + propertyPath;
                Where = where;
                Label = label;
                PropertyPath = propertyPath;
                Before = before;
                After = after;
                Original = original;
                Clone = clone;
            }

            internal string Summary => Where + " / " + Label + " / " + PropertyPath + ": " + Before + " → " + After;
        }

        sealed class Target
        {
            internal Object Original;
            internal Object Clone;
            internal string Where;
            internal string Label;
            internal int Ordinal;
            internal bool IsGameObject;
            internal bool IsRoot;
        }

        readonly List<Target> targets = new();
        readonly List<Change> changes = new();
        readonly List<string> skipped = new();
        readonly Dictionary<Object, Object> cloneToOriginal = new();
        readonly Transform cloneRoot;

        internal IReadOnlyList<Change> Changes => changes;

        /// <summary>反映できない差分と、その理由。</summary>
        internal IReadOnlyList<string> Skipped => skipped;

        MoldPreviewDiff(Transform cloneRoot)
        {
            this.cloneRoot = cloneRoot;
        }

        internal static MoldPreviewDiff Compute(GameObject original, GameObject clone)
        {
            var diff = new MoldPreviewDiff(clone.transform);
            diff.Pair(original.transform, clone.transform, original.name, true);
            // 階層の別の枝への参照も付け替えられるよう、全部の対応づけが終わってから値を比べる。
            foreach (Target target in diff.targets)
                diff.Collect(target);
            return diff;
        }

        /// <summary>選んだ差分を元へ書く。1回の Undo で戻せる。書いた個数を返す。</summary>
        internal int Apply(ISet<string> selectedKeys)
        {
            List<Change> chosen = changes.Where(change => selectedKeys.Contains(change.Key) && change.Original && change.Clone).ToList();
            if (chosen.Count == 0) return 0;

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("プレビューの値を Prefab へ反映");
            int group = Undo.GetCurrentGroup();
            foreach (var byTarget in chosen.GroupBy(change => change.Original))
            {
                using var originalSerialized = new SerializedObject(byTarget.Key);
                using var cloneSerialized = new SerializedObject(byTarget.First().Clone);
                foreach (Change change in byTarget)
                {
                    using var source = cloneSerialized.FindProperty(change.PropertyPath);
                    using var destination = originalSerialized.FindProperty(change.PropertyPath);
                    if (source != null && destination != null) CopyValue(source, destination);
                }
                originalSerialized.ApplyModifiedProperties();
            }
            Undo.CollapseUndoOperations(group);
            return chosen.Count;
        }

        // 元と複製を、同じ位置の GameObject・部品どうしで組にする。子の名前や部品の型が合わない位置は、
        // 構造が変わったものとして反映の対象外にする。
        void Pair(Transform original, Transform clone, string where, bool isRoot)
        {
            cloneToOriginal[clone.gameObject] = original.gameObject;
            targets.Add(new Target { Original = original.gameObject, Clone = clone.gameObject, Where = where, Label = "GameObject", IsGameObject = true, IsRoot = isRoot });

            Component[] originalComponents = ComponentsOf(original.gameObject);
            Component[] cloneComponents = ComponentsOf(clone.gameObject);
            if (originalComponents.Length != cloneComponents.Length)
                skipped.Add(where + ": 部品の数が違います（元 " + originalComponents.Length + "、複製 " + cloneComponents.Length + "）。増減は反映しません。");
            for (int index = 0; index < Math.Min(originalComponents.Length, cloneComponents.Length); index++)
            {
                if (originalComponents[index].GetType() != cloneComponents[index].GetType())
                {
                    skipped.Add(where + ": " + index + " 番目の部品の型が違います。");
                    continue;
                }
                cloneToOriginal[cloneComponents[index]] = originalComponents[index];
                targets.Add(new Target { Original = originalComponents[index], Clone = cloneComponents[index], Where = where, Label = originalComponents[index].GetType().Name, Ordinal = index });
            }

            int childCount = Math.Min(original.childCount, clone.childCount);
            if (original.childCount != clone.childCount)
                skipped.Add(where + ": 子の数が違います（元 " + original.childCount + "、複製 " + clone.childCount + "）。増減は反映しません。");
            var childPairs = new List<(Transform Original, Transform Clone, string Where)>();
            for (int index = 0; index < childCount; index++)
            {
                Transform originalChild = original.GetChild(index);
                Transform cloneChild = clone.GetChild(index);
                if (originalChild.name != cloneChild.name)
                {
                    skipped.Add(where + ": " + index + " 番目の子の名前が違います（" + originalChild.name + " と " + cloneChild.name + "）。");
                    continue;
                }
                childPairs.Add((originalChild, cloneChild, where + "/" + originalChild.name));
            }

            foreach (var child in childPairs)
                Pair(child.Original, child.Clone, child.Where, false);
        }

        void Collect(Target target)
        {
            if (target.IsGameObject) CollectGameObject((GameObject)target.Original, (GameObject)target.Clone, target);
            else CollectObject(target.Original, target.Clone, target);
        }

        static Component[] ComponentsOf(GameObject target)
            => target.GetComponents<Component>().Where(component => component && component is not DIecast.Prefabs.Molds.MoldMetadata).ToArray();

        void CollectGameObject(GameObject original, GameObject clone, Target target)
        {
            using var originalSerialized = new SerializedObject(original);
            using var cloneSerialized = new SerializedObject(clone);
            foreach (string name in GameObjectProperties)
            {
                // ルートの名前は、複製を見分けるため「(Preview)」を付けているので比べない。
                if (target.IsRoot && name == "m_Name") continue;
                using var cloneProperty = cloneSerialized.FindProperty(name);
                using var originalProperty = originalSerialized.FindProperty(name);
                if (cloneProperty != null && originalProperty != null)
                    CollectProperty(cloneProperty, originalProperty, target);
            }
        }

        void CollectObject(Object original, Object clone, Target target)
        {
            using var originalSerialized = new SerializedObject(original);
            using var cloneSerialized = new SerializedObject(clone);
            SerializedProperty iterator = cloneSerialized.GetIterator();
            bool enter = true;
            while (iterator.Next(enter))
            {
                enter = false;
                if (IgnoredProperties.Contains(iterator.name)) continue;
                using var counterpart = originalSerialized.FindProperty(iterator.propertyPath);
                if (counterpart != null) CollectProperty(iterator, counterpart, target);
            }
        }

        void CollectProperty(SerializedProperty clone, SerializedProperty original, Target target)
        {
            if (clone.propertyType == SerializedPropertyType.ManagedReference)
            {
                skipped.Add(Describe(target, clone) + ": [SerializeReference] は反映しません。");
                return;
            }

            if (clone.propertyType == SerializedPropertyType.Generic)
            {
                if (clone.isArray)
                {
                    CollectArray(clone, original, target);
                    return;
                }

                SerializedProperty end = clone.GetEndProperty();
                SerializedProperty child = clone.Copy();
                bool enter = true;
                while (child.Next(enter) && !SerializedProperty.EqualContents(child, end))
                {
                    enter = false;
                    using var counterpart = original.FindPropertyRelative(child.name);
                    if (counterpart != null) CollectProperty(child, counterpart, target);
                }
                return;
            }

            if (!IsDifferent(clone, original, target)) return;
            AddChange(target, clone.propertyPath, Format(original), Format(clone));
        }

        void AddChange(Target target, string propertyPath, string before, string after)
            => changes.Add(new Change(target.Where, target.Label, target.Ordinal, propertyPath, before, after, target.Original, target.Clone));

        static string Describe(Target target, SerializedProperty property) => target.Where + " / " + target.Label + " / " + property.propertyPath;

        void CollectArray(SerializedProperty clone, SerializedProperty original, Target target)
        {
            if (clone.arraySize == original.arraySize)
            {
                for (int index = 0; index < clone.arraySize; index++)
                {
                    using var cloneElement = clone.GetArrayElementAtIndex(index);
                    using var originalElement = original.GetArrayElementAtIndex(index);
                    CollectProperty(cloneElement, originalElement, target);
                }
                return;
            }

            if (!IsReflectable(clone))
            {
                skipped.Add(Describe(target, clone) + ": 複製の中でだけ作られたオブジェクトを参照しているため反映しません。");
                return;
            }
            AddChange(target, clone.propertyPath, "要素 " + original.arraySize + " 個", "要素 " + clone.arraySize + " 個");
        }

        bool IsDifferent(SerializedProperty clone, SerializedProperty original, Target target)
        {
            try
            {
                if (clone.propertyType != SerializedPropertyType.ObjectReference)
                    return !SerializedProperty.DataEquals(clone, original);

                if (!TryResolve(clone.objectReferenceValue, out Object resolved))
                {
                    skipped.Add(Describe(target, clone) + ": 複製の中でだけ作られたオブジェクトを参照しているため反映しません。");
                    return false;
                }
                return resolved != original.objectReferenceValue;
            }
            catch (Exception exception)
            {
                skipped.Add(Describe(target, clone) + ": 比べられませんでした。 " + exception.Message);
                return false;
            }
        }

        // 配列を丸ごと写すとき、要素の参照がすべて元へ付け替えられるかを調べる。
        bool IsReflectable(SerializedProperty property)
        {
            if (property.propertyType == SerializedPropertyType.ObjectReference)
                return TryResolve(property.objectReferenceValue, out _);
            if (property.propertyType == SerializedPropertyType.ManagedReference) return false;
            if (property.propertyType != SerializedPropertyType.Generic) return true;

            if (property.isArray)
            {
                for (int index = 0; index < property.arraySize; index++)
                {
                    using var element = property.GetArrayElementAtIndex(index);
                    if (!IsReflectable(element)) return false;
                }
                return true;
            }

            SerializedProperty end = property.GetEndProperty();
            SerializedProperty child = property.Copy();
            bool enter = true;
            while (child.Next(enter) && !SerializedProperty.EqualContents(child, end))
            {
                enter = false;
                if (!IsReflectable(child)) return false;
            }
            return true;
        }

        // 複製の中のオブジェクトへの参照は、元の対応するオブジェクトへ付け替える。アセットと、複製の外にある
        // シーン上のオブジェクトはそのまま参照できる。複製の中にだけある物と、アセットでもシーン上の物でもない
        // 実体（マテリアルのインスタンスなど）は、元に写せないので false にする。
        bool TryResolve(Object cloneValue, out Object resolved)
        {
            resolved = cloneValue;
            if (!cloneValue) return true;
            if (cloneToOriginal.TryGetValue(cloneValue, out Object mapped))
            {
                resolved = mapped;
                return true;
            }
            if (EditorUtility.IsPersistent(cloneValue)) return true;

            Transform owner = cloneValue is GameObject gameObject ? gameObject.transform
                : cloneValue is Component component ? component.transform : null;
            return owner && !owner.IsChildOf(cloneRoot);
        }

        void CopyValue(SerializedProperty source, SerializedProperty destination)
        {
            if (source.propertyType == SerializedPropertyType.ManagedReference) return;

            if (source.propertyType == SerializedPropertyType.Generic)
            {
                if (source.isArray)
                {
                    destination.arraySize = source.arraySize;
                    for (int index = 0; index < source.arraySize; index++)
                    {
                        using var sourceElement = source.GetArrayElementAtIndex(index);
                        using var destinationElement = destination.GetArrayElementAtIndex(index);
                        CopyValue(sourceElement, destinationElement);
                    }
                    return;
                }

                SerializedProperty end = source.GetEndProperty();
                SerializedProperty child = source.Copy();
                bool enter = true;
                while (child.Next(enter) && !SerializedProperty.EqualContents(child, end))
                {
                    enter = false;
                    using var counterpart = destination.FindPropertyRelative(child.name);
                    if (counterpart != null) CopyValue(child, counterpart);
                }
                return;
            }

            if (source.propertyType == SerializedPropertyType.ObjectReference)
            {
                if (TryResolve(source.objectReferenceValue, out Object resolved)) destination.objectReferenceValue = resolved;
                return;
            }
            destination.boxedValue = source.boxedValue;
        }

        static string Format(SerializedProperty property)
        {
            switch (property.propertyType)
            {
                case SerializedPropertyType.ObjectReference:
                    return property.objectReferenceValue ? property.objectReferenceValue.name : "None";
                case SerializedPropertyType.Enum:
                    return property.enumValueIndex >= 0 && property.enumValueIndex < property.enumDisplayNames.Length
                        ? property.enumDisplayNames[property.enumValueIndex] : property.intValue.ToString();
                case SerializedPropertyType.String:
                    return "\"" + property.stringValue + "\"";
                default:
                    try { return property.boxedValue?.ToString() ?? "null"; }
                    catch (Exception) { return property.propertyType.ToString(); }
            }
        }
    }
}
