using System.IO;
using DIecast.Editor;
using DIecast.Prefabs.Molds;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using VContainer.Unity;

namespace Layer1Perf
{
    public static class LadderBuild
    {
        const string Generated = "Assets/Perf/Generated";

        public static void Build()
        {
            string stage = Layer1Run.Arg("stage", "P0");
            bool mold = stage is "P3" or "P4";
            string moldDirectory = MoldSettings.PrefabRoot + "/Layer1";
            Directory.CreateDirectory(Generated);
            // Baker は Player アセンブリの全 [Mold] を検査するので、P0〜P2 でも Mold の Prefab は作る（シーンから参照しないので Player には入らない）。
            Directory.CreateDirectory(moldDirectory);
            AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var ladder = new GameObject("Layer 1 Ladder").AddComponent<LadderRunner>();
            GameObject one = Make(Generated + "/Plain1.prefab", 1, false);
            GameObject many = Make(Generated + "/Plain32.prefab", 32, false);
            LadderSpawner spawner = null;
            LifetimeScope parent = null;
            if (stage == "P2") parent = new GameObject("VContainer Root").AddComponent<LifetimeScope>();
            Make(moldDirectory + "/Parts1.prefab", 1, true);
            Make(moldDirectory + "/Parts32.prefab", 32, true);
            if (mold) spawner = new GameObject("Mold Spawn").AddComponent<LadderSpawner>();
            ladder.Configure(one, many, spawner, parent);
            string scenePath = Generated + "/Layer1.unity";
            if (!EditorSceneManager.SaveScene(scene, scenePath)) throw new BuildFailedException("Could not save the Ladder scene.");
            // Baker はビルドする全シーンにカタログの整合を求める（Spawner の無い P0〜P2 のシーンも空のカタログが要る）。
            MoldAuthoring.RebuildOpenScenes();
            Layer1PlayerBuild.Run(scenePath);
        }

        static GameObject Make(string path, int parts, bool mold)
        {
            var instance = new GameObject("LadderInstance");
            try
            {
                for (int i = 0; i < parts; i++) instance.AddComponent<LadderPart>().SetPrimary(i == 0);
                if (mold)
                {
                    var metadata = new SerializedObject(instance.AddComponent<MoldMetadata>());
                    // TODO(verify): Verify the two generated Mold assets with the 1.1.1 Baker and IL2CPP stripping.
                    var scopeType = metadata.FindProperty("scopeTypeName");
                    if (scopeType == null) throw new BuildFailedException("MoldMetadata scopeTypeName is missing.");
                    scopeType.stringValue = typeof(LadderMoldScope).AssemblyQualifiedName;
                    metadata.ApplyModifiedPropertiesWithoutUndo();
                }
                else instance.SetActive(false);
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, path);
                if (!prefab) throw new BuildFailedException("Could not create " + path);
                return prefab;
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); }
        }
    }
}
