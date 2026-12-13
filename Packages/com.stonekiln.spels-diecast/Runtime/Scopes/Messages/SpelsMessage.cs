namespace DIecast.Scopes.Messages
{
    // 例外・Console に出す利用者向けメッセージの共通の書式。
    // 文章は英語だけにし、日本語の意味は ID で引く解説ページ（Reference サイトの errors）に置く。
    // ID は一度公開したら番号を変えず、欠番も再利用しない。ID と解説は Reference サイトの errors ページと対応する。
    internal static class SpelsMessage
    {
        // 解説ページの URL は、移転したときにここだけ直せば済むよう1か所にまとめる。
        const string ReferenceUrl = "https://stonekiln.github.io/SPELs-DIecast_Reference/errors";

        // 例: "SPELS0006: Foo: The Mold's scope type is not set. (https://.../errors#spels0006)"
        // 例外が出る経路だけで呼ばれるので、文字列の連結による割り当ては気にしない。
        internal static string Format(int id, string message)
        {
            string code = "SPELS" + id.ToString("D4");
            return code + ": " + message + " (" + ReferenceUrl + "#" + code.ToLowerInvariant() + ")";
        }
    }
}
