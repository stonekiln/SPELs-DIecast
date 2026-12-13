using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using DIecast.Scopes.Messages;

namespace DIecast.Editor
{
    /// <summary>
    /// プロジェクトごとに変わる設定。ProjectSettings に JSON で置き、チームで共有する。
    /// 変えられるのは Mold を置くフォルダだけにして、生成物の置き場所は固定のまま設定の数を増やさない。
    /// </summary>
    public static class MoldSettings
    {
        /// <summary>設定ファイルが無いときの Mold の置き場所。新規プロジェクトでも Assets の直下に置けるよう、短く固有の名前にしている。</summary>
        public const string DefaultPrefabRoot = "Assets/DIecastMolds";
        public const string FilePath = "ProjectSettings/SPELs-DIecast.json";

        [Serializable]
        sealed class Data
        {
            public string prefabRoot = DefaultPrefabRoot;
        }

        // File の入出力は、現在のディレクトリ（別の拡張が変えうる）ではなく、プロジェクトのルートからの絶対パスで行う。
        static string FullFilePath => Path.GetFullPath(Path.Combine(Directory.GetParent(Application.dataPath).FullName, FilePath));

        static string cachedPrefabRoot;
        static DateTime cachedStamp;

        /// <summary>検証済みの Mold を置くフォルダ（Assets 起点、末尾の / なし）。ファイルの更新を検出して読み直す。</summary>
        public static string PrefabRoot
        {
            get
            {
                // AssetPostprocessor が取り込みごとに呼ぶので、毎回は読まず更新日時だけを見る。
                DateTime stamp = File.GetLastWriteTimeUtc(FullFilePath);
                if (cachedPrefabRoot == null || stamp != cachedStamp)
                {
                    cachedStamp = stamp;
                    cachedPrefabRoot = Load();
                }
                return cachedPrefabRoot;
            }
        }

        internal static bool TryNormalize(string raw, out string normalized, out string error)
        {
            normalized = null;
            string path = (raw ?? string.Empty).Trim().Replace('\\', '/').TrimEnd('/');
            string[] segments = path.Split('/');
            if (segments.Length < 2 || segments[0] != "Assets")
            {
                error = SpelsMessage.Format(83, "Specify a folder under Assets (for example: " + DefaultPrefabRoot + ").");
                return false;
            }
            foreach (string segment in segments)
            {
                if (segment.Length == 0 || segment == "." || segment == "..")
                {
                    error = SpelsMessage.Format(84, "The path cannot contain empty separators, \".\" or \"..\".");
                    return false;
                }
            }
            if (path == MoldBaker.GeneratedRoot || path.StartsWith(MoldBaker.GeneratedRoot + "/", StringComparison.Ordinal))
            {
                error = SpelsMessage.Format(85, "The Mold folder cannot be inside the generated folder (" + MoldBaker.GeneratedRoot + ").");
                return false;
            }
            normalized = path;
            error = null;
            return true;
        }

        /// <summary>Assets 起点のフォルダを、無ければ親から順に作る。作る前の確認は呼び出し側（ダイアログ）で行う。</summary>
        internal static void EnsureFolder(string path)
        {
            string[] segments = path.Split('/');
            string parent = segments[0];
            for (int index = 1; index < segments.Length; index++)
            {
                string current = parent + "/" + segments[index];
                if (!AssetDatabase.IsValidFolder(current)) AssetDatabase.CreateFolder(parent, segments[index]);
                parent = current;
            }
        }

        /// <summary>既定値と同じ指定ならファイルを消し、設定が無い状態に戻す。</summary>
        public static void SavePrefabRoot(string raw)
        {
            if (!TryNormalize(raw, out string root, out string error)) throw new ArgumentException(error, nameof(raw));
            if (root == DefaultPrefabRoot)
            {
                if (File.Exists(FullFilePath)) File.Delete(FullFilePath);
            }
            else
            {
                File.WriteAllText(FullFilePath, JsonUtility.ToJson(new Data { prefabRoot = root }, true) + "\n");
            }
            cachedPrefabRoot = null;
        }

        static string Load()
        {
            if (!File.Exists(FullFilePath)) return DefaultPrefabRoot;
            Data data;
            try
            {
                data = JsonUtility.FromJson<Data>(File.ReadAllText(FullFilePath));
            }
            catch (Exception exception)
            {
                Debug.LogError(SpelsMessage.Format(86, FilePath + " cannot be read, so the default " + DefaultPrefabRoot + " is used: " + exception.Message));
                return DefaultPrefabRoot;
            }
            if (data == null || string.IsNullOrWhiteSpace(data.prefabRoot)) return DefaultPrefabRoot;
            if (TryNormalize(data.prefabRoot, out string root, out string error)) return root;
            Debug.LogError(SpelsMessage.Format(87, FilePath + ": prefabRoot is invalid, so the default " + DefaultPrefabRoot + " is used: " + error));
            return DefaultPrefabRoot;
        }
    }
}
