using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using DIecast.Scopes.Messages;

namespace DIecast.Editor.InputSystem
{
    /// <summary>.inputactions の選択から生成を実行する。すでに生成物がある資産は、資産の再インポートで作り直す。</summary>
    public static class InputEventGeneratorMenu
    {
        const string Suffix = "InputEvents.cs"; // 生成物があるかの目印にするファイル

        [MenuItem("Assets/SPELs-DIecast/Generate Input Events", validate = true)]
        static bool CanGenerate() => Selection.activeObject is InputActionAsset;

        [MenuItem("Assets/SPELs-DIecast/Generate Input Events")]
        static void Generate()
        {
            var asset = (InputActionAsset)Selection.activeObject;
            Generate(AssetDatabase.GetAssetPath(asset), reportToConsole: true);
        }

        // 生成物の名前空間は、資産ごとに分ける（別の資産に同名の Map・Action があっても、イベントの型名がぶつからないように）。
        static string NamespaceFor(string baseName)
        {
            string root = EditorSettings.projectGenerationRootNamespace;
            return string.IsNullOrEmpty(root) ? baseName + "Input" : root + "." + baseName + "Input";
        }

        static string BaseNameOf(string assetPath) => InputEventGenerator.Identifier(Path.GetFileNameWithoutExtension(assetPath));

        internal static string OutputPath(string assetPath, string fileSuffix)
            => Path.Combine(Path.GetDirectoryName(assetPath) ?? string.Empty, BaseNameOf(assetPath) + fileSuffix).Replace('\\', '/');

        // File の入出力は、現在のディレクトリではなく、プロジェクトのルートからの絶対パスで行う（AssetDatabase に渡すパスは Assets 起点のまま）。
        static string FullPath(string assetPath)
            => Path.GetFullPath(Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath));

        // 生成器が書いたファイルかを、先頭の印で確かめる。利用者が自分で書いた同名のファイルは、生成物として扱わない。
        internal static bool IsGeneratedFile(string assetPath)
        {
            string fullPath = FullPath(assetPath);
            if (!File.Exists(fullPath)) return false;
            using var reader = new StreamReader(fullPath);
            for (int line = 0; line < 8; line++)
            {
                string text = reader.ReadLine();
                if (text == null) break;
                if (text.StartsWith(InputEventGenerator.GeneratedMarker, System.StringComparison.Ordinal)
                    || text.StartsWith(InputEventGenerator.LegacyGeneratedMarker, System.StringComparison.Ordinal)) return true;
            }
            return false;
        }

        // 自動で作り直すのは、生成器が書いた目印のファイルがあるときだけ。
        internal static bool HasOutput(string assetPath) => IsGeneratedFile(OutputPath(assetPath, Suffix));

        internal static void Generate(string assetPath, bool reportToConsole)
        {
            // 出力は .inputactions の隣に書く。Packages の中（読み取り専用の資産）には書かない。
            if (!assetPath.StartsWith("Assets/", System.StringComparison.Ordinal))
            {
                Debug.LogWarning(SpelsMessage.Format(96, "[SPELs-DIecast] " + assetPath + " is outside Assets, so no events are generated. Copy it under Assets first."));
                return;
            }
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(assetPath);
            if (!asset) return;
            string baseName = BaseNameOf(assetPath);
            InputEventGenerator.Result result = InputEventGenerator.Build(asset, baseName, NamespaceFor(baseName));
            // 1つでも利用者のファイルと衝突するなら、何も書かない（一部だけ書くと、型が足りずコンパイルできない）。
            foreach (var file in result.Files)
            {
                string occupied = OutputPath(assetPath, file.Key);
                if (File.Exists(FullPath(occupied)) && !IsGeneratedFile(occupied))
                {
                    Debug.LogWarning(SpelsMessage.Format(97, "[SPELs-DIecast] " + occupied + " was not written by the generator, so it is not overwritten. Rename it, or delete it and generate again."));
                    return;
                }
            }
            int written = 0;
            foreach (var file in result.Files)
            {
                string outputPath = OutputPath(assetPath, file.Key);
                string fullPath = FullPath(outputPath);
                // 同じ内容なら書かない。書くと再コンパイルが走るので、再インポートのたびに繰り返さないようにする。
                if (File.Exists(fullPath) && File.ReadAllText(fullPath) == file.Value) continue;
                File.WriteAllText(fullPath, file.Value);
                AssetDatabase.ImportAsset(outputPath);
                written++;
            }
            foreach (string warning in result.Warnings) Debug.LogWarning("[SPELs-DIecast] " + assetPath + " " + warning);
            // 自動の再生成でも、書き込んだことは Console に残す（資産の再インポートだけで、コードが静かに変わらないようにする）。
            if (reportToConsole || written > 0)
                Debug.Log("[SPELs-DIecast] " + assetPath + ": generated " + result.EventTypes.Count + " event(s) (" + written + " file(s) written).");
        }
    }

    /// <summary>生成物がすでにある .inputactions が変更されたら、自動で作り直す。</summary>
    sealed class InputEventGeneratorPostprocessor : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (string path in imported)
            {
                if (!path.EndsWith(".inputactions", System.StringComparison.OrdinalIgnoreCase)) continue;
                if (InputEventGeneratorMenu.HasOutput(path)) InputEventGeneratorMenu.Generate(path, reportToConsole: false);
            }
        }
    }
}
