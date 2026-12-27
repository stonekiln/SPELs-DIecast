using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DIecast.Editor
{
    public sealed class CompatGeneratorTests
    {
        const string Dll = "Packages/com.stonekiln.spels-diecast/Analyzers/DIecast.Compat.Generator.dll";

        // ラベルが外れると、コンパイラは生成器を読まず、重複した IsExternalInit のある利用者だけが CS0518 で止まる。
        // ここ（このプロジェクト）には重複が無いので、ほかのテストでは気づけない。
        [Test]
        public void GeneratorIsRegisteredAsAnalyzerAndExcludedFromPlayers()
        {
            Object asset = AssetDatabase.LoadMainAssetAtPath(Dll);
            Assert.That(asset, Is.Not.Null, Dll);
            Assert.That(AssetDatabase.GetLabels(asset), Does.Contain("RoslynAnalyzer"));
            var importer = (PluginImporter)AssetImporter.GetAtPath(Dll);
            Assert.That(importer.GetCompatibleWithAnyPlatform(), Is.False);
            Assert.That(importer.GetCompatibleWithEditor(), Is.False);
        }
    }
}
