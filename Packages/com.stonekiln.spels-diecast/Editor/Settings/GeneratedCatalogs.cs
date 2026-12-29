#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を、中身として使う。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DIecast.Prefabs.Catalogs;
using UnityEditor;

namespace DIecast.Editor.Settings
{
    /// <summary>シーンごとのカタログ（Catalog_〈シーンの GUID〉.asset）の置き場所を調べ、動かす。</summary>
    internal static class GeneratedCatalogs
    {
        const string NamePrefix = "Catalog_";

        internal static string PathFor(string generatedRoot, string scenePath)
            => generatedRoot + "/" + NamePrefix + AssetDatabase.AssetPathToGUID(scenePath) + ".asset";

        /// <summary>プロジェクトの全カタログ。設定を手で書き換えたり、生成先をまたいで取り込んだりすると、生成先の外にも残る。</summary>
        internal static string[] FindAll()
            => AssetDatabase.FindAssets("t:" + nameof(PrefabCatalog), new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(path => path, StringComparer.Ordinal).ToArray();

        /// <summary>生成先の外にあるカタログ。事前生成はこれを使わず、新しいカタログを作る。</summary>
        internal static string[] FindStray(string generatedRoot)
            => FindAll().Where(path => IsNamedForScene(path, out _) && !string.Equals(Folder(path), generatedRoot, StringComparison.OrdinalIgnoreCase)).ToArray();

        /// <summary>元のシーンが無くなったカタログ。消してよいかは利用者が決めるので、一覧に出すだけにする。</summary>
        internal static string[] FindSceneless()
            => FindAll().Where(path => IsNamedForScene(path, out string sceneGuid) && !AssetDatabase.AssetPathExists(AssetDatabase.GUIDToAssetPath(sceneGuid))).ToArray();

        /// <summary>
        /// 生成先を変える。カタログは作り直さずに MoveAsset で動かす（GUID が変わらないので、シーンの参照も差分も変わらない）。
        /// <paramref name="save"/> は設定の保存。移動の後に呼び、保存に失敗したら移動も戻す。
        /// </summary>
        internal static void MoveTo(string generatedRoot, IReadOnlyList<string> catalogPaths, Action save)
        {
            (string From, string To)[] moves = catalogPaths.Select(path => (path, generatedRoot + "/" + Path.GetFileName(path)))
                .Where(item => item.path != item.Item2).ToArray();
            List<string> createdFolders = moves.Length == 0 ? new List<string>() : MoldSettings.EnsureFolder(generatedRoot);
            try
            {
                new AssetMoveBatch(AssetDatabase.ValidateMoveAsset, AssetDatabase.MoveAsset).Run(moves, save);
            }
            catch
            {
                // 移動の検査は、行き先のフォルダが無いと通らないので先に作る。失敗したら、作った分だけを新しい順に消す。
                for (int index = createdFolders.Count - 1; index >= 0; index--)
                {
                    if (IsEmptyFolder(createdFolders[index])) AssetDatabase.DeleteAsset(createdFolders[index]);
                }
                throw;
            }
        }

        internal static bool IsEmptyFolder(string path)
            => AssetDatabase.IsValidFolder(path) && AssetDatabase.GetSubFolders(path).Length == 0
                && !Directory.EnumerateFileSystemEntries(MoldSettings.FullPath(path)).Any();

        static string Folder(string path) => path.Substring(0, path.LastIndexOf('/'));

        static bool IsNamedForScene(string path, out string sceneGuid)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            sceneGuid = name.StartsWith(NamePrefix, StringComparison.Ordinal) ? name.Substring(NamePrefix.Length) : string.Empty;
            return sceneGuid.Length == 32;
        }
    }
}
