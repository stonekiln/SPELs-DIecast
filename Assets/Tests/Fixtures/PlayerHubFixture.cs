using DIecast.Events;
using VContainer;

namespace DIecast.Tests.Fixtures
{
    public record PlayerFixtureEvent(int Value) : EventObject;

    /// <summary>
    /// Player 向けにコンパイルされるアセンブリにある EventHub の見本。
    /// Editor 専用のテストアセンブリにある Hub は、リンカーの保持設定に含まれないことと対比するために使う。
    /// </summary>
    [EventHub(Lifetime.Singleton)]
    public record PlayerFixtureHub(EventPort<PlayerFixtureEvent> Port);
}
