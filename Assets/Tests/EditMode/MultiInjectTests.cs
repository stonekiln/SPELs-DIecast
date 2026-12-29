#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using DIecast.Lifetimes;
using DIecast.Lifetimes.Lifecycle;
using DIecast.Scopes;
using NUnit.Framework;
using VContainer;

namespace DIecast.Editor
{
    public sealed class MultiInjectTests
    {
        sealed class First { }
        sealed class Second { }
        sealed class Third { }

        static IObjectResolver Container()
        {
            var builder = new ContainerBuilder();
            builder.RegisterInstance(new First());
            builder.RegisterInstance(new Second());
            builder.RegisterInstance(new LifecycleEventHub(new(), new(), new()));
            return builder.Build();
        }

        // フィールドへ直接受け取る、利用者の書き方と同じ形。
        sealed class Part : IInjectable
        {
            internal First first;
            internal Second second;
            internal LifecycleEventHub hub;
            internal First again;
            public void Injection(InjectableResolver resolver) => resolver.Inject(out first, out second, out hub, out again);
        }

        [Test]
        public void EveryValueIsResolvedAsWithSeparateCalls()
        {
            using IObjectResolver container = Container();
            var part = new Part();
            using var runner = new LifecycleRunner(new object[] { part }, container.Resolve<LifecycleEventHub>(), null, null, () => { });
            runner.Run(new InjectableResolver(container));
            Assert.That(part.first, Is.SameAs(container.Resolve<First>()));
            Assert.That(part.second, Is.SameAs(container.Resolve<Second>()));
            Assert.That(part.again, Is.SameAs(part.first));
            Assert.That(part.hub, Is.Not.Null.And.Not.SameAs(container.Resolve<LifecycleEventHub>()), "使用ごとの Hub が渡る");
        }

        [Test]
        public void MissingTypeStopsAtItsPosition()
        {
            using IObjectResolver container = Container();
            var resolver = new InjectableResolver(container);
            First first = null;
            Assert.That(() => resolver.Inject(out first, out Third _, out Second _), Throws.TypeOf<VContainerException>().With.Message.Contains(nameof(Third)));
            Assert.That(first, Is.Not.Null);
        }
    }
}
