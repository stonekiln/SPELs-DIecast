using DIecast.Events.Registration;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using VContainer;
using DIecast.Scopes.Messages;

namespace DIecast.Events
{
    public static class BuilderExtensions
    {
        // 型の解析キャッシュと異なり、登録履歴は生成されるコンテナごとに独立させる。
        static readonly ConditionalWeakTable<IContainerBuilder, RegistrationState> Registrations = new();
        static readonly ConditionalWeakTable<IContainerBuilder, RegistrationState>.CreateValueCallback CreateState = _ => new();

        public static RegistrationBuilder RegisterEvent<TEvent>(this IContainerBuilder builder, VContainer.Lifetime lifetime = VContainer.Lifetime.Singleton) where TEvent : EventObject
        {
            if (builder == null) throw new ArgumentNullException(nameof(builder));
            if (!Enum.IsDefined(typeof(VContainer.Lifetime), lifetime))
                throw new ArgumentOutOfRangeException(nameof(lifetime), lifetime, SpelsMessage.Format(46, "The Lifetime value is undefined."));

            RegistrationState registrations = Registrations.GetValue(builder, CreateState);
            lock (registrations)
            {
                Type eventPortType = typeof(EventPort<TEvent>);
                registrations.Validate(eventPortType, lifetime, eventPortType.ToString());
                return registrations.Register(builder, eventPortType, typeof(IEventSource<TEvent>), lifetime, eventPortType.ToString());
            }
        }

        /// <summary>
        /// Hub属性に従い配下のHubとEventPortを登録する。個別登録もRegisterEventに統一する。
        /// </summary>
        public static RegistrationBuilder RegisterEventHub<THub>(this IContainerBuilder builder)
        {
            if (builder == null) throw new ArgumentNullException(nameof(builder));
            EventHubRegistrationPlan plan = EventHubRegistrationPlan.Get(typeof(THub));
            RegistrationState registrations = Registrations.GetValue(builder, CreateState);
            lock (registrations)
            {
                // 競合を全件検証してから追加し、エラー時に半分だけ登録されたHubを残さない。
                for (int index = 0; index < plan.Registrations.Count; index++)
                {
                    EventHubRegistrationPlan.Entry entry = plan.Registrations[index];
                    registrations.Validate(entry.ServiceType, entry.Lifetime, entry.Origin);
                }

                for (int index = 0; index < plan.Registrations.Count; index++)
                {
                    EventHubRegistrationPlan.Entry entry = plan.Registrations[index];
                    registrations.Register(builder, entry.ServiceType, entry.SourceType, entry.Lifetime, entry.Origin);
                }

                return registrations.Services[typeof(THub)].Builder;
            }
        }

        sealed class RegistrationState
        {
            internal Dictionary<Type, RegisteredService> Services { get; } = new();

            internal void Validate(Type serviceType, VContainer.Lifetime lifetime, string origin)
            {
                if (Services.TryGetValue(serviceType, out RegisteredService existing) && existing.Lifetime != lifetime)
                    throw new InvalidOperationException(
                        SpelsMessage.Format(47, $"{serviceType} has conflicting Lifetimes: {existing.Lifetime} ({existing.Origin}) / {lifetime} ({origin})"));
            }

            // sourceType は EventPort のときだけ指定する（購読だけの型）。Hub は null。
            internal RegistrationBuilder Register(IContainerBuilder builder, Type serviceType, Type sourceType, VContainer.Lifetime lifetime, string origin)
            {
                if (Services.TryGetValue(serviceType, out RegisteredService existing)) return existing.Builder;
                RegistrationBuilder registration = sourceType == null
                    ? builder.Register(serviceType, lifetime)
                    : builder.Register<RegistrationBuilder>(new EventPortRegistrationBuilder(serviceType, sourceType, lifetime));
                Services.Add(serviceType, new RegisteredService(registration, lifetime, origin));
                return registration;
            }
        }

        // EventPort の登録。自分の型に加えて、購読だけの型でも同じインスタンスを受け取れるようにする。
        sealed class EventPortRegistrationBuilder : RegistrationBuilder
        {
            internal EventPortRegistrationBuilder(Type portType, Type sourceType, VContainer.Lifetime lifetime) : base(portType, lifetime)
            {
                As(sourceType);
                AsSelf();
            }

            // 利用者が続けて呼んでも IEventSource が二重にならないようにする（VContainer は重複を除かずに足し、構築で競合になる）。
            public override RegistrationBuilder AsImplementedInterfaces()
            {
                foreach (Type interfaceType in ImplementationType.GetInterfaces()) AddInterfaceType(interfaceType);
                return this;
            }
        }

        readonly struct RegisteredService
        {
            internal RegistrationBuilder Builder { get; }
            internal VContainer.Lifetime Lifetime { get; }
            internal string Origin { get; }

            internal RegisteredService(RegistrationBuilder builder, VContainer.Lifetime lifetime, string origin)
            {
                Builder = builder;
                Lifetime = lifetime;
                Origin = origin;
            }
        }
    }
}
