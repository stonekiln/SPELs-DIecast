using System;
using System.Collections.Generic;
using DIecast.Events;
using NUnit.Framework;
using R3;
using VContainer;

namespace DIecast.Editor
{
    public sealed class EventSourceTests
    {
        public record Damaged(int Value) : EventObject;

        public record Healed(int Value) : EventObject;

        // Hub は EventPort か Hub を2つ以上受け取る。
        [EventHub]
        public record DamageHub(EventPort<Damaged> Damage, EventPort<Healed> Heal);

        static void AssertSameEvents(IObjectResolver container)
        {
            EventPort<Damaged> port = container.Resolve<EventPort<Damaged>>();
            IEventSource<Damaged> source = container.Resolve<IEventSource<Damaged>>();
            Assert.That(source, Is.SameAs(port));
            List<int> received = new();
            using IDisposable subscription = source.AsObservable().Subscribe(value => received.Add(value.Value));
            port.OnNext(new Damaged(3));
            Assert.That(received, Is.EqualTo(new[] { 3 }));
        }

        [Test]
        public void RegisterEventAlsoProvidesTheSource()
        {
            ContainerBuilder builder = new();
            builder.RegisterEvent<Damaged>();
            using IObjectResolver container = builder.Build();
            AssertSameEvents(container);
        }

        [Test]
        public void EventHubPortsAlsoProvideTheSource()
        {
            ContainerBuilder builder = new();
            builder.RegisterEventHub<DamageHub>();
            using IObjectResolver container = builder.Build();
            AssertSameEvents(container);
            Assert.That(container.Resolve<DamageHub>().Damage, Is.SameAs(container.Resolve<EventPort<Damaged>>()));
        }

        [Test]
        public void TheObservableCannotBeUsedToPublish()
        {
            using EventPort<Damaged> port = new();
            Observable<Damaged> observable = ((IEventSource<Damaged>)port).AsObservable();
            Assert.That(observable, Is.Not.SameAs(port));
            Assert.That(observable, Is.Not.InstanceOf<Subject<Damaged>>());
        }

        [Test]
        public void AsImplementedInterfacesAfterRegistrationDoesNotConflict()
        {
            ContainerBuilder builder = new();
            builder.RegisterEvent<Damaged>().AsImplementedInterfaces().AsSelf();
            using IObjectResolver container = builder.Build();
            AssertSameEvents(container);
        }

        [Test]
        public void AddingAnotherContractKeepsBothTypes()
        {
            ContainerBuilder builder = new();
            builder.RegisterEvent<Damaged>().As<IDisposable>();
            using IObjectResolver container = builder.Build();
            AssertSameEvents(container);
            Assert.That(container.Resolve<IDisposable>(), Is.SameAs(container.Resolve<EventPort<Damaged>>()));
        }
    }
}
