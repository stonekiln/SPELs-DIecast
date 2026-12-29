#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を、中身として使う。
using DIecast.Prefabs.Catalogs;
using DIecast.Prefabs.Catalogs.Entries;
using DIecast.Prefabs.Molds;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using DIecast.Scopes.Messages;

namespace DIecast.Editor.Inspectors
{
    [CustomEditor(typeof(MoldMetadata))]
    sealed class MoldMetadataInspector : UnityEditor.Editor
    {
        string foldoutPrefix;
        MoldViewInputsPanel inputsPanel;
        MoldScopePanel scopePanel;

        void OnEnable()
        {
            GlobalObjectId objectId = GlobalObjectId.GetGlobalObjectIdSlow(target);
            foldoutPrefix = "DIecast.MoldMetadata." + (objectId.targetObjectId == 0 ? target.GetInstanceID().ToString() : objectId.ToString());
            inputsPanel = new MoldViewInputsPanel((MoldMetadata)target, Foldout);
            scopePanel = new MoldScopePanel((MoldMetadata)target);
            // 元の変更でプレビューが自動で作り直されたとき、失敗の表示などを最新にする。
            MoldScenePreview.Changed += OnPreviewChanged;
        }

        void OnDisable()
        {
            MoldScenePreview.Changed -= OnPreviewChanged;
        }

        public override void OnInspectorGUI()
        {
            MoldMetadata metadata = (MoldMetadata)target;
            // スコープ型は事前生成の前でも設定できなければならない（型が未設定だと事前生成が止まるため）。
            scopePanel.Draw();
            if (!metadata.IsBaked)
            {
                EditorGUILayout.HelpBox(SpelsMessage.Format(1, "The Mold has not been baked, or its baked data is in an old format. Run SPELs-DIecast > Rebuild open scenes to bake it again."), MessageType.Warning);
                return;
            }

            EditorGUILayout.LabelField("Baked", "Yes");
            if (!Foldout("mold", "Mold", true)) return;
            using (new EditorGUI.IndentLevelScope())
            {
                // この Mold(DI スコープ)の可変部分を、部品ツリーをたどらずにルートで見られるようにする。
                // 入力が無いときは開く中身が無いので、プルダウンにせず件数だけを部品の見出しに揃えて示す。
                if (metadata.ViewInputs.Count == 0)
                    DrawEmptySection("View inputs (0)");
                else if (Foldout("viewInputs", $"View inputs ({metadata.ViewInputs.Count})", true))
                    DrawViewInputs();
                int supportedCount = Enumerable.Range(0, metadata.EditorComponents.Count).Count(index => IsListed(metadata, index));
                if (Foldout("components", $"Components ({supportedCount})", true)) DrawComponents(metadata);
                if (Foldout("factories", $"Factory → Mold ({metadata.Bindings.Count})", true)) DrawFactories(metadata.Bindings);
            }
        }

        void OnPreviewChanged() => Repaint();

        // 部品や Factory のプルダウンの見出しと同じ字下げで、件数だけを示す。
        static void DrawEmptySection(string label)
            => EditorGUI.LabelField(EditorGUILayout.GetControlRect(), label);

        void DrawViewInputs()
        {
            using (new EditorGUI.IndentLevelScope())
                inputsPanel.Draw();
        }

        void DrawComponents(MoldMetadata metadata)
        {
            using (new EditorGUI.IndentLevelScope())
            {
                for (int index = 0; index < metadata.EditorComponents.Count; index++)
                {
                    MonoBehaviour component = metadata.Components[index];
                    MoldMetadata.ComponentInfo info = metadata.EditorComponents[index];
                    // SPELs が対応するインターフェイスを持たない部品は、Mold の挙動に関わらないので一覧に出さない。
                    if (!IsListed(metadata, index)) continue;
                    if (ComponentFoldout("component." + index, DisplayName(info.Name, component), component)) DrawInterfaces(info);
                }
            }
        }

        // 参照が失われた部品(Missing)は、対応外と区別できないので残して警告する。
        static bool IsListed(MoldMetadata metadata, int index)
            => !metadata.Components[index] || metadata.EditorComponents[index].Interfaces.Count > 0;

        // 「▼クラス名 [参照先のスクリプト表示]」を1行に並べる。入力の編集とプレビューは「表示入力」にあるので、
        // 部品は参照元の特定だけを担う。参照欄は表示専用で、ここから参照は差し替えられない。
        bool ComponentFoldout(string key, string typeName, MonoBehaviour component)
        {
            Rect fullRow = EditorGUILayout.GetControlRect();
            Rect row = EditorGUI.IndentedRect(fullRow);
            int savedIndent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            try
            {
                float labelWidth = component ? Mathf.Max(EditorGUIUtility.labelWidth - (row.x - fullRow.x), 60f) : row.width;
                var foldoutRect = new Rect(row.x, row.y, Mathf.Min(labelWidth, row.width), row.height);
                string stateKey = foldoutPrefix + "." + key;
                bool wasOpen = SessionState.GetBool(stateKey, false);
                bool isOpen = EditorGUI.Foldout(foldoutRect, wasOpen, typeName, true);
                if (isOpen != wasOpen) SessionState.SetBool(stateKey, isOpen);

                if (component && row.width > labelWidth)
                {
                    var referenceRect = new Rect(row.x + labelWidth, row.y, row.width - labelWidth, row.height);
                    using (new EditorGUI.DisabledScope(true))
                        EditorGUI.ObjectField(referenceRect, GUIContent.none, component, typeof(MonoBehaviour), true);
                }
                return isOpen;
            }
            finally
            {
                EditorGUI.indentLevel = savedIndent;
            }
        }

        static void DrawInterfaces(MoldMetadata.ComponentInfo info)
        {
            using (new EditorGUI.IndentLevelScope())
            {
                foreach (MoldMetadata.InterfaceInfo contract in info.Interfaces)
                    EditorGUILayout.LabelField(contract.Name);
            }
        }

        static void DrawFactories(IReadOnlyList<FactoryBinding> bindings)
        {
            using (new EditorGUI.IndentLevelScope())
            {
                foreach (FactoryBinding binding in bindings)
                    EditorGUILayout.LabelField(DisplayName(binding.OwnerName, binding.Owner) + "." + binding.FieldName, binding.Path);
            }
        }

        bool Foldout(string key, string label, bool initiallyOpen = false)
        {
            string stateKey = foldoutPrefix + "." + key;
            bool wasOpen = SessionState.GetBool(stateKey, initiallyOpen);
            bool isOpen = EditorGUILayout.Foldout(wasOpen, label, true);
            if (isOpen != wasOpen) SessionState.SetBool(stateKey, isOpen);
            return isOpen;
        }

        static string DisplayName(string name, bool exists)
        {
            if (string.IsNullOrEmpty(name)) return "Missing";
            return exists ? name : name + " (Missing)";
        }
    }

    [CustomEditor(typeof(PrefabCatalog))]
    sealed class PrefabCatalogInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            PrefabCatalog catalog = (PrefabCatalog)target;
            EditorGUILayout.LabelField("Molds reachable from the scene", EditorStyles.boldLabel);
            foreach (MoldEntry entry in catalog.Entries) EditorGUILayout.ObjectField(entry.Path, entry.Prefab, typeof(MoldMetadata), false);
            EditorGUILayout.HelpBox("You can see where each Mold is referenced in SPELs-DIecast > Mold catalog. The contents are updated when you rebuild.", MessageType.Info);
        }
    }

}
