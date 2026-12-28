using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using DIecast.Scopes.Messages;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DIecast.Editor.Reports
{
    /// <summary>
    /// Mold とシーンの静的な検査。事前生成（MoldBaker）と同じ検査を使い、最初の1件で止めずに全部を集める。
    /// 資産は変えない。利用者の Install・Register も呼ばない（副作用を持てるので、検査のつもりで実行されるコードにしない）。
    /// </summary>
    internal static class MoldValidator
    {
        /// <param name="scenePaths">調べるシーン。null なら、ビルドに入るシーン</param>
        internal static ValidationReport Validate(IEnumerable<string> scenePaths = null)
        {
            var run = new Run();
            if (run.LoadMolds()) run.CheckMolds(_ => true);
            foreach (string scenePath in scenePaths ?? EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path))
                run.CheckScene(scenePath);
            return run.ToReport();
        }

        /// <summary>指定した資産だけを調べる。保存の直後のように、全体を調べる時間をかけたくないときに使う。</summary>
        internal static ValidationReport ValidateAssets(IReadOnlyCollection<string> assetPaths)
        {
            var run = new Run();
            // Factory の行き先と引数を照合するため、宣言は全 Mold 分を読む。Prefab の中身を開くのは対象だけ。
            if (run.LoadMolds()) run.CheckMolds(assetPaths.Contains);
            foreach (string path in assetPaths.Where(path => path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))) run.CheckScene(path);
            return run.ToReport();
        }

        sealed class Run
        {
            readonly List<MoldFinding> findings = new();
            readonly List<string> checkedAssets = new();
            readonly Dictionary<Type, string> typeFailures = new();
            Dictionary<string, string> index = new();
            Dictionary<string, Type[]> argumentsByPath = new(StringComparer.Ordinal);
            HashSet<string> knownPaths = new(StringComparer.Ordinal);

            internal ValidationReport ToReport() => new(findings, checkedAssets);

            internal bool LoadMolds()
            {
                if (!Attempt(() => index = MoldBaker.Index(), MoldBaker.PrefabRoot)) return false;
                foreach (KeyValuePair<string, string> mold in index)
                {
                    Type[] declaration = null;
                    MoldMetadata metadata = AssetDatabase.LoadAssetAtPath<GameObject>(mold.Value).GetComponent<MoldMetadata>();
                    Attempt(() => declaration = MoldArgumentBaker.ReadDeclaration(metadata, mold.Value), mold.Value);
                    argumentsByPath.Add(mold.Key, declaration);
                }
                knownPaths = new HashSet<string>(index.Keys, StringComparer.Ordinal);
                return true;
            }

            internal void CheckMolds(Func<string, bool> isTarget)
            {
                foreach (KeyValuePair<string, string> mold in index.OrderBy(item => item.Value, StringComparer.Ordinal))
                {
                    if (!isTarget(mold.Value)) continue;
                    checkedAssets.Add(mold.Value);
                    GameObject root = PrefabUtility.LoadPrefabContents(mold.Value);
                    try { CheckMold(root, mold.Value); }
                    finally { PrefabUtility.UnloadPrefabContents(root); }
                }
            }

            void CheckMold(GameObject root, string assetPath)
            {
                if (!root.TryGetComponent(out MoldMetadata metadata))
                    findings.Add(new MoldFinding(FindingSeverity.Error, assetPath, null, SpelsMessage.Format(10, assetPath + " has no MoldMetadata. Bake the Mold in the Editor.")));
                else if (string.IsNullOrEmpty(metadata.ScopeTypeName))
                {
                    // スコープ型が要るのは、Factory で生成するか、シーンに置く Mold だけ（その場合は、下の型と配置の検査が誤りにする）。
                    // Prefab Variant の元にするだけの Mold は未設定が正しいので、ここでは知らせるだけにする。
                    findings.Add(new MoldFinding(FindingSeverity.Info, assetPath, null, SpelsMessage.Format(4, assetPath + ": The Mold's scope type is not set. It is required only if a Factory spawns this Mold or a scene places it.")));
                }
                Attempt(() => MoldBaker.ValidateNoNestedMold(root, assetPath), assetPath);
                foreach (MonoBehaviour component in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (component is LifetimeObject)
                        findings.Add(new MoldFinding(FindingSeverity.Error, assetPath, Location(component), SpelsMessage.Format(72, assetPath + ": Do not place a LifetimeObject directly inside a Mold.")));
                }
                CheckDuplicatedComponents(metadata, root, assetPath);
                CheckObjects(root, assetPath);
            }

            // 同じ型が2つ以上ある部品は自動登録しない。Register を書いていないスコープでは、解決できない理由が分かりにくいので知らせる。
            void CheckDuplicatedComponents(MoldMetadata metadata, GameObject root, string assetPath)
            {
                Type scopeType = metadata ? metadata.ScopeType : null;
                if (scopeType == null || !typeof(LifetimeObject).IsAssignableFrom(scopeType)) return;
                MethodInfo register = scopeType.GetMethod("Register", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(ComponentRegister) }, null);
                if (register?.DeclaringType != typeof(LifetimeObject)) return;
                foreach (IGrouping<Type, MonoBehaviour> group in root.GetComponentsInChildren<MonoBehaviour>(true)
                    .Where(component => component && MoldMetadata.IsAutoRegistrable(component)).GroupBy(component => component.GetType()))
                {
                    if (group.Count() < 2) continue;
                    findings.Add(new MoldFinding(FindingSeverity.Info, assetPath, group.Key.Name, SpelsMessage.Format(119,
                        assetPath + ": " + group.Count() + " components of " + group.Key.Name + " are not registered automatically, because the scope could not tell them apart.")));
                }
            }

            internal void CheckScene(string scenePath)
            {
                if (!AssetDatabase.AssetPathExists(scenePath)) return;
                checkedAssets.Add(scenePath);
                Scene scene = EditorSceneManager.OpenPreviewScene(scenePath);
                try
                {
                    MoldPlacement[] placements = Array.Empty<MoldPlacement>();
                    MonoBehaviour[] components = Array.Empty<MonoBehaviour>();
                    if (!Attempt(() => components = MoldBaker.SceneComponents(scene, out placements), scenePath)) return;
                    // 置いた Mold の外は、SPELs の部品だけを見る。シーンの他のオブジェクトの空の参照まで知らせると、任意の Prefab の検査になってしまう。
                    foreach (MonoBehaviour component in components)
                    {
                        if (component && MoldBaker.IsSpelsComponent(component)) CheckType(component, scenePath);
                    }
                    foreach (MoldPlacement placement in placements)
                    {
                        if (!placement.Parent) CheckObjects(placement.Metadata.gameObject, scenePath);
                    }
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }

            void CheckObjects(GameObject root, string assetPath)
            {
                foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
                {
                    int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject);
                    if (missing != 0)
                        findings.Add(new MoldFinding(FindingSeverity.Error, assetPath, MoldStateReader.RelativePath(node, root.transform),
                            SpelsMessage.Format(70, assetPath + ": " + MoldStateReader.RelativePath(node, root.transform) + ": The Mold cannot be baked because it contains a Missing Script.")));
                    foreach (MonoBehaviour component in node.GetComponents<MonoBehaviour>())
                    {
                        if (component && component is not MoldMetadata) CheckType(component, assetPath);
                    }
                }
                MoldStateReader.ReadObjects(root, (objectPath, component, field, isMissing) =>
                {
                    // 空の参照は、利用者のスクリプトだけを知らせる。uGUI などの部品は、空のままで正しい欄を多く持つ。
                    if (isMissing || IsUserScript(component)) findings.Add(MoldStateReader.ToFinding(assetPath, objectPath, component, field, isMissing));
                });
            }

            // 型の検査は資産に依らないので、結果を型ごとに1回だけ求める。知らせるのは、使っている資産ごとにする。
            void CheckType(MonoBehaviour component, string assetPath)
            {
                Type type = component.GetType();
                if (!typeFailures.TryGetValue(type, out string failure))
                {
                    try { MoldBaker.ValidateType(type, knownPaths, argumentsByPath); }
                    catch (Exception exception) { failure = exception.Message; }
                    typeFailures.Add(type, failure);
                }
                if (failure != null) findings.Add(new MoldFinding(FindingSeverity.Error, assetPath, Location(component), failure));
            }

            bool Attempt(Action check, string asset)
            {
                try
                {
                    check();
                    return true;
                }
                catch (Exception exception)
                {
                    findings.Add(MoldFinding.From(exception, asset));
                    return false;
                }
            }

            static bool IsUserScript(MonoBehaviour component)
                => AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(component)).StartsWith("Assets/", StringComparison.Ordinal);

            static string Location(MonoBehaviour component)
                => MoldStateReader.RelativePath(component.transform, component.transform.root) + ": " + component.GetType().Name;
        }
    }
}
