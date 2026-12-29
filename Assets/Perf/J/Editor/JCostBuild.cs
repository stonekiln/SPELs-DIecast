using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using DIecast.Editor;

namespace Layer1Perf.J
{
    public static class JCostBuild
    {
        const string ScenePath = "Assets/Perf/Generated/J.unity";

        public static void Build()
        {
            System.IO.Directory.CreateDirectory("Assets/Perf/Generated");
            AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("J Cost").AddComponent<JCostRunner>();
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new BuildFailedException("Could not save the J scene.");
            MoldAuthoring.RebuildOpenScenes();
            Layer1PlayerBuild.Run(ScenePath);
        }
    }
}
