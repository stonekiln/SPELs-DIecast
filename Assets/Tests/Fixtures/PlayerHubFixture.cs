using DIecast.Events;
using VContainer;

namespace DIecast.Tests.Fixtures
{
    public record PlayerFixtureEvent(int Value) : EventObject;
    public record PlayerFixtureOtherEvent(int Value) : EventObject;

    /// <summary>
    /// Player 向けにコンパイルされるアセンブリにある EventHub の見本。
    /// Editor 専用のテストアセンブリにある Hub は、リンカーの保持設定に含まれないことと対比するために使う。
    /// EventHub は依存が2つ以上必要なので、イベントを2つ持たせる。
    /// </summary>
    [EventHub(Lifetime.Singleton)]
    public record PlayerFixtureHub(EventPort<PlayerFixtureEvent> First, EventPort<PlayerFixtureOtherEvent> Second);
}
