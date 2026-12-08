using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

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

        internal static bool HasOutput(string assetPath) => File.Exists(OutputPath(assetPath, Suffix));

        internal static void Generate(string assetPath, bool reportToConsole)
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(assetPath);
            if (!asset) return;
            string baseName = BaseNameOf(assetPath);
            InputEventGenerator.Result result = InputEventGenerator.Build(asset, baseName, NamespaceFor(baseName));
            int written = 0;
            foreach (var file in result.Files)
            {
                string outputPath = OutputPath(assetPath, file.Key);
                // 同じ内容なら書かない。書くと再コンパイルが走るので、再インポートのたびに繰り返さないようにする。
                if (File.Exists(outputPath) && File.ReadAllText(outputPath) == file.Value) continue;
                File.WriteAllText(outputPath, file.Value);
                AssetDatabase.ImportAsset(outputPath);
                written++;
            }
            foreach (string warning in result.Warnings) Debug.LogWarning("[SPELs-DIecast] " + assetPath + " " + warning);
            if (reportToConsole) Debug.Log("[SPELs-DIecast] " + assetPath + " から " + result.EventTypes.Count + " 個のイベントを生成しました（書き込み " + written + " ファイル）。");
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
