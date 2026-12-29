#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を、中身として使う。
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using DIecast.Scopes.Roots;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Compilation;
using UnityEngine;
using DIecast.Scopes.Messages;

namespace DIecast.Editor.Inspectors
{
    // Mold のスコープ型と、置いた Mold が受け取る引数を、MoldMetadata の Inspector で編集する。
    // スコープ型は Prefab が持つ（Spawner は指定しない）ので、シーンに置いたインスタンスでは変更できない。
    // 引数の値は置いた場所ごとに上書きできる。事前生成の前でも設定できるよう、保存形式が古い Mold でも描く。
    sealed class MoldScopePanel
    {
        static Type[] candidates;
        // Popup に渡す表示名。0 番目は「未設定」などの先頭の項目で、描くたびに差し替える。候補と一緒に1回だけ作る。
        static string[] popupLabels;

        readonly MoldMetadata metadata;
        string error;
        internal string Error => error;

        internal MoldScopePanel(MoldMetadata metadata) => this.metadata = metadata;

        internal void Draw()
        {
            // シーンごとの Root 用のデータは、Mold ではないのでスコープ型を持たない。
            if (metadata.TryGetComponent(out MoldSceneBootstrap _)) return;

            DrawScopeType();
            DrawRegistration();
            DrawRootIsScope();
            DrawRuntimeOnlyArguments();
            DrawArguments();
        }

        // シリアライズできない型の引数は入力欄にならない（スロットが無い）ので、DrawArguments の前に理由を出す。
        // 置いたインスタンスは Play・ビルドで必ず止まるのでエラー。Prefab 側は Factory 専用として正しく使えるので、案内に留める。
        void DrawRuntimeOnlyArguments()
        {
            string reason = MoldArgumentBaker.DiagnoseRuntimeOnly(metadata, out bool declarationInvalid);
            if (reason == null) return;
            bool placed = PrefabUtility.IsPartOfPrefabInstance(metadata);
            EditorGUILayout.HelpBox(reason, placed || declarationInvalid ? MessageType.Error : MessageType.Info);
        }

        void DrawScopeType()
        {
            Type current = metadata.ScopeType;
            bool hasName = !string.IsNullOrEmpty(metadata.ScopeTypeName);
            bool isInstance = PrefabUtility.IsPartOfPrefabInstance(metadata);
            Type[] choices = Candidates();

            // 0 番目は「未設定」。設定済みでも型が見つからない（改名・削除）ときは、その名前を残して示す。
            int selected = current == null ? 0 : Array.IndexOf(choices, current) + 1;
            string first = "(not set)";
            if (hasName && current == null) first = "(not found) " + metadata.ScopeTypeName;
            else if (current != null && selected == 0) first = "(not selectable) " + current.FullName;
            popupLabels[0] = first;

            using (new EditorGUI.DisabledScope(isInstance))
            {
                EditorGUI.BeginChangeCheck();
                int next = EditorGUILayout.Popup("Scope type", Mathf.Max(selected, 0), popupLabels);
                if (EditorGUI.EndChangeCheck() && next != selected) ApplyScopeType(next == 0 ? null : choices[next - 1]);
            }

            if (isInstance)
                EditorGUILayout.HelpBox("The scope type is set on the original Prefab.", MessageType.None);
            else if (current == null)
                EditorGUILayout.HelpBox(hasName ? SpelsMessage.Format(5, "The configured scope type was not found. Select it again.") : SpelsMessage.Format(4, "The scope type is not set. It is required for Molds spawned by a Factory and for Molds placed in a scene."), MessageType.Warning);
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
            DrawGenerateEntry(current == null && !hasName);
        }

        // 型が未設定の Mold の Prefab からは、生成の画面をそのまま開ける。
        void DrawGenerateEntry(bool isUnset)
        {
            if (!isUnset || EditorWindow.focusedWindow is MoldCatalogWindow) return;
            string assetPath = AssetDatabase.GetAssetPath(metadata.gameObject);
            string root = MoldBaker.PrefabRoot + "/";
            if (!assetPath.StartsWith(root, StringComparison.Ordinal) || !assetPath.EndsWith(".prefab", StringComparison.Ordinal)) return;
            if (GUILayout.Button("Generate script..."))
                MoldCatalogWindow.Open(assetPath.Substring(root.Length, assetPath.Length - root.Length - ".prefab".Length));
        }

        // Register を書いたかどうかで登録の内容が変わるので、クラスを開かずに分かるようにする。
        void DrawRegistration()
        {
            string registration = MoldCatalogModel.DescribeRegistration(metadata);
            if (registration != null) EditorGUILayout.LabelField("Registration", registration, EditorStyles.wordWrappedLabel);
        }

        // 生成した個体の形の選択。置いた Mold は常にルートがスコープなので、Factory で生成する個体だけに効く。
        void DrawRootIsScope()
        {
            using (new EditorGUI.DisabledScope(PrefabUtility.IsPartOfPrefabInstance(metadata)))
            {
                EditorGUI.BeginChangeCheck();
                bool next = EditorGUILayout.Toggle(new GUIContent("Use root as scope",
                    "Add the scope to the root of the spawned instance, instead of creating a separate scope GameObject under the parent Lifetime. Placed Molds always work this way."),
                    metadata.RootIsScope);
                if (EditorGUI.EndChangeCheck()) ApplyRootIsScope(next);
            }
        }

        internal void ApplyRootIsScope(bool value)
        {
            Undo.RecordObject(metadata, "Change Mold Root Scope");
            metadata.EditorSetRootIsScope(value);
            EditorUtility.SetDirty(metadata);
        }

        // 型を変えたら、[MoldArgument] の宣言に合わせて引数スロットを作り直す（同じ型のスロットは入力値を引き継ぐ）。
        internal void ApplyScopeType(Type scope)
        {
            Undo.RecordObject(metadata, "Change Mold Scope Type");
            metadata.EditorSetScopeType(scope);
            try
            {
                MoldArgumentBaker.BakeSlots(metadata, MoldArgumentBaker.ReadDeclaration(metadata, metadata.name));
                error = null;
            }
            catch (BuildFailedException exception)
            {
                // 宣言が不正でも型の設定は残し、直す場所が分かるようにする。事前生成も同じ理由で止まる。
                MoldArgumentBaker.BakeSlots(metadata, null);
                error = exception.Message;
            }
            EditorUtility.SetDirty(metadata);
        }

        void DrawArguments()
        {
            if (metadata.ArgumentSlots.Count == 0) return;

            bool placed = PrefabUtility.IsPartOfPrefabInstance(metadata);
            if (!placed)
            {
                // Factory で生成する Mold は Spawn の引数だけを使うので、Prefab 側には値を入力させず、宣言された型だけを示す。
                EditorGUILayout.LabelField("Arguments (entered on the placed Mold)", EditorStyles.boldLabel);
                foreach (MoldArgumentSlot slot in metadata.ArgumentSlots)
                    EditorGUILayout.LabelField(Type.GetType(slot.TypeId, throwOnError: false)?.Name ?? slot.TypeId);
                EditorGUILayout.HelpBox("Values are entered in the Inspector of the Mold placed in the scene. When a Factory spawns the Mold, the arguments passed to Spawn are used, so no values are entered here.", MessageType.None);
                return;
            }

            EditorGUILayout.LabelField("Arguments (inputs of the placed Mold)", EditorStyles.boldLabel);
            using var serialized = new SerializedObject(metadata);
            using var slots = serialized.FindProperty("argumentSlots");
            bool missing = false;
            for (int index = 0; index < metadata.ArgumentSlots.Count; index++)
                missing |= !DrawSlot(metadata.ArgumentSlots[index], slots.GetArrayElementAtIndex(index));
            serialized.ApplyModifiedProperties();

            if (!metadata.ArgumentSlots.All(slot => slot.IsAssigned))
                EditorGUILayout.HelpBox(SpelsMessage.Format(12, "Some arguments are not filled in. A placed Mold needs every argument to be filled in (the checkbox on the left marks a filled one)."), MessageType.Warning);
            if (missing)
                EditorGUILayout.HelpBox("The input for an argument was not found. Rebuild the Mold.", MessageType.Warning);
        }

        // 入力できたら true。値を変えたら、0 や false を入れた場合も区別できるよう、入力済みにする。
        static bool DrawSlot(MoldArgumentSlot slot, SerializedProperty element)
        {
            using (element)
            {
                using var assigned = element.FindPropertyRelative("assigned");
                using var slotValue = element.FindPropertyRelative("slot");
                using var value = slotValue?.FindPropertyRelative("value");
                if (value == null) return false;

                string label = (Type.GetType(slot.TypeId, throwOnError: false)?.Name ?? slot.TypeId);
                using (new EditorGUILayout.HorizontalScope())
                {
                    assigned.boolValue = EditorGUILayout.Toggle(assigned.boolValue, GUILayout.Width(16));
                    EditorGUI.BeginChangeCheck();
                    EditorGUILayout.PropertyField(value, new GUIContent(label), true);
                    if (EditorGUI.EndChangeCheck()) assigned.boolValue = true;
                }
                return true;
            }
        }

        // 生成できるスコープ型だけを並べる。Root はシーンのデータから作られるので、Mold の型にはできない。
        static Type[] Candidates()
        {
            if (candidates != null) return candidates;
            HashSet<string> playerAssemblies = new(CompilationPipeline.GetAssemblies(AssembliesType.Player).Select(assembly => assembly.name));
            candidates = TypeCache.GetTypesDerivedFrom<LifetimeObject>()
                .Where(type => !type.IsAbstract && !type.ContainsGenericParameters && type != typeof(RootLifetimeScope)
                    && playerAssemblies.Contains(type.Assembly.GetName().Name))
                .OrderBy(type => type.FullName, StringComparer.Ordinal).ToArray();
            popupLabels = new string[candidates.Length + 1];
            for (int index = 0; index < candidates.Length; index++) popupLabels[index + 1] = candidates[index].FullName;
            return candidates;
        }
    }
}
