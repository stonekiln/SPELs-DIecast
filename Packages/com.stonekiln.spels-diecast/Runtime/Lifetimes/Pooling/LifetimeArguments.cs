using System;
using System.Collections.Generic;
using VContainer;
using DIecast.Scopes.Messages;

namespace DIecast.Lifetimes.Pooling
{
    /// <summary>コンテナを構築し直さず、ファクトリー引数だけを差し替える。</summary>
    [Obsolete("Pass arguments to a Factory, or to DIecast.Testing.ComponentTestHost.Begin in tests. LifetimeArguments becomes internal in 2.0.0.")]
    public sealed class LifetimeArguments
    {
        readonly Dictionary<Type, IArgument> arguments = new();

        // Factory が呼び出しごとの割当を避けるために使い回す入れ物の印。個体には渡さず、渡す前に Clone で複製する。
        internal bool IsShared { get; private set; }

        public static LifetimeArguments Create() => new();
        public static LifetimeArguments Create<T>(T value) => new LifetimeArguments().Add(value);
        public static LifetimeArguments Create<T1, T2>(T1 first, T2 second) => new LifetimeArguments().Add(first).Add(second);
        public static LifetimeArguments Create<T1, T2, T3>(T1 first, T2 second, T3 third) => new LifetimeArguments().Add(first).Add(second).Add(third);

        internal static LifetimeArguments CreateShared() => new() { IsShared = true };

        // 使い回す入れ物に、型付きの差し込み口を足す。Add が例外にする型（重複・管理用の型）は、呼び出し時に今と同じ例外にするため false を返す。
        internal bool TryAddSlot<T>(out Argument<T> slot)
        {
            Type argumentType = typeof(T);
            if (argumentType == typeof(LifetimeArguments) || argumentType == typeof(LifecycleEventHub) || arguments.ContainsKey(argumentType))
            {
                slot = null;
                return false;
            }
            slot = new Argument<T>(default);
            arguments.Add(argumentType, slot);
            return true;
        }

        // 個体が持ち続ける入れ物にする。使い回す入れ物なら、現在の値を写した複製を返す（元は次の呼び出しで書き換わる）。
        internal LifetimeArguments Own() => IsShared ? Clone() : this;

        LifetimeArguments Clone()
        {
            LifetimeArguments copy = new();
            foreach (KeyValuePair<Type, IArgument> argument in arguments) copy.arguments.Add(argument.Key, argument.Value.Clone());
            return copy;
        }

        internal LifetimeArguments Add<T>(T value)
        {
            Type argumentType = typeof(T);
            if (argumentType == typeof(LifetimeArguments) || argumentType == typeof(LifecycleEventHub))
                throw new ArgumentException(SpelsMessage.Format(32, $"{argumentType} is a type managed by SPELs-DIecast and cannot be used as an argument."));
            if (arguments.ContainsKey(argumentType))
                throw new ArgumentException(SpelsMessage.Format(33, $"The factory argument type {argumentType} is duplicated."));
            arguments.Add(argumentType, new Argument<T>(value));
            return this;
        }

        public void Register(IContainerBuilder builder)
        {
            if (builder == null) throw new ArgumentNullException(nameof(builder));
            builder.RegisterInstance(this);
            foreach (IArgument argument in arguments.Values) argument.Register(builder);
        }

        public void Replace(LifetimeArguments next)
        {
            if (next == null) throw new ArgumentNullException(nameof(next));
            if (ReferenceEquals(this, next)) return;
            if (arguments.Count != next.arguments.Count)
                throw new ArgumentException(SpelsMessage.Format(34, "The factory argument sets differ."), nameof(next));
            foreach (Type argumentType in arguments.Keys)
            {
                if (!next.arguments.ContainsKey(argumentType))
                    throw new ArgumentException(SpelsMessage.Format(35, $"The factory argument {argumentType} is missing."), nameof(next));
            }
            foreach (KeyValuePair<Type, IArgument> argument in arguments) argument.Value.CopyFrom(next.arguments[argument.Key]);
        }

        public void Clear()
        {
            foreach (IArgument argument in arguments.Values) argument.Clear();
        }

        internal interface IArgument
        {
            void Register(IContainerBuilder builder);
            void CopyFrom(IArgument source);
            IArgument Clone();
            void Clear();
        }

        internal sealed class Argument<T> : IArgument
        {
            T value;
            internal Argument(T value) => this.value = value;
            internal T Value
            {
                get => value;
                set => this.value = value;
            }
            public IArgument Clone() => new Argument<T>(value);
            // アクセサーだけをTransientにする。固定のサービスのLifetimeは変更しない。
            public void Register(IContainerBuilder builder) => builder.Register<T>(_ => value, VContainer.Lifetime.Transient);
            public void CopyFrom(IArgument source) => value = ((Argument<T>)source).value;
            public void Clear() => value = default;
        }
    }
}
