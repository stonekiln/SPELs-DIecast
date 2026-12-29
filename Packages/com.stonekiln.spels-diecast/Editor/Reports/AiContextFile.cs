#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を、中身として使う。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DIecast.Editor.Settings;
using DIecast.Prefabs.Molds;
using UnityEditor;
using UnityEngine;

namespace DIecast.Editor.Reports
{
    internal enum AiContextResult
    {
        NotConfigured,
        /// <summary>ファイルに目印が無いので、何も書いていない。</summary>
        MarkerMissing,
        Unchanged,
        Written
    }

    /// <summary>
    /// AI エージェント向けの指示ファイル（AGENTS.md など）の、目印で囲んだ区間だけを、このプロジェクトの Mold の一覧に書き換える。
    /// 区間の外は利用者の文章なので触らない。目印が無いファイルや、無いファイルには書かない。
    /// </summary>
    internal static class AiContextFile
    {
        internal const string Begin = "<!-- spels:begin -->";
        internal const string End = "<!-- spels:end -->";
        internal const int MaxLines = 200;

        internal static AiContextResult Update()
        {
            string path = MoldSettings.AiContextFile;
            if (string.IsNullOrEmpty(path)) return AiContextResult.NotConfigured;
            string fullPath = MoldSettings.FullPath(path);
            if (!File.Exists(fullPath))
            {
                LogMissing(path);
                return AiContextResult.MarkerMissing;
            }
            byte[] bytes = File.ReadAllBytes(fullPath);
            bool hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            string text = File.ReadAllText(fullPath);
            string replaced = Replace(text, Lines());
            if (replaced == null)
            {
                LogMissing(path);
                return AiContextResult.MarkerMissing;
            }
            if (replaced == text) return AiContextResult.Unchanged;
            // BOM のあるファイルは、BOM を保つ。
            AtomicTextFile.Write(fullPath, hasBom ? "\uFEFF" + replaced : replaced);
            if (path.StartsWith("Assets/", StringComparison.Ordinal)) AssetDatabase.ImportAsset(path);
            return AiContextResult.Written;
        }

        static void LogMissing(string path)
            => Debug.LogWarning("[SPELs-DIecast] The context file was not changed. Add these two lines to " + path
                + " where the list of Molds should go:\n" + Begin + "\n" + End);

        /// <summary>目印の間を差し替えた内容。目印の組が1つでなければ null。改行の形はファイルに合わせる。</summary>
        internal static string Replace(string text, IReadOnlyList<string> lines)
        {
            int begin = text.IndexOf(Begin, StringComparison.Ordinal);
            int end = begin < 0 ? -1 : text.IndexOf(End, begin + Begin.Length, StringComparison.Ordinal);
            if (end < 0 || text.IndexOf(Begin, begin + Begin.Length, StringComparison.Ordinal) >= 0) return null;
            string newline = text.Contains("\r\n") ? "\r\n" : "\n";
            return text.Substring(0, begin + Begin.Length) + newline + string.Join(newline, lines) + newline + text.Substring(end);
        }

        // 日時は入れない（内容が変わらないのに、差分が出るため）。
        internal static List<string> Lines()
        {
            List<string> molds = new();
            foreach (KeyValuePair<string, string> mold in MoldBaker.Index().OrderBy(item => item.Key, StringComparer.Ordinal))
                molds.Add(Row(mold.Key, mold.Value));
            List<string> head = new()
            {
                "## SPELs-DIecast Molds",
                "",
                "- Mold folder: `" + MoldSettings.PrefabRoot + "` (a Mold path is written relative to it, without `.prefab`)",
                "- Generated catalogs: `" + MoldSettings.GeneratedRoot + "` (do not edit)",
                "- Check without opening the Editor: `Unity -batchmode -nographics -projectPath . -executeMethod DIecast.Editor.MoldBatch.Validate -spelsReport Logs/spels.json`",
                "- Create or change Molds with `DIecast.Editor.MoldAuthoring`, not by editing Prefab YAML.",
                ""
            };
            // 目印の2行を含めて上限に収める。超える場合は、一覧の代わりに機械向けの出力を案内する。
            int limit = MaxLines - head.Count - 4;
            if (molds.Count > limit)
            {
                head.Add(molds.Count + " Molds. The list is in `" + MoldSettings.AiOutputRoot + "/index.json` (SPELs-DIecast > Export AI description).");
                return head;
            }
            if (molds.Count == 0)
            {
                head.Add("There is no Mold yet.");
                return head;
            }
            head.Add("| Mold | Scope type | Arguments |");
            head.Add("|---|---|---|");
            head.AddRange(molds);
            return head;
        }

        static string Row(string logicalPath, string assetPath)
        {
            MoldMetadata metadata = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath).GetComponent<MoldMetadata>();
            Type scopeType = metadata ? metadata.ScopeType : null;
            string arguments;
            try
            {
                Type[] declaration = MoldArgumentBaker.ReadDeclaration(metadata, assetPath);
                arguments = declaration == null || declaration.Length == 0 ? "-" : string.Join(", ", declaration.Select(MoldDescriber.ReadableName));
            }
            catch (Exception) { arguments = "(invalid)"; }
            return "| " + Cell(logicalPath) + " | " + (scopeType == null ? "(not set)" : Cell(MoldDescriber.ReadableName(scopeType))) + " | " + Cell(arguments) + " |";
        }

        static string Cell(string value) => value.Replace("|", "\\|");
    }
}
