using System;
using VContainer;

namespace DIecast.Lifetimes.Pooling
{
    // Factory の呼び出しごとに LifetimeArguments（辞書と入れ物）を作らないよう、束縛時に1つ作って使い回す。
    // 個体には渡さない（LifetimeObject.PrepareCore が複製する）ので、呼び出しが終われば値は残さない。
    // 使用中に同じ Factory が再び呼ばれたとき（開始処理の中からの再入）と、使い回せない型の組み合わせのときは、今までどおり新しく作る。
    internal sealed class SharedArguments
    {
        readonly LifetimeArguments arguments = LifetimeArguments.CreateShared();
        bool inUse;

        internal IObjectResolver Acquire(Func<LifetimeArguments, IObjectResolver> acquire)
        {
            if (inUse) return acquire(LifetimeArguments.Create());
            inUse = true;
            try { return acquire(arguments); }
            finally { inUse = false; }
        }
    }

    internal sealed class SharedArguments<T1>
    {
        readonly LifetimeArguments arguments = LifetimeArguments.CreateShared();
        readonly LifetimeArguments.Argument<T1> slot1;
        readonly bool usable;
        bool inUse;

        internal SharedArguments() => usable = arguments.TryAddSlot(out slot1);

        internal IObjectResolver Acquire(Func<LifetimeArguments, IObjectResolver> acquire, T1 argument1)
        {
            if (!usable || inUse) return acquire(LifetimeArguments.Create(argument1));
            inUse = true;
            try
            {
                slot1.Value = argument1;
                return acquire(arguments);
            }
            finally
            {
                slot1.Value = default;
                inUse = false;
            }
        }
    }

    internal sealed class SharedArguments<T1, T2>
    {
        readonly LifetimeArguments arguments = LifetimeArguments.CreateShared();
        readonly LifetimeArguments.Argument<T1> slot1;
        readonly LifetimeArguments.Argument<T2> slot2;
        readonly bool usable;
        bool inUse;

        internal SharedArguments() => usable = arguments.TryAddSlot(out slot1) && arguments.TryAddSlot(out slot2);

        internal IObjectResolver Acquire(Func<LifetimeArguments, IObjectResolver> acquire, T1 argument1, T2 argument2)
        {
            if (!usable || inUse) return acquire(LifetimeArguments.Create(argument1, argument2));
            inUse = true;
            try
            {
                slot1.Value = argument1;
                slot2.Value = argument2;
                return acquire(arguments);
            }
            finally
            {
                slot1.Value = default;
                slot2.Value = default;
                inUse = false;
            }
        }
    }

    internal sealed class SharedArguments<T1, T2, T3>
    {
        readonly LifetimeArguments arguments = LifetimeArguments.CreateShared();
        readonly LifetimeArguments.Argument<T1> slot1;
        readonly LifetimeArguments.Argument<T2> slot2;
        readonly LifetimeArguments.Argument<T3> slot3;
        readonly bool usable;
        bool inUse;

        internal SharedArguments()
            => usable = arguments.TryAddSlot(out slot1) && arguments.TryAddSlot(out slot2) && arguments.TryAddSlot(out slot3);

        internal IObjectResolver Acquire(Func<LifetimeArguments, IObjectResolver> acquire, T1 argument1, T2 argument2, T3 argument3)
        {
            if (!usable || inUse) return acquire(LifetimeArguments.Create(argument1, argument2, argument3));
            inUse = true;
            try
            {
                slot1.Value = argument1;
                slot2.Value = argument2;
                slot3.Value = argument3;
                return acquire(arguments);
            }
            finally
            {
                slot1.Value = default;
                slot2.Value = default;
                slot3.Value = default;
                inUse = false;
            }
        }
    }
}
