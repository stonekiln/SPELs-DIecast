using UnityEditor;
using UnityEngine;

namespace DIecast.Editor.Reports
{
    static class MoldReportMenu
    {
        const string ExportItem = "SPELs-DIecast/Export AI description";
        const string DocsItem = "SPELs-DIecast/Export AI docs";

        [MenuItem("SPELs-DIecast/Validate Molds")]
        static void Validate() => Log(MoldValidator.Validate());

        [MenuItem(ExportItem)]
        static void Export() => Debug.Log("[SPELs-DIecast] " + MoldDescriber.Export() + " file(s) changed in " + MoldSettings.AiOutputRoot);

        // 使わない設定のプロジェクトでは、押せないようにする（項目そのものを消す公開 API は Unity に無い）。
        [MenuItem(ExportItem, true)]
        static bool CanExport() => MoldSettings.AiEnabled;

        [MenuItem(DocsItem)]
        static void ExportDocs() => Debug.Log("[SPELs-DIecast] " + AiDocsExport.Export() + " file(s) changed in " + MoldSettings.AiOutputRoot + "/" + AiDocsExport.FolderName);

        [MenuItem(DocsItem, true)]
        static bool CanExportDocs() => MoldSettings.AiEnabled;

        const string ContextItem = "SPELs-DIecast/Update AI context file";

        [MenuItem(ContextItem)]
        static void UpdateContext() => Debug.Log("[SPELs-DIecast] Context file: " + AiContextFile.Update());

        [MenuItem(ContextItem, true)]
        static bool CanUpdateContext() => MoldSettings.AiEnabled && MoldSettings.AiContextFile.Length != 0;

        /// <summary>誤りは1件ずつ、資産を選べる形で出す。知らせるだけのものは数にまとめ、Console を埋めない。</summary>
        internal static void Log(ValidationReport report)
        {
            int infoCount = 0;
            foreach (MoldFinding finding in report.Findings)
            {
                if (finding.Severity == FindingSeverity.Error)
                    Debug.LogError(finding.Message + "\nNext: " + (FindingAdvice.For(finding.Id) ?? finding.Url), AssetDatabase.LoadMainAssetAtPath(finding.Asset));
                else
                    infoCount++;
            }
            string summary = "[SPELs-DIecast] Checked " + report.CheckedAssets.Count + " asset(s): " + (report.Findings.Count - infoCount) + " error(s), " + infoCount + " note(s) (see the JSON report).";
            if (report.HasErrors) Debug.LogError(summary);
            else Debug.Log(summary);
        }
    }
}
