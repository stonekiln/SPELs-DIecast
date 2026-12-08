using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DIecast.Editor.InputSystem
{
    /// <summary>.inputactions の選択から生成を実行する。すでに生成物がある資産は、資産の再インポートで作り直す。</summary>
    public static class InputEventGeneratorMenu
    {
        const string Suffix = "InputEvents.cs";

        [MenuItem("Assets/SPELs-DIecast/Generate Input Events", validate = true)]
        static bool CanGenerate() => Selection.activeObject is InputActionAsset;

        [MenuItem("Assets/SPELs-DIecast/Generate Input Events")]
        static void Generate()
        {
            var asset = (InputActionAsset)Selection.activeObject;
            Generate(AssetDatabase.GetAssetPath(asset), reportToConsole: true);
        }

        internal static string OutputPath(string assetPath)
            => Path.Combine(Path.GetDirectoryName(assetPath) ?? string.Empty, InputEventGenerator.Identifier(Path.GetFileNameWithoutExtension(assetPath)) + Suffix).Replace('\\', '/');

        internal static void Generate(string assetPath, bool reportToConsole)
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(assetPath);
            if (!asset) return;
            string baseName = InputEventGenerator.Identifier(Path.GetFileNameWithoutExtension(assetPath));
            InputEventGenerator.Result result = InputEventGenerator.Build(asset, baseName, EditorSettings.projectGenerationRootNamespace);
            string outputPath = OutputPath(assetPath);
            // 同じ内容なら書かない。書くと再コンパイルが走るので、再インポートのたびに繰り返さないようにする。
            bool unchanged = File.Exists(outputPath) && File.ReadAllText(outputPath) == result.Source;
            if (!unchanged)
            {
                File.WriteAllText(outputPath, result.Source);
                AssetDatabase.ImportAsset(outputPath);
            }
            foreach (string warning in result.Warnings) Debug.LogWarning("[SPELs-DIecast] " + assetPath + " " + warning);
            if (reportToConsole) Debug.Log("[SPELs-DIecast] " + outputPath + " に " + result.EventTypes.Count + " 個のイベントを" + (unchanged ? "確認しました（変更なし）。" : "書き出しました。"));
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
                if (File.Exists(InputEventGeneratorMenu.OutputPath(path))) InputEventGeneratorMenu.Generate(path, reportToConsole: false);
            }
        }
    }
}
