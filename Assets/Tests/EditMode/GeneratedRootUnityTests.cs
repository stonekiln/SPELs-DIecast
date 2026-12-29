#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using System;
using System.IO;
using DIecast.Editor.Settings;
using DIecast.Prefabs.Catalogs;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DIecast.Editor
{
    // 設定ファイルと AssetDatabase を実際に使う。このプロジェクトの設定を書き換えるので、必ず元へ戻す。
    public sealed class GeneratedRootUnityTests
    {
        const string Target = "Assets/SpelsGeneratedRootTest/Moved";
        string settingsPath;
        string originalSettings;
        string catalogPath;
        string catalogGuid;

        [SetUp]
        public void CreateCatalog()
        {
            settingsPath = MoldSettings.FullPath(MoldSettings.FilePath);
            originalSettings = File.Exists(settingsPath) ? File.ReadAllText(settingsPath) : null;
            // 名前がシーンの GUID の形なら、対象のシーンは無くてよい（移動は名前と型だけを見る）。
            catalogPath = MoldSettings.GeneratedRoot + "/Catalog_" + Guid.NewGuid().ToString("N") + ".asset";
            MoldSettings.EnsureFolder(MoldSettings.GeneratedRoot);
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<PrefabCatalog>(), catalogPath);
            catalogGuid = AssetDatabase.AssetPathToGUID(catalogPath);
        }

        [TearDown]
        public void Restore()
        {
            // 動かしたカタログ（このテストのものに限らない）を、まず元の場所へ戻す。
            if (MoldSettings.GeneratedRoot == Target) MoldSettings.SaveGeneratedRoot(Path.GetDirectoryName(catalogPath).Replace('\\', '/'));
            AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(catalogGuid));
            AssetDatabase.DeleteAsset("Assets/SpelsGeneratedRootTest");
            if (originalSettings == null) File.Delete(settingsPath);
            else File.WriteAllText(settingsPath, originalSettings);
        }

        [Test]
        public void MovingTheFolderKeepsCatalogGuidsAndOtherSettings()
        {
            string prefabRoot = MoldSettings.PrefabRoot;
            MoldSettings.SaveGeneratedRoot(Target);
            Assert.That(MoldSettings.GeneratedRoot, Is.EqualTo(Target));
            Assert.That(MoldBaker.GeneratedRoot, Is.EqualTo(Target));
            Assert.That(MoldSettings.PrefabRoot, Is.EqualTo(prefabRoot));
            Assert.That(AssetDatabase.GUIDToAssetPath(catalogGuid), Is.EqualTo(Target + "/" + Path.GetFileName(catalogPath)));
        }

        [Test]
        public void ConflictLeavesTheSettingTheCatalogAndTheFoldersAsTheyWere()
        {
            MoldSettings.EnsureFolder(Target);
            string blocker = Target + "/" + Path.GetFileName(catalogPath);
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<PrefabCatalog>(), blocker);
            string settingsBefore = File.Exists(settingsPath) ? File.ReadAllText(settingsPath) : null;

            Assert.That(() => MoldSettings.SaveGeneratedRoot(Target), Throws.InvalidOperationException.With.Message.Contains("SPELS0104"));

            Assert.That(AssetDatabase.GUIDToAssetPath(catalogGuid), Is.EqualTo(catalogPath));
            Assert.That(File.Exists(settingsPath) ? File.ReadAllText(settingsPath) : null, Is.EqualTo(settingsBefore));
        }

        [Test]
        public void CatalogOutsideTheFolderIsListedAsStray()
        {
            MoldSettings.EnsureFolder(Target);
            string stray = Target + "/" + Path.GetFileName(catalogPath);
            AssetDatabase.MoveAsset(catalogPath, stray);
            Assert.That(GeneratedCatalogs.FindStray(MoldSettings.GeneratedRoot), Does.Contain(stray));
            Assert.That(GeneratedCatalogs.FindSceneless(), Does.Contain(stray));
        }

        [Test]
        public void MoldFolderAndGeneratedFolderCannotContainEachOther()
        {
            Assert.That(() => MoldSettings.SaveGeneratedRoot(MoldSettings.PrefabRoot + "/Generated"), Throws.ArgumentException.With.Message.Contains("SPELS0099"));
            Assert.That(() => MoldSettings.SavePrefabRoot(MoldSettings.GeneratedRoot + "/Molds"), Throws.ArgumentException.With.Message.Contains("SPELS0085"));
        }

        [Test]
        public void BrokenSettingsAreNotOverwritten()
        {
            File.WriteAllText(settingsPath, "{ broken");
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("SPELS0086"));
            Assert.That(() => MoldSettings.SavePrefabRoot("Assets/SpelsGeneratedRootTest/Molds"), Throws.InvalidOperationException.With.Message.Contains("SPELS0106"));
            Assert.That(File.ReadAllText(settingsPath), Is.EqualTo("{ broken"));
        }
    }
}
