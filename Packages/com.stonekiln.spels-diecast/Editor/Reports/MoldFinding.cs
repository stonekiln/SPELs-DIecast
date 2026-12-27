using System;
using System.Globalization;
using System.Text.RegularExpressions;
using DIecast.Editor.Json;
using DIecast.Scopes.Messages;

namespace DIecast.Editor.Reports
{
    internal enum FindingSeverity
    {
        /// <summary>Play・ビルド・Spawn のどれかが必ず止まる。</summary>
        Error,
        /// <summary>意図したものかもしれない。止めない。</summary>
        Info
    }

    /// <summary>
    /// 検査で見つけたこと1件。利用者向けの文章（既存の例外と同じ英語）に、機械が読む項目を添える。
    /// 場所と ID を文章から切り出さずに済むようにするためで、文章そのものは変えない。
    /// </summary>
    internal sealed class MoldFinding
    {
        // 場所を先頭に付けて投げ直す例外があるので、ID は文頭とは限らない。
        static readonly Regex Pattern = new(@"SPELS(?<id>\d{4}): (?<text>.*?)(?: \((?<url>https://[^\s)]+)\))?$", RegexOptions.Singleline | RegexOptions.CultureInvariant);

        internal int Id { get; }
        internal FindingSeverity Severity { get; }
        /// <summary>Prefab かシーンの資産パス。プロジェクト全体の問題なら空。</summary>
        internal string Asset { get; }
        /// <summary>階層のパスと部品の型。資産全体の問題なら空。</summary>
        internal string Component { get; }
        /// <summary>Console に出す文章（ID と URL を含む）。</summary>
        internal string Message { get; }
        internal string Url { get; }

        internal MoldFinding(FindingSeverity severity, string asset, string component, string message)
        {
            Severity = severity;
            Asset = asset ?? string.Empty;
            Component = component ?? string.Empty;
            Message = message ?? throw new ArgumentNullException(nameof(message));
            Match match = Pattern.Match(message);
            Id = match.Success ? int.Parse(match.Groups["id"].Value, CultureInfo.InvariantCulture) : 0;
            Url = match.Success ? match.Groups["url"].Value : string.Empty;
        }

        /// <summary>既存の検査が投げた例外を、そのまま1件にする。SPELs 以外の例外も、ID 0 として落とさず載せる。</summary>
        internal static MoldFinding From(Exception exception, string asset, string component = null)
            => new(FindingSeverity.Error, asset, component, exception is AggregateException aggregate ? aggregate.Flatten().InnerException.Message : exception.Message);

        internal JsonObject ToJson() => new()
        {
            { "id", Id == 0 ? null : "SPELS" + Id.ToString("D4", CultureInfo.InvariantCulture) },
            { "severity", Severity == FindingSeverity.Error ? "error" : "info" },
            { "asset", Asset },
            { "component", Component },
            { "message", Message },
            { "next", FindingAdvice.For(Id) },
            { "url", Url }
        };
    }
}
