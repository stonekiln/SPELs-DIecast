#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using DIecast.Editor.Inspectors;
using DIecast.Prefabs.Molds;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DIecast.Editor
{
    public class RootScopeSettingTests
    {
        [Test]
        public void PanelTurnsRootScopeOnAndOffWithoutChangingTheBakedFormat()
        {
            GameObject root = new("root scope setting");
            try
            {
                MoldMetadata metadata = root.AddComponent<MoldMetadata>();
                metadata.EditorBake(System.Array.Empty<MonoBehaviour>(), System.Array.Empty<FactoryBinding>());
                Assert.That(metadata.RootIsScope, Is.False, "既定は従来の形");
                MoldScopePanel panel = new(metadata);
                panel.ApplyRootIsScope(true);
                Assert.That(metadata.RootIsScope, Is.True);
                Assert.That(metadata.IsBaked, Is.True);
                panel.ApplyRootIsScope(false);
                Assert.That(metadata.RootIsScope, Is.False);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ConversionSavesOnlyTheMoldsThatDoNotUseTheRootYet()
        {
            const string folder = "Assets/__RootScopeSettingTest";
            AssetDatabase.CreateFolder("Assets", "__RootScopeSettingTest");
            GameObject source = new("converted mold");
            try
            {
                source.AddComponent<MoldMetadata>().EditorBake(System.Array.Empty<MonoBehaviour>(), System.Array.Empty<FactoryBinding>());
                string path = folder + "/Converted.prefab";
                PrefabUtility.SaveAsPrefabAsset(source, path);
                Assert.That(RootScopeConversion.Convert(new[] { path }), Is.EqualTo(new[] { path }));
                Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<MoldMetadata>().RootIsScope, Is.True);
                Assert.That(RootScopeConversion.Convert(new[] { path }), Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(source);
                AssetDatabase.DeleteAsset(folder);
                MoldBaker.WrittenPrefabs.Clear();
            }
        }
    }
}
