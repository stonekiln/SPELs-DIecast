using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using DIecast.Editor.Settings;
using DIecast.Scopes.Messages;

namespace DIecast.Editor
{
    /// <summary>
    /// プロジェクトごとに変わる設定。ProjectSettings に JSON で置き、チームで共有する。
    /// 既定値と同じ項目は書かない。どの項目も既定値なら、ファイルそのものを置かない。
    /// </summary>
    public static class MoldSettings
    {
        /// <summary>設定ファイルが無いときの Mold の置き場所。新規プロジェクトでも Assets の直下に置けるよう、短く固有の名前にしている。</summary>
        public const string DefaultPrefabRoot = "Assets/DIecastMolds";
        /// <summary>設定が無いときの、シーンごとのカタログの置き場所。</summary>
        public const string DefaultGeneratedRoot = "Assets/SPELs-DIecast/Generated";
        public const string FilePath = "ProjectSettings/SPELs-DIecast.json";

        const string PrefabRootKey = "prefabRoot";
        const string GeneratedRootKey = "generatedRoot";
        const string AiEnabledKey = "ai.enabled";
        const string AiExportOnBakeKey = "ai.exportOnBake";
        const string AiOutputRootKey = "ai.outputRoot";
        const string AiContextFileKey = "ai.contextFile";
        const string ScriptFolderKey = "scripts.folder";
        const string ScriptNamespaceKey = "scripts.namespace";
        internal const string DefaultScriptFolder = "Assets/DIecastScripts";

        // 読んで検査した結果。取り込みごとに読まれるので、作り直すのはファイルの更新日時が変わったときだけにする。
        sealed class Values
        {
            internal string PrefabRoot = DefaultPrefabRoot;
            internal string GeneratedRoot = DefaultGeneratedRoot;
            internal bool AiEnabled;
            internal bool AiExportOnBake;
            internal string AiOutputRoot;
            internal string AiContextFile = string.Empty;
            internal string ScriptFolder = DefaultScriptFolder;
            internal string ScriptNamespace = string.Empty;
        }

        static Values cached;
        static DateTime cachedStamp;

        /// <summary>検証済みの Mold を置くフォルダ（Assets 起点、末尾の / なし）。ファイルの更新を検出して読み直す。</summary>
        public static string PrefabRoot => Current.PrefabRoot;

        /// <summary>検証済みの、シーンごとのカタログを置くフォルダ（Assets 起点、末尾の / なし）。</summary>
        public static string GeneratedRoot => Current.GeneratedRoot;

        /// <summary>AI 向けの出力を使うか。false の間は、ファイルも事前生成の処理も増えない。</summary>
        internal static bool AiEnabled => Current.AiEnabled;

        /// <summary>事前生成のたびに AI 向けの出力も更新するか。<see cref="AiEnabled"/> が false の間は、値を覚えているだけで効かない。</summary>
        internal static bool AiExportOnBake => Current.AiExportOnBake;

        /// <summary>AI 向けの出力の置き場所（プロジェクトのルート起点）。指定が無ければ、カタログの隣の ai フォルダ。</summary>
        internal static string AiOutputRoot => Current.AiOutputRoot ?? Current.GeneratedRoot + "/ai";

        /// <summary>生成するスクリプトの置き場所。"{name}" は Prefab の名前に置き換える。</summary>
        internal static string ScriptFolder => Current.ScriptFolder;

        /// <summary>生成するスクリプトの名前空間。空なら付けない。"{name}" は Prefab の名前に置き換える。</summary>
        internal static string ScriptNamespace => Current.ScriptNamespace;

        internal static void SaveScripts(string folder, string scriptNamespace) => Edit(document =>
        {
            string trimmedFolder = string.IsNullOrWhiteSpace(folder) ? DefaultScriptFolder : folder.Trim().Replace('\\', '/').TrimEnd('/');
            SetOrReset(document, ScriptFolderKey, trimmedFolder, DefaultScriptFolder);
            SetOrReset(document, ScriptNamespaceKey, scriptNamespace?.Trim() ?? string.Empty, string.Empty);
        });

        /// <summary>Mold の一覧を書き込む指示ファイル（プロジェクトのルート起点）。空なら書かない。</summary>
        internal static string AiContextFile => Current.AiContextFile;

        internal static void SaveAiContextFile(string raw)
        {
            string path = string.Empty;
            if (!string.IsNullOrWhiteSpace(raw) && !TryNormalizeContextFile(raw, out path))
                throw new ArgumentException(ContextFileError, nameof(raw));
            Edit(document => SetOrReset(document, AiContextFileKey, path, string.Empty));
        }

        const string ContextFileError = "Specify a text file inside the project, relative to its root (for example: AGENTS.md). Files in folders managed by Unity or git cannot be used.";

        // ".codex/AGENTS.md" のような場所もあるので、点で始まる名前は .git だけを断る。
        static bool TryNormalizeContextFile(string raw, out string normalized)
        {
            normalized = (raw ?? string.Empty).Trim().Replace('\\', '/');
            string[] segments = normalized.Split('/');
            string[] reserved = { "Library", "Temp", "Obj", "Logs", "UserSettings", "ProjectSettings", "Packages", ".git" };
            return !Path.IsPathRooted(normalized) && normalized.IndexOfAny(new[] { ':', '*', '?', '"', '<', '>', '|' }) < 0
                && Array.TrueForAll(segments, segment => segment.Length != 0 && segment != "." && segment != "..")
                && !Array.Exists(reserved, name => string.Equals(name, segments[0], StringComparison.OrdinalIgnoreCase));
        }

        static Values Current
        {
            get
            {
                // AssetPostprocessor が取り込みごとに呼ぶので、毎回は読まず更新日時だけを見る。
                DateTime stamp = File.GetLastWriteTimeUtc(FullPath(FilePath));
                if (cached == null || stamp != cachedStamp)
                {
                    cachedStamp = stamp;
                    cached = Load();
                }
                return cached;
            }
        }

        // File の入出力は、現在のディレクトリ（別の拡張が変えうる）ではなく、プロジェクトのルートからの絶対パスで行う。
        internal static string FullPath(string projectPath)
            => Path.GetFullPath(Path.Combine(Directory.GetParent(Application.dataPath).FullName, projectPath));

        /// <summary>Mold のフォルダとして正しいか。今の生成先と重なる場所は断る。</summary>
        internal static bool TryNormalize(string raw, out string normalized, out string error)
            => TryNormalizePrefabRoot(raw, GeneratedRoot, out normalized, out error);

        internal static bool TryNormalizePrefabRoot(string raw, string generatedRoot, out string normalized, out string error)
        {
            if (!ProjectFolder.TryNormalize(raw, DefaultPrefabRoot, out normalized, out error)) return false;
            if (!IsInsideGenerated(normalized, generatedRoot, out error)) return true;
            normalized = null;
            return false;
        }

        static bool IsInsideGenerated(string prefabRoot, string generatedRoot, out string error)
        {
            bool isInside = ProjectFolder.IsInside(prefabRoot, generatedRoot);
            error = isInside ? SpelsMessage.Format(85, "The Mold folder cannot be inside the generated folder (" + generatedRoot + ").") : null;
            return isInside;
        }

        /// <summary>生成先として正しいか。Mold のフォルダとは、どちらが外側でも重ならないようにする。</summary>
        internal static bool TryNormalizeGeneratedRoot(string raw, string prefabRoot, out string normalized, out string error)
        {
            if (!ProjectFolder.TryNormalize(raw, DefaultGeneratedRoot, out normalized, out error)) return false;
            error = ProjectFolder.DiagnoseGenerated(normalized);
            if (error == null && ProjectFolder.Overlaps(normalized, prefabRoot))
                error = SpelsMessage.Format(99, "The generated folder and the Mold folder (" + prefabRoot + ") cannot contain each other.");
            if (error == null) return true;
            normalized = null;
            return false;
        }

        /// <summary>Assets 起点のフォルダを、無ければ親から順に作り、作ったものを親から順に返す。作る前の確認は呼び出し側（ダイアログ）で行う。</summary>
        internal static List<string> EnsureFolder(string path)
        {
            var created = new List<string>();
            string[] segments = path.Split('/');
            string parent = segments[0];
            for (int index = 1; index < segments.Length; index++)
            {
                string current = parent + "/" + segments[index];
                if (!AssetDatabase.IsValidFolder(current))
                {
                    AssetDatabase.CreateFolder(parent, segments[index]);
                    created.Add(current);
                }
                parent = current;
            }
            return created;
        }

        /// <summary>Mold のフォルダを保存する。既定値と同じ指定なら、その項目を消す。他の設定は変えない。</summary>
        public static void SavePrefabRoot(string raw)
        {
            if (!TryNormalize(raw, out string root, out string error)) throw new ArgumentException(error, nameof(raw));
            Edit(document => SetOrReset(document, PrefabRootKey, root, DefaultPrefabRoot));
        }

        /// <summary>
        /// 生成先を保存し、今のカタログをそこへ動かす。カタログの GUID は変わらないので、シーンの参照は切れない。
        /// 動かせないカタログが1つでもあれば、設定もカタログも変えない。
        /// </summary>
        public static void SaveGeneratedRoot(string raw) => SaveFolders(PrefabRoot, raw);

        /// <summary>2つのフォルダを一度に変える。片方ずつだと、入れ替えるときに途中で必ず重なって断られる組み合わせがあるため。</summary>
        internal static void SaveFolders(string rawPrefabRoot, string rawGeneratedRoot)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException(SpelsMessage.Format(78, "Run this in Edit Mode."));
            bool isGeneratedKept = Unchanged(rawGeneratedRoot, GeneratedRoot);
            string generatedRoot = GeneratedRoot;
            // 生成先を変えないときは、今の組み合わせを検査し直さない。以前の版で許していた重なり方のまま、Mold の側だけを直せるようにする。
            if (!TryNormalizePrefabRoot(rawPrefabRoot, isGeneratedKept ? generatedRoot : string.Empty, out string prefabRoot, out string error)
                || (!isGeneratedKept && !TryNormalizeGeneratedRoot(rawGeneratedRoot, prefabRoot, out generatedRoot, out error)))
                throw new ArgumentException(error);

            string[] catalogs = isGeneratedKept ? Array.Empty<string>() : Array.FindAll(GeneratedCatalogs.FindAll(), path => ProjectFolder.IsInside(path, GeneratedRoot));
            GeneratedCatalogs.MoveTo(generatedRoot, catalogs, () => Edit(document =>
            {
                SetOrReset(document, PrefabRootKey, prefabRoot, DefaultPrefabRoot);
                SetOrReset(document, GeneratedRootKey, generatedRoot, DefaultGeneratedRoot);
            }));
        }

        static bool Unchanged(string raw, string current)
            => ProjectFolder.TryNormalize(raw, current, out string normalized, out string _) && normalized == current;

        internal static void SaveAi(bool isEnabled, bool exportOnBake, string rawOutputRoot)
        {
            string outputRoot = null;
            if (!string.IsNullOrWhiteSpace(rawOutputRoot) && !ProjectFolder.TryNormalizeOutput(rawOutputRoot, out outputRoot, out string error))
                throw new ArgumentException(error, nameof(rawOutputRoot));
            Edit(document =>
            {
                SetOrReset(document, AiEnabledKey, isEnabled, false);
                SetOrReset(document, AiExportOnBakeKey, exportOnBake, false);
                SetOrReset(document, AiOutputRootKey, outputRoot, null);
            });
        }

        static void SetOrReset<T>(SettingsDocument document, string name, T value, T defaultValue)
        {
            if (EqualityComparer<T>.Default.Equals(value, defaultValue)) document.Reset(name);
            else document.Set(name, value);
        }

        // 保存は必ず、今のファイルを読んで必要なキーだけを変える。丸ごと書くと、他の設定と、このパッケージが知らないキーが消える。
        static void Edit(Action<SettingsDocument> edit)
        {
            string fullPath = FullPath(FilePath);
            SettingsDocument document;
            try
            {
                document = File.Exists(fullPath) ? SettingsDocument.Parse(File.ReadAllText(fullPath)) : SettingsDocument.Empty();
                edit(document);
            }
            catch (FormatException exception)
            {
                // 読めないファイルに書くと、残っている内容を消してしまう。直すか消すかは利用者が決める。
                throw new InvalidOperationException(SpelsMessage.Format(106, FilePath + " cannot be read, so it was not overwritten. Fix or delete the file, then save again: " + exception.Message), exception);
            }
            if (!document.IsEmpty) AtomicTextFile.Write(fullPath, document.ToText());
            else if (File.Exists(fullPath)) File.Delete(fullPath);
            cached = null;
        }

        static Values Load()
        {
            var values = new Values();
            string fullPath = FullPath(FilePath);
            if (!File.Exists(fullPath)) return values;
            SettingsDocument document;
            try
            {
                document = SettingsDocument.Parse(File.ReadAllText(fullPath));
            }
            catch (Exception exception)
            {
                Debug.LogError(SpelsMessage.Format(86, FilePath + " cannot be read, so the default " + DefaultPrefabRoot + " is used: " + exception.Message));
                return values;
            }
            values.GeneratedRoot = ReadGeneratedRoot(document);
            values.PrefabRoot = ReadPrefabRoot(document, ref values.GeneratedRoot);
            values.AiEnabled = Read(document, AiEnabledKey, false);
            values.AiExportOnBake = Read(document, AiExportOnBakeKey, false);
            string contextFile = Read<string>(document, AiContextFileKey, null);
            if (!string.IsNullOrWhiteSpace(contextFile))
            {
                if (TryNormalizeContextFile(contextFile, out string normalizedContextFile)) values.AiContextFile = normalizedContextFile;
                else LogInvalid(AiContextFileKey, "no context file", ContextFileError);
            }
            values.ScriptFolder = Read(document, ScriptFolderKey, DefaultScriptFolder);
            values.ScriptNamespace = Read(document, ScriptNamespaceKey, string.Empty);
            string output = Read<string>(document, AiOutputRootKey, null);
            if (!string.IsNullOrWhiteSpace(output) && !ProjectFolder.TryNormalizeOutput(output, out values.AiOutputRoot, out string error))
                LogInvalid(AiOutputRootKey, "the ai folder next to the catalogs", error);
            return values;
        }

        static string ReadGeneratedRoot(SettingsDocument document)
        {
            string raw = Read<string>(document, GeneratedRootKey, null);
            if (string.IsNullOrWhiteSpace(raw)) return DefaultGeneratedRoot;
            if (ProjectFolder.TryNormalize(raw, DefaultGeneratedRoot, out string root, out string error)) error = ProjectFolder.DiagnoseGenerated(root);
            if (error == null) return root;
            LogInvalid(GeneratedRootKey, DefaultGeneratedRoot, error);
            return DefaultGeneratedRoot;
        }

        static string ReadPrefabRoot(SettingsDocument document, ref string generatedRoot)
        {
            string raw = Read<string>(document, PrefabRootKey, null);
            string root = DefaultPrefabRoot;
            string error = null;
            if (!string.IsNullOrWhiteSpace(raw) && !TryNormalizePrefabRoot(raw, generatedRoot, out root, out error))
            {
                Debug.LogError(SpelsMessage.Format(87, FilePath + ": prefabRoot is invalid, so the default " + DefaultPrefabRoot + " is used: " + error));
                root = DefaultPrefabRoot;
            }
            // 既定の生成先が Mold のフォルダの中にある組み合わせは、以前の版が許していたので、そのまま動かす。
            // 生成先を自分で指定したときだけ、重なりを断る。
            if (generatedRoot != DefaultGeneratedRoot && ProjectFolder.Overlaps(generatedRoot, root))
            {
                LogInvalid(GeneratedRootKey, DefaultGeneratedRoot, SpelsMessage.Format(99, "The generated folder and the Mold folder (" + root + ") cannot contain each other."));
                generatedRoot = DefaultGeneratedRoot;
            }
            return root;
        }

        static T Read<T>(SettingsDocument document, string name, T defaultValue)
        {
            try
            {
                return document.TryGet(name, out T value) ? value : defaultValue;
            }
            catch (FormatException exception)
            {
                LogInvalid(name, "the default", exception.Message);
                return defaultValue;
            }
        }

        static void LogInvalid(string name, string fallback, string reason)
            => Debug.LogError(SpelsMessage.Format(107, FilePath + ": " + name + " is invalid, so " + fallback + " is used: " + reason));
    }
}
