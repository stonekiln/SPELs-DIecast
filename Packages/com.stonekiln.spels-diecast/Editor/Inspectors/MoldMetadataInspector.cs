using DIecast.Lifetimes;
using DIecast.Prefabs.Catalogs;
using DIecast.Prefabs.Catalogs.Entries;
using DIecast.Prefabs.Molds;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DIecast.Editor.Inspectors
{
    [CustomEditor(typeof(MoldMetadata))]
    sealed class MoldMetadataInspector : UnityEditor.Editor
    {
        internal interface IInterfaceDrawer : IDisposable
        {
            void Draw(MonoBehaviour component, MoldMetadata.InterfaceInfo contract);
        }

        static readonly Dictionary<string, Func<MoldMetadata, IInterfaceDrawer>> drawerFactories = new(StringComparer.Ordinal);
        readonly Dictionary<string, IInterfaceDrawer> drawers = new(StringComparer.Ordinal);
        string foldoutPrefix;
        MoldViewInputsPanel inputsPanel;

        static MoldMetadataInspector()
            => RegisterInterfaceDrawer(typeof(IViewBindable), metadata => new MoldViewPreviewDrawer(metadata));

        internal static void RegisterInterfaceDrawer(Type contract, Func<MoldMetadata, IInterfaceDrawer> factory)
            => drawerFactories.Add(contract.AssemblyQualifiedName, factory);

        void OnEnable()
        {
            GlobalObjectId objectId = GlobalObjectId.GetGlobalObjectIdSlow(target);
            foldoutPrefix = "DIecast.MoldMetadata." + (objectId.targetObjectId == 0 ? target.GetInstanceID().ToString() : objectId.ToString());
            inputsPanel = new MoldViewInputsPanel((MoldMetadata)target, Foldout);
            // 元の変更でプレビューが自動で作り直されたとき、失敗の表示などを最新にする。
            MoldScenePreview.Changed += OnPreviewChanged;
        }

        void OnDisable()
        {
            MoldScenePreview.Changed -= OnPreviewChanged;
            foreach (IInterfaceDrawer drawer in drawers.Values) drawer.Dispose();
            drawers.Clear();
        }

        public override void OnInspectorGUI()
        {
            MoldMetadata metadata = (MoldMetadata)target;
            if (!metadata.IsBaked)
            {
                EditorGUILayout.HelpBox("Moldの事前生成情報がないか、保存形式が古くなっています。SPELs-DIecast メニューの Rebuild open scenes で再生成してください。", MessageType.Warning);
                return;
            }

            EditorGUILayout.LabelField("事前生成", "生成済み");
            if (!Foldout("mold", "Mold", true)) return;
            using (new EditorGUI.IndentLevelScope())
            {
                int supportedCount = Enumerable.Range(0, metadata.EditorComponents.Count).Count(index => IsListed(metadata, index));
                if (Foldout("components", $"部品 ({supportedCount})", true)) DrawComponents(metadata);
                // この Mold(DI スコープ)の可変部分を、部品ツリーをたどらずにルートで見られるようにする。
                // 入力が無いときは開く中身が無いので、プルダウンにせず件数だけを部品の見出しに揃えて示す。
                if (metadata.ViewInputs.Count == 0)
                    DrawEmptySection("表示入力 (0)");
                else if (Foldout("viewInputs", $"表示入力 ({metadata.ViewInputs.Count})", true))
                    DrawViewInputs();
                if (Foldout("factories", $"Factory → Mold ({metadata.Bindings.Count})", true)) DrawFactories(metadata.Bindings);
            }
        }

        void OnPreviewChanged() => Repaint();

        // Foldout の三角の分だけ字下げして、プルダウンの見出しと文字の位置を揃える。
        static void DrawEmptySection(string label)
        {
            Rect rect = EditorGUILayout.GetControlRect();
            rect.xMin += 15f;
            EditorGUI.LabelField(rect, label);
        }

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
                    if (Foldout("component." + index, DisplayName(info.Name, component))) DrawComponent(component, info);
                }
            }
        }

        // 参照が失われた部品(Missing)は、対応外と区別できないので残して警告する。
        static bool IsListed(MoldMetadata metadata, int index)
            => !metadata.Components[index] || metadata.EditorComponents[index].Interfaces.Count > 0;

        void DrawComponent(MonoBehaviour component, MoldMetadata.ComponentInfo info)
        {
            using (new EditorGUI.IndentLevelScope())
            {
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.ObjectField("参照", component, typeof(MonoBehaviour), true);

                foreach (MoldMetadata.InterfaceInfo contract in info.Interfaces)
                {
                    EditorGUILayout.LabelField(contract.Name);
                    if (component && drawerFactories.TryGetValue(contract.TypeId, out var factory))
                    {
                        if (!drawers.TryGetValue(contract.TypeId, out IInterfaceDrawer drawer))
                        {
                            drawer = factory((MoldMetadata)target);
                            drawers.Add(contract.TypeId, drawer);
                        }
                        using (new EditorGUI.IndentLevelScope())
                            drawer.Draw(component, contract);
                    }
                }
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
            EditorGUILayout.LabelField("シーンから到達できるMold", EditorStyles.boldLabel);
            foreach (MoldEntry entry in catalog.Entries) EditorGUILayout.ObjectField(entry.Path, entry.Prefab, typeof(MoldMetadata), false);
            EditorGUILayout.HelpBox("SPELs-DIecast/Mold catalogで参照元を確認できます。内容は再生成で更新されます。", MessageType.Info);
        }
    }

}
