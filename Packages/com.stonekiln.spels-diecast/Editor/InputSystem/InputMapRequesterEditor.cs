using DIecast.Events;
using System;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DIecast.Editor.InputSystem
{
    [CustomEditor(typeof(InputMapRequester))]
    sealed class InputMapRequesterEditor : UnityEditor.Editor
    {
        SerializedProperty maps;
        SerializedProperty actionReference;
        SerializedProperty exclusive;
        ReorderableList mapList;
        string[] mapNames = Array.Empty<string>();

        void OnEnable()
        {
            maps = serializedObject.FindProperty("maps");
            actionReference = serializedObject.FindProperty("actionReference");
            exclusive = serializedObject.FindProperty("exclusive");
            mapList = new ReorderableList(serializedObject, maps, true, true, true, true)
            {
                drawHeaderCallback = rect => EditorGUI.LabelField(rect, maps.displayName),
                drawElementCallback = DrawMap,
                onAddCallback = AddMap,
                elementHeight = EditorGUIUtility.singleLineHeight + 4,
            };
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(actionReference);
            var asset = actionReference.objectReferenceValue as InputActionAsset;
            mapNames = asset ? asset.actionMaps.Select(map => map.name).ToArray() : Array.Empty<string>();
            mapList.DoLayoutList();
            if (!asset)
                EditorGUILayout.HelpBox("Set the same Action asset as the InputSystemHost to pick Maps from a list.", MessageType.Info);
            else if (mapNames.Length == 0)
                EditorGUILayout.HelpBox("The Action asset has no Maps.", MessageType.Warning);
            EditorGUILayout.PropertyField(exclusive);
            serializedObject.ApplyModifiedProperties();
        }

        void DrawMap(Rect rect, int index, bool isActive, bool isFocused)
        {
            var map = maps.GetArrayElementAtIndex(index);
            rect.y += 2;
            rect.height = EditorGUIUtility.singleLineHeight;
            if (mapNames.Length == 0)
            {
                EditorGUI.PropertyField(rect, map, GUIContent.none);
                return;
            }

            int current = Array.IndexOf(mapNames, map.stringValue);
            string[] options = mapNames;
            if (current < 0)
            {
                current = options.Length;
                string missing = string.IsNullOrEmpty(map.stringValue) ? "None selected" : map.stringValue + "(not in the asset)";
                options = mapNames.Append(missing).ToArray();
            }

            EditorGUI.BeginProperty(rect, GUIContent.none, map);
            int selected = EditorGUI.Popup(rect, current, options);
            if (selected != current && selected >= 0 && selected < mapNames.Length)
                map.stringValue = mapNames[selected];
            EditorGUI.EndProperty();
        }

        void AddMap(ReorderableList list)
        {
            int index = maps.arraySize++;
            maps.GetArrayElementAtIndex(index).stringValue = string.Empty;
            list.index = index;
        }
    }
}
