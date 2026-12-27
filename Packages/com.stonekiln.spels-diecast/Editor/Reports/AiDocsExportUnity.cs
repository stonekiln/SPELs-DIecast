using System;
using System.IO;
using DIecast.Editor.Settings;
using DIecast.Prefabs.Molds;
using UnityEditor;

namespace DIecast.Editor.Reports
{
    /// <summary>
    /// 同梱の文書と AI エージェント向けの雛形を、AI 向けの出力先へコピーする。
    /// パッケージの実体は Library の下にあり、フォルダ名が版で変わるので、利用側の指示から参照できる固定の場所を作る。
    /// </summary>
    internal static class AiDocsExport
    {
        internal const string FolderName = "docs";
        static readonly string[] Languages = { "ja", "en", "ai" };

        /// <summary>コピーして、変わったファイルの数を返す。出力先にある別のファイルには触らない。</summary>
        internal static int Export()
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(MoldMetadata).Assembly)
                ?? throw new InvalidOperationException("The SPELs-DIecast package folder was not found.");
            string source = Path.Combine(package.resolvedPath, "Documentation~");
            string root = MoldSettings.AiOutputRoot + "/" + FolderName;
            string fullRoot = MoldSettings.FullPath(root);
            int changed = 0;
            foreach (string language in Languages)
            {
                foreach (string file in Directory.GetFiles(Path.Combine(source, language)))
                {
                    string text = File.ReadAllText(file);
                    // 雛形の置き場所は、このプロジェクトの設定に置き換える。
                    if (language == "ai")
                    {
                        text = text.Replace("<docs>", root).Replace("<prefabRoot>", MoldSettings.PrefabRoot)
                            .Replace("<generatedRoot>", MoldSettings.GeneratedRoot).Replace("<aiOutputRoot>", MoldSettings.AiOutputRoot);
                    }
                    if (AtomicTextFile.Write(Path.Combine(fullRoot, language, Path.GetFileName(file)), text)) changed++;
                }
            }
            if (changed != 0 && ProjectFolder.IsInside(root, "Assets")) AssetDatabase.ImportAsset(root, ImportAssetOptions.ImportRecursive);
            return changed;
        }
    }
}
