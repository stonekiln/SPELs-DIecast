using DIecast.Editor.Processing;
using NUnit.Framework;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;

namespace DIecast.Editor
{
    // 診断 on の非 Development ビルドへの警告（B1 の SPELs 側）。警告を出す条件と、メッセージの形、Unity のビルドに拾われることを確かめる。
    public sealed class DiagnosticsBuildWarningTests
    {
        [TestCase(false, false, false)]
        [TestCase(false, true, true)]
        [TestCase(true, false, false)]
        [TestCase(true, true, false)]
        public void WarnsOnlyWhenDiagnosticsAreOnInANonDevelopmentBuild(bool isDevelopmentBuild, bool isDiagnosticsEnabled, bool expected)
            => Assert.That(DiagnosticsBuildWarning.ShouldWarn(isDevelopmentBuild, isDiagnosticsEnabled), Is.EqualTo(expected));

        [Test]
        public void MessageHasAnIdTheReferenceUrlAndSaysNothingWasChanged()
        {
            Assert.That(DiagnosticsBuildWarning.Message, Does.StartWith("SPELS0098: "));
            Assert.That(DiagnosticsBuildWarning.Message, Does.EndWith("/SPELs-DIecast_Reference/errors#spels0098)"));
            Assert.That(DiagnosticsBuildWarning.Message, Does.Contain("Nothing was changed."));
        }

        // Unity はビルドの前処理を型のキャッシュから探す。internal の型でも拾われることを確かめる。
        [Test]
        public void UnityFindsTheWarningAsABuildPreprocessor()
            => Assert.That(TypeCache.GetTypesDerivedFrom<IPreprocessBuildWithReport>(), Does.Contain(typeof(DiagnosticsBuildWarning)));

        [Test]
        public void ReadingThePreloadedSettingsDoesNotChangeThem()
        {
            var before = PlayerSettings.GetPreloadedAssets().ToArray();
            DiagnosticsBuildWarning.IsDiagnosticsEnabledInPreloadedSettings();
            Assert.That(PlayerSettings.GetPreloadedAssets(), Is.EqualTo(before));
        }
    }
}
