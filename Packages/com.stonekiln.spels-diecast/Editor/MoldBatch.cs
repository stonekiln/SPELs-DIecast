#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を、中身として使う。
using System;
using System.IO;
using System.Linq;
using DIecast.Editor.Json;
using DIecast.Editor.Reports;
using DIecast.Editor.Settings;
using DIecast.Scopes.Messages;
using UnityEditor;
using UnityEngine;

namespace DIecast.Editor
{
    /// <summary>
    /// 画面なし（-batchmode）で呼ぶ入口。例:
    /// <c>Unity -batchmode -nographics -projectPath . -executeMethod DIecast.Editor.MoldBatch.Validate -spelsReport Logs/spels.json</c>
    /// 自分で終了するので、-quit は付けない。
    /// </summary>
    public static class MoldBatch
    {
        /// <summary>問題なし。</summary>
        public const int ExitOk = 0;
        /// <summary>検査で誤りが見つかった。1 は、Unity 自身がコンパイルエラーなどで使うので避ける。</summary>
        public const int ExitFindings = 2;
        /// <summary>検査や生成そのものが、例外で終わった。</summary>
        public const int ExitFailed = 3;

        /// <summary>全 Mold と、ビルドに入る全シーンの事前生成を行う。</summary>
        public static void Rebuild() => Run(() =>
        {
            MoldAuthoring.ApplyPendingScripts();
            MoldBaker.PrepareBuild(EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path));
            return ExitOk;
        });

        /// <summary>何も変えずに検査する。-spelsReport 〈パス〉を付けると、結果を JSON でも書く。</summary>
        public static void Validate() => Run(() =>
        {
            ValidationReport report = MoldValidator.Validate();
            WriteReport(report);
            MoldReportMenu.Log(report);
            return report.HasErrors ? ExitFindings : ExitOk;
        });

        /// <summary>Mold とシーンの一覧と中身を、設定の置き場所へ書き出す。設定の ai.enabled が必要。</summary>
        public static void Export() => Run(() =>
        {
            if (!MoldSettings.AiEnabled)
                throw new InvalidOperationException(SpelsMessage.Format(114, "The AI support output is off. Turn it on in Project Settings > SPELs-DIecast, or set ai.enabled in " + MoldSettings.FilePath + "."));
            Debug.Log("[SPELs-DIecast] " + MoldDescriber.Export() + " file(s) changed in " + MoldSettings.AiOutputRoot);
            AiContextFile.Update();
            return ExitOk;
        });

        static void WriteReport(ValidationReport report)
        {
            string path = Argument("-spelsReport");
            if (path == null) return;
            // 相対パスはプロジェクトのルートから。実行した場所によって行き先が変わらないようにする。
            AtomicTextFile.Write(MoldSettings.FullPath(path), JsonText.Write(report.ToJson(MoldDescriber.PackageVersion)));
        }

        static string Argument(string name)
        {
            string[] arguments = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(arguments, name);
            if (index < 0) return null;
            if (index + 1 == arguments.Length || arguments[index + 1].StartsWith("-", StringComparison.Ordinal))
                throw new ArgumentException(SpelsMessage.Format(115, name + " needs a file path."));
            return arguments[index + 1];
        }

        // batchmode の外（Editor の中のテストやスクリプト）から呼ばれたときは、Editor を閉じずに例外を返す。
        static void Run(Func<int> action)
        {
            int code;
            try { code = action(); }
            catch (Exception exception) when (Application.isBatchMode)
            {
                Debug.LogException(exception);
                code = ExitFailed;
            }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }
}
