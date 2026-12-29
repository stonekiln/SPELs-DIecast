#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を、中身として使う。
using DIecast.Editor.Reports;
using DIecast.Editor.Settings;
using DIecast.Lifetimes;
using DIecast.Prefabs.Catalogs;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DIecast.Editor.Inspectors
{
    /// <summary>Mold の一覧・作成・スクリプト生成・検査と、実行中のスコープとプールの表示。</summary>
    public sealed class MoldCatalogWindow : EditorWindow
    {
        const double CaptureInterval = 0.5;
        static readonly string[] Tabs = { "Molds", "Runtime" };

        int tab;
        Vector2 scroll;
        string search = string.Empty;
        string newMold = string.Empty;
        string failure;
        string[] stray = Array.Empty<string>();
        string[] sceneless = Array.Empty<string>();
        List<MoldRow> rows;
        readonly HashSet<string> selected = new(StringComparer.Ordinal);
        readonly HashSet<string> expanded = new(StringComparer.Ordinal);
        ILookup<string, MoldFinding> findings;
        HashSet<string> validated;

        // 生成の指定。null の欄は、開いたときに設定の値を入れる。
        string className = string.Empty;
        string scriptFolder;
        string scriptNamespace;
        string argumentTypes = string.Empty;
        bool withEvents;

        readonly List<ScopeSnapshot> scopes = new();
        readonly List<PoolSnapshot> pools = new();
        double nextCapture;

        [MenuItem("SPELs-DIecast/Mold catalog")]
        static void Open() => GetWindow<MoldCatalogWindow>("Mold catalog");

        internal static void Open(string logicalPath)
        {
            MoldCatalogWindow window = GetWindow<MoldCatalogWindow>("Mold catalog");
            window.tab = 0;
            window.selected.Clear();
            window.selected.Add(logicalPath);
            window.expanded.Add(logicalPath);
        }

        void OnGUI()
        {
            tab = GUILayout.Toolbar(tab, Tabs);
            if (failure != null) EditorGUILayout.HelpBox(failure, MessageType.Error);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            if (tab == 0) DrawMolds();
            else DrawRuntime();
            EditorGUILayout.EndScrollView();
        }

        // 描画のたびにプロジェクト全体を検索しない。資産が増減したときと、窓に戻ったときだけ調べ直す。
        void OnEnable()
        {
            minSize = new Vector2(480, 240);
            Refresh();
        }
        void OnFocus() => Refresh();
        void OnProjectChange()
        {
            Refresh();
            Repaint();
        }

        void OnInspectorUpdate()
        {
            if (tab != 1 || !EditorApplication.isPlaying || EditorApplication.timeSinceStartup < nextCapture) return;
            nextCapture = EditorApplication.timeSinceStartup + CaptureInterval;
            LifetimeStatistics.Capture(scopes, pools);
            Repaint();
        }

        void Refresh()
        {
            rows = null;
            stray = GeneratedCatalogs.FindStray(MoldBaker.GeneratedRoot);
            sceneless = GeneratedCatalogs.FindSceneless();
        }

        // 例外のまま IMGUI の外へ出すと描画が崩れるので、理由はタブの下に出す。
        void Run(Action action)
        {
            try
            {
                failure = null;
                action();
            }
            catch (Exception exception)
            {
                failure = exception.Message;
                Debug.LogException(exception);
            }
            rows = null;
        }

        // 操作は描画の後で行う。描画の途中で資産を書き換えると、レイアウトが食い違う。
        void Later(Action action) => EditorApplication.delayCall += () =>
        {
            Run(action);
            if (this) Repaint();
        };

        void DrawMolds()
        {
            rows ??= MoldCatalogModel.Collect();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Rebuild (open scenes)")) Later(MoldBaker.RebuildOpenScenes);
                if (GUILayout.Button("Validate all")) Later(() => SetFindings(MoldValidator.Validate(), rows.Select(row => row.AssetPath)));
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                newMold = EditorGUILayout.TextField("New Mold path", newMold);
                using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(newMold) || EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (GUILayout.Button("Create", GUILayout.Width(64)))
                    {
                        string path = newMold;
                        Later(() => MoldAuthoring.Create(path, null, _ => { }));
                    }
                }
            }
            search = EditorGUILayout.TextField("Search", search);
            if (rows.Count == 0) EditorGUILayout.HelpBox("There is no Mold under " + MoldBaker.PrefabRoot + ".", MessageType.Info);
            foreach (MoldRow row in rows)
            {
                if (row.Path.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 && row.Metadata) DrawRow(row);
            }
            DrawGeneration();
            DrawLeftovers("Outside the generated folder (not used)", stray);
            DrawLeftovers("The scene no longer exists", sceneless);
        }

        void DrawRow(MoldRow row)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                bool isSelected = selected.Contains(row.Path);
                if (EditorGUILayout.Toggle(isSelected, GUILayout.Width(16)) != isSelected)
                {
                    if (!selected.Remove(row.Path)) selected.Add(row.Path);
                }
                bool isExpanded = expanded.Contains(row.Path);
                if (EditorGUILayout.Foldout(isExpanded, row.Path, true) != isExpanded)
                {
                    if (!expanded.Remove(row.Path)) expanded.Add(row.Path);
                }
                GUILayout.FlexibleSpace();
                GUILayout.Label(Label(row), EditorStyles.miniLabel);
            }
            if (findings != null && findings[row.AssetPath].Any(finding => finding.Severity == FindingSeverity.Error))
                EditorGUILayout.HelpBox(findings[row.AssetPath].Count(finding => finding.Severity == FindingSeverity.Error) + " error(s)", MessageType.Error);
            if (expanded.Contains(row.Path))
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    DrawDetail(row);
                }
            }
        }

        static string Label(MoldRow row) => row.State switch
        {
            MoldScriptState.Configured => row.Metadata.ScopeType.Name,
            MoldScriptState.CandidateFound => "found " + row.Candidate.Name,
            MoldScriptState.Compiling => "waiting for compile",
            MoldScriptState.TypeNotFound => "type not found",
            _ => "no script"
        };

        void DrawDetail(MoldRow row)
        {
            EditorGUILayout.ObjectField("Prefab", row.Metadata.gameObject, typeof(GameObject), false);
            new MoldScopePanel(row.Metadata).Draw();
            string components = string.Join(", ", row.Metadata.Components.Where(component => component).Select(component => component.GetType().Name));
            EditorGUILayout.LabelField("Components", components.Length == 0 ? "-" : components, EditorStyles.wordWrappedLabel);
            foreach (string spawner in row.Spawners) EditorGUILayout.LabelField("Spawned by", spawner, EditorStyles.wordWrappedLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(EditorGUI.indentLevel * 15);
                if (GUILayout.Button("Open Prefab")) Later(() => AssetDatabase.OpenAsset(row.Metadata.gameObject));
                using (new EditorGUI.DisabledScope(row.State != MoldScriptState.Configured))
                {
                    if (GUILayout.Button("Open script")) Later(() => AssetDatabase.OpenAsset(MoldCatalogModel.ScriptOf(row.Metadata.ScopeType)));
                }
                if (GUILayout.Button("Validate")) Later(() => SetFindings(MoldValidator.ValidateAssets(new[] { row.AssetPath }), new[] { row.AssetPath }));
                if (row.State == MoldScriptState.CandidateFound && GUILayout.Button("Use " + row.Candidate.Name))
                    Later(() => MoldAuthoring.SetScopeType(row.Path, row.Candidate));
                if (row.State == MoldScriptState.Compiling && GUILayout.Button("Cancel generation")) Later(() => Cancel(row.Path));
            }
            if (validated != null && validated.Contains(row.AssetPath))
            {
                if (!findings[row.AssetPath].Any()) EditorGUILayout.HelpBox("No problem was found.", MessageType.Info);
                foreach (MoldFinding finding in findings[row.AssetPath])
                {
                    EditorGUILayout.HelpBox((finding.Component.Length == 0 ? string.Empty : finding.Component + ": ") + finding.Message,
                        finding.Severity == FindingSeverity.Error ? MessageType.Error : MessageType.Info);
                }
            }
        }

        void SetFindings(ValidationReport report, IEnumerable<string> assetPaths)
        {
            findings = report.Findings.ToLookup(finding => finding.Asset, StringComparer.Ordinal);
            validated = new HashSet<string>(assetPaths, StringComparer.Ordinal);
        }

        static void Cancel(string path)
        {
            bool delete = EditorUtility.DisplayDialog("Cancel generation", "Also delete the generated scripts of " + path + "?", "Delete", "Keep");
            MoldAuthoring.CancelPending(path, delete);
        }

        void DrawGeneration()
        {
            List<MoldRow> targets = rows.Where(row => selected.Contains(row.Path)
                && (row.State == MoldScriptState.NotGenerated || row.State == MoldScriptState.CandidateFound)).ToList();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Script generation (" + targets.Count + " selected Mold(s) without a script)", EditorStyles.boldLabel);
            if (targets.Count == 0)
            {
                EditorGUILayout.HelpBox("Select Molds that have no script with the checkboxes.", MessageType.None);
                return;
            }
            MoldRow[] found = targets.Where(row => row.State == MoldScriptState.CandidateFound).ToArray();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (found.Length != 0 && GUILayout.Button("Use the found scope types (" + found.Length + ")"))
                    Later(() => { foreach (MoldRow row in found) MoldAuthoring.SetScopeType(row.Path, row.Candidate); });
            }
            scriptFolder ??= MoldSettings.ScriptFolder;
            scriptNamespace ??= MoldSettings.ScriptNamespace;
            if (targets.Count == 1) className = EditorGUILayout.TextField(new GUIContent("Class name", "Empty: the Prefab name + Lifetime"), className);
            scriptFolder = EditorGUILayout.TextField(new GUIContent("Folder", "{name} is replaced by the Prefab name"), scriptFolder);
            scriptNamespace = EditorGUILayout.TextField(new GUIContent("Namespace", "{name} is replaced by the Prefab name"), scriptNamespace);
            argumentTypes = EditorGUILayout.TextField(new GUIContent("Argument types", "Full type names separated by commas"), argumentTypes);
            withEvents = EditorGUILayout.Toggle("Event and Installer", withEvents);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
            {
                if (GUILayout.Button("Generate scripts"))
                {
                    string[] paths = targets.Select(row => row.Path).ToArray();
                    Later(() => Generate(paths));
                }
            }
        }

        void Generate(string[] paths)
        {
            MoldScriptOptions options = new()
            {
                ClassName = paths.Length == 1 && !string.IsNullOrWhiteSpace(className) ? className.Trim() : null,
                Folder = scriptFolder,
                Namespace = scriptNamespace,
                WithEvents = withEvents,
                ArgumentTypes = argumentTypes.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(name => ParseType(name.Trim())).ToArray()
            };
            foreach (string path in paths) MoldAuthoring.GenerateScripts(path, options);
            selected.Clear();
            className = string.Empty;
        }

        static Type ParseType(string name)
        {
            Type[] matches = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType(name, throwOnError: false)).Where(type => type != null).ToArray();
            if (matches.Length == 1) return matches[0];
            throw new ArgumentException(Scopes.Messages.SpelsMessage.Format(124, "The argument type was not found, or the name is ambiguous: " + name));
        }

        // 消してよいかは利用者にしか分からない（別ブランチのシーンのものかもしれない）ので、示すだけで消さない。
        static void DrawLeftovers(string title, string[] paths)
        {
            if (paths.Length == 0) return;
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(title, MessageType.Warning);
            foreach (string path in paths)
                EditorGUILayout.ObjectField(path, AssetDatabase.LoadAssetAtPath<PrefabCatalog>(path), typeof(PrefabCatalog), false);
        }

        void DrawRuntime()
        {
            if (!EditorApplication.isPlaying)
            {
                EditorGUILayout.HelpBox("Enter Play Mode to see the scopes and the pools.", MessageType.Info);
                return;
            }
            LifetimeCounters total = LifetimeStatistics.Counters;
            EditorGUILayout.LabelField("Alive " + total.Alive + ", in use " + total.InUse + ", created " + total.Created
                + ", pool hits " + total.PoolHits + ", misses " + total.PoolMisses);
            if (GUILayout.Button("Copy as text")) EditorGUIUtility.systemCopyBuffer = LifetimeStatistics.Describe();

            EditorGUILayout.LabelField("Scopes", EditorStyles.boldLabel);
            int[] depths = new int[scopes.Count];
            for (int index = 0; index < scopes.Count; index++)
            {
                ScopeSnapshot scope = scopes[index];
                if (scope.ParentIndex >= 0) depths[index] = depths[scope.ParentIndex] + 1;
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(depths[index] * 15);
                    string title = scope.ScopeType.Name + (scope.MoldName.Length == 0 ? string.Empty : " (" + scope.MoldName + ")");
                    if (GUILayout.Button(title, EditorStyles.label, GUILayout.MinWidth(0)) && scope.GameObject) EditorGUIUtility.PingObject(scope.GameObject);
                    GUILayout.FlexibleSpace();
                    GUILayout.Label(scope.State.ToString(), EditorStyles.miniLabel, GUILayout.Width(72));
                }
            }

            EditorGUILayout.LabelField("Pools", EditorStyles.boldLabel);
            DrawPoolRow("Mold", "Active", "Idle", "Max", "Hits", "Misses", "Discarded");
            foreach (PoolSnapshot pool in pools)
            {
                DrawPoolRow(pool.MoldName, pool.Active.ToString(), pool.Idle.ToString(), pool.MaxRetained.ToString(),
                    pool.Hits.ToString(), pool.Misses.ToString(), pool.Discarded.ToString());
            }
        }

        static void DrawPoolRow(string name, params string[] values)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(name, GUILayout.MinWidth(0));
                GUILayout.FlexibleSpace();
                foreach (string value in values) GUILayout.Label(value, GUILayout.Width(58));
            }
        }
    }
}
