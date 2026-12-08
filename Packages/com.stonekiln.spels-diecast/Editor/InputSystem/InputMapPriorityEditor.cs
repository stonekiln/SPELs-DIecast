using DIecast.Events;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DIecast.Editor.InputSystem
{
    /// <summary>
    /// Map の優先順位を並べ替えて確認する Inspector。順位は数値で持たず並び順だけなので、他の Map との相対がそのまま見える。
    /// 資産を指定すると、一覧にない Map と、同じキーを bind している Map の組を表示する。
    /// </summary>
    [CustomEditor(typeof(InputMapPriority))]
    public sealed class InputMapPriorityEditor : UnityEditor.Editor
    {
        ReorderableList list;
        SerializedProperty maps;
        SerializedProperty reference;

        void OnEnable()
        {
            maps = serializedObject.FindProperty("maps");
            reference = serializedObject.FindProperty("reference");
            list = new ReorderableList(serializedObject, maps, draggable: true, displayHeader: true, displayAddButton: true, displayRemoveButton: true)
            {
                drawHeaderCallback = rect => EditorGUI.LabelField(rect, "優先順位（上が優先）"),
                drawElementCallback = DrawElement,
                elementHeight = EditorGUIUtility.singleLineHeight + 4,
            };
        }

        void DrawElement(Rect rect, int index, bool isActive, bool isFocused)
        {
            SerializedProperty element = maps.GetArrayElementAtIndex(index);
            rect.y += 2;
            rect.height = EditorGUIUtility.singleLineHeight;
            var labelRect = new Rect(rect.x, rect.y, 36, rect.height);
            EditorGUI.LabelField(labelRect, "#" + (index + 1));
            var fieldRect = new Rect(rect.x + 40, rect.y, rect.width - 40, rect.height);
            var names = MapNames();
            if (names.Count == 0)
            {
                EditorGUI.PropertyField(fieldRect, element, GUIContent.none);
                return;
            }
            int current = names.IndexOf(element.stringValue);
            var options = new List<string>(names);
            if (current < 0)
            {
                options.Add(element.stringValue + "（資産にない）");
                current = options.Count - 1;
            }
            int selected = EditorGUI.Popup(fieldRect, current, options.ToArray());
            if (selected != current && selected < names.Count) element.stringValue = names[selected];
        }

        List<string> MapNames()
        {
            var names = new List<string>();
            if (reference.objectReferenceValue is InputActionAsset asset)
            {
                foreach (InputActionMap map in asset.actionMaps) names.Add(map.name);
            }
            return names;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(reference);
            list.DoLayoutList();
            serializedObject.ApplyModifiedProperties();

            var priority = (InputMapPriority)target;
            if (!priority.Reference)
            {
                EditorGUILayout.HelpBox("Action 資産を指定すると、Map 名の選択と、重なるキーの確認ができます。", MessageType.Info);
                return;
            }
            DrawUnlistedMaps(priority);
            DrawOverlaps(priority);
        }

        void DrawUnlistedMaps(InputMapPriority priority)
        {
            var unlisted = new List<string>();
            foreach (string name in MapNames())
            {
                if (!Contains(priority, name)) unlisted.Add(name);
            }
            if (unlisted.Count == 0) return;
            EditorGUILayout.HelpBox("一覧にない Map は一番下（同順位）として扱います: " + string.Join(", ", unlisted), MessageType.None);
            if (GUILayout.Button("一覧にない Map を末尾へ追加"))
            {
                serializedObject.Update();
                foreach (string name in unlisted)
                {
                    maps.arraySize++;
                    maps.GetArrayElementAtIndex(maps.arraySize - 1).stringValue = name;
                }
                serializedObject.ApplyModifiedProperties();
            }
        }

        static bool Contains(InputMapPriority priority, string mapName)
        {
            foreach (string name in priority.Maps)
            {
                if (name == mapName) return true;
            }
            return false;
        }

        void DrawOverlaps(InputMapPriority priority)
        {
            List<InputBindingOverlap> overlaps = InputBindingOverlap.Find(priority.Reference, priority);
            if (overlaps.Count == 0) return;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("同じキーを bind している Map（同時に有効なとき、上位が押下を受ける）", EditorStyles.boldLabel);
            foreach (InputBindingOverlap overlap in overlaps)
            {
                string line = overlap.IsTied
                    ? overlap.Path + "   " + overlap.HigherMap + " = " + overlap.LowerMap + "（同順位: 両方に届く）"
                    : overlap.Path + "   " + overlap.HigherMap + " > " + overlap.LowerMap;
                EditorGUILayout.HelpBox(line, overlap.IsTied ? MessageType.Warning : MessageType.None);
            }
        }
    }
}
