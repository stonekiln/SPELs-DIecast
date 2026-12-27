using System;
using System.Collections.Generic;
using System.Linq;
using DIecast.Editor.Json;

namespace DIecast.Editor.Reports
{
    /// <summary>検査の結果。Console・JSON・終了コードを、同じ1つの結果から作る。</summary>
    internal sealed class ValidationReport
    {
        internal const int SchemaVersion = 1;

        internal IReadOnlyList<MoldFinding> Findings { get; }
        /// <summary>検査した資産。問題が無かったことと、調べていないことを区別するために残す。</summary>
        internal IReadOnlyList<string> CheckedAssets { get; }
        internal bool HasErrors => Findings.Any(finding => finding.Severity == FindingSeverity.Error);

        internal ValidationReport(IEnumerable<MoldFinding> findings, IEnumerable<string> checkedAssets)
        {
            // 同じ部品の型は多くの Mold にあり、同じ文章が何度も出る。1つの資産・部品につき1件にし、並びも入力の順に依らせない。
            Findings = findings.GroupBy(finding => (finding.Severity, finding.Asset, finding.Component, finding.Message)).Select(group => group.First())
                .OrderBy(finding => finding.Severity).ThenBy(finding => finding.Asset, StringComparer.Ordinal)
                .ThenBy(finding => finding.Component, StringComparer.Ordinal).ThenBy(finding => finding.Message, StringComparer.Ordinal).ToArray();
            CheckedAssets = checkedAssets.Distinct().OrderBy(path => path, StringComparer.Ordinal).ToArray();
        }

        internal JsonObject ToJson(string packageVersion) => new()
        {
            { "schemaVersion", SchemaVersion },
            { "kind", "validation" },
            { "packageVersion", packageVersion },
            { "ok", !HasErrors },
            { "errorCount", Findings.Count(finding => finding.Severity == FindingSeverity.Error) },
            { "infoCount", Findings.Count(finding => finding.Severity == FindingSeverity.Info) },
            { "checked", new JsonArray(CheckedAssets) },
            { "findings", new JsonArray(Findings.Select(finding => finding.ToJson())) }
        };
    }
}
