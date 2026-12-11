using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using VContainer.Unity;

namespace Layer1Perf
{
    public static class Layer1PlayerBuild
    {
        public static void Run(string scenePath)
        {
            string destination = Layer1Run.Arg("build");
            if (string.IsNullOrEmpty(destination)) throw new ArgumentException("Missing --layer1-build.");
            var previousBackend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone);
            var previousAssets = PlayerSettings.GetPreloadedAssets();
            var settings = previousAssets.OfType<VContainerSettings>().FirstOrDefault();
            bool created = !settings;
            bool previousDiagnostics = !created && settings.EnableDiagnostics;
            string temporaryAsset = AssetDatabase.GenerateUniqueAssetPath("Assets/Layer1VContainerSettings.asset");
            try
            {
                if (created)
                {
                    settings = ScriptableObject.CreateInstance<VContainerSettings>();
                    AssetDatabase.CreateAsset(settings, temporaryAsset);
                    PlayerSettings.SetPreloadedAssets(previousAssets.Append(settings).ToArray());
                }
                settings.EnableDiagnostics = Layer1Run.Arg("diag") == "on";
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.IL2CPP);
                var options = new BuildPlayerOptions
                {
                    scenes = new[] { scenePath },
                    target = BuildTarget.StandaloneWindows64,
                    locationPathName = destination,
                    options = Layer1Run.Arg("mode") == "player-dev" ? BuildOptions.Development : BuildOptions.None,
                };
                if (BuildPipeline.BuildPlayer(options).summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException("Layer 1 Player build failed.");
            }
            finally
            {
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, previousBackend);
                PlayerSettings.SetPreloadedAssets(previousAssets);
                if (created) AssetDatabase.DeleteAsset(temporaryAsset);
                else
                {
                    settings.EnableDiagnostics = previousDiagnostics;
                    EditorUtility.SetDirty(settings);
                    AssetDatabase.SaveAssets();
                }
            }
        }
    }
}
