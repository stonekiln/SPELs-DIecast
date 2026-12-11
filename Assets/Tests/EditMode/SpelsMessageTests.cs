using DIecast.Scopes.Messages;
using NUnit.Framework;

namespace DIecast.Editor
{
    public sealed class SpelsMessageTests
    {
        // ID は4桁に揃える。メッセージの検査(テスト・検索・解説ページの見出し)がこの形に依存するため。
        [Test]
        public void FormatPrefixesAFourDigitIdAndEndsWithTheReferenceUrl()
        {
            string message = SpelsMessage.Format(7, "Something is wrong.");
            Assert.That(message, Does.StartWith("SPELS0007: Something is wrong."));
            Assert.That(message, Does.EndWith("/SPELs-DIecast_Reference/errors#spels0007)"));
        }
    }
}
