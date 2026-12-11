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
                drawHeaderCallback = rect => EditorGUI.LabelField(rect, "Priority (higher wins)"),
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
                options.Add(element.stringValue + "(not in the asset)");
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
                EditorGUILayout.HelpBox("Set an Action asset to pick Map names and to check keys that overlap.", MessageType.Info);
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
            EditorGUILayout.HelpBox("Maps that are not in the list are treated as the lowest priority (all equal): " + string.Join(", ", unlisted), MessageType.None);
            if (GUILayout.Button("Add Maps that are not in the list to the end"))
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
            EditorGUILayout.LabelField("Maps that bind the same key (when active at the same time, the higher one receives the press)", EditorStyles.boldLabel);
            foreach (InputBindingOverlap overlap in overlaps)
            {
                string line = overlap.IsTied
                    ? overlap.Path + "   " + overlap.HigherMap + " = " + overlap.LowerMap + "(same priority: both receive it)"
                    : overlap.Path + "   " + overlap.HigherMap + " > " + overlap.LowerMap;
                EditorGUILayout.HelpBox(line, overlap.IsTied ? MessageType.Warning : MessageType.None);
            }
        }
    }
}
