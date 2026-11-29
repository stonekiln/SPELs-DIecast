using DIecast.Events;
using VContainer;
using VContainer.Unity;

namespace DIecast.Samples.Basic
{
    /// <summary>あいさつを知らせるイベントメッセージ。すべてのイベントは EventObject を継承する record にする。</summary>
    /// <param name="Message">あいさつの文面</param>
    public record GreetEvent(string Message) : EventObject;

    /// <summary>Hello スコープで使うイベントを DI に登録する。</summary>
    public class HelloEventInstaller : IInstaller
    {
        public void Install(IContainerBuilder builder)
        {
            builder.RegisterEvent<GreetEvent>();
        }
    }
}
