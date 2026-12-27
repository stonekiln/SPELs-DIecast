using DIecast.Scopes.Messages;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using VContainer.Unity;

namespace DIecast.Editor.Processing
{
    // Development ビルドでない Player に、VContainer の診断（EnableDiagnostics）が入るときに、Console に警告を出して知らせる。
    // 診断は登録ごとにスタックトレースを集めるので、Player の個体生成が目に見えて遅くなる（登録 1 個あたり約 60 µs。先行測定）。
    // 診断は開発中に依存関係を見るための機能なので、リリース用ビルドでの on は、意図しない設定漏れの可能性が高い。
    // 警告するだけで、設定は変えない（診断を使うかどうかは利用者が決める）。ビルドも止めない。
    // Player が使う VContainerSettings は、Editor ではなく PlayerSettings の Preloaded Assets に入ったものなので、そこを見る。
    sealed class DiagnosticsBuildWarning : IPreprocessBuildWithReport
    {
        // MoldBuildGuard（-10000）の Bake より後。ほかの検査と順序の依存はない。
        public int callbackOrder => 0;

        internal static readonly string Message = SpelsMessage.Format(98,
            "VContainer diagnostics (EnableDiagnostics in VContainerSettings) is on for a Player build that is not a Development build. "
            + "Diagnostics record a stack trace for every registration, which makes spawning noticeably slower in the Player. "
            + "Turn it off in VContainerSettings for release builds. Nothing was changed.");

        public void OnPreprocessBuild(BuildReport report)
        {
            bool isDevelopmentBuild = (report.summary.options & BuildOptions.Development) != 0;
            if (ShouldWarn(isDevelopmentBuild, IsDiagnosticsEnabledInPreloadedSettings())) Debug.LogWarning(Message);
        }

        internal static bool ShouldWarn(bool isDevelopmentBuild, bool isDiagnosticsEnabled) => isDiagnosticsEnabled && !isDevelopmentBuild;

        internal static bool IsDiagnosticsEnabledInPreloadedSettings()
            => PlayerSettings.GetPreloadedAssets().Any(asset => asset is VContainerSettings settings && settings && settings.EnableDiagnostics);
    }
}
