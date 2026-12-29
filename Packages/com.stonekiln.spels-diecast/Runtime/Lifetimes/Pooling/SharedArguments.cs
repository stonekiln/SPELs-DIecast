#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を、中身として使う。
using System;

namespace DIecast.Lifetimes.Pooling
{
    // Factory の呼び出しごとに LifetimeArguments（辞書と入れ物）を作らないよう、束縛時に1つ作って使い回す。
    // 個体には渡さない（LifetimeObject.PrepareCore が複製する）ので、呼び出しが終われば値は残さない。
    // 貸す（Borrow）と戻す（Return）は別の呼び出しにしてある。貸出先の処理を内側で呼ぶ形にすると、
    // 貸出先（登録・使用開始）の呼び出しの段が1つ増えるため。Factory のラムダ自身が try/finally で必ず Return を呼ぶ。
    // 使用中に同じ Factory が再び呼ばれたとき（開始処理の中からの再入）と、使い回せない型の組み合わせのときは、今までどおり新しく作る。
    internal sealed class SharedArguments
    {
        readonly LifetimeArguments arguments = LifetimeArguments.CreateShared();
        bool inUse;

        // 共有の入れ物を貸す。使用中（開始処理からの再入）か、使い回せない型の組み合わせのときは、今までどおり新しく作って貸す。
        internal LifetimeArguments Borrow()
        {
            if (inUse) return LifetimeArguments.Create();
            inUse = true;
            return arguments;
        }

        // 借りた入れ物を戻す。共有の入れ物だけを空にして解除する（新しく作って貸した入れ物のときは、共有の使用中の印を触らない）。
        internal void Return(LifetimeArguments borrowed)
        {
            if (!ReferenceEquals(borrowed, arguments)) return;
            inUse = false;
        }
    }

    internal sealed class SharedArguments<T1>
    {
        readonly LifetimeArguments arguments = LifetimeArguments.CreateShared();
        readonly LifetimeArguments.Argument<T1> slot1;
        readonly bool usable;
        bool inUse;

        internal SharedArguments() => usable = arguments.TryAddSlot(out slot1);

        // 共有の入れ物を貸す。使用中（開始処理からの再入）か、使い回せない型の組み合わせのときは、今までどおり新しく作って貸す。
        internal LifetimeArguments Borrow(T1 argument1)
        {
            if (!usable || inUse) return LifetimeArguments.Create(argument1);
            inUse = true;
            slot1.Value = argument1;
            return arguments;
        }

        // 借りた入れ物を戻す。共有の入れ物だけを空にして解除する（新しく作って貸した入れ物のときは、共有の使用中の印を触らない）。
        internal void Return(LifetimeArguments borrowed)
        {
            if (!ReferenceEquals(borrowed, arguments)) return;
            slot1.Value = default;
            inUse = false;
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

        // 共有の入れ物を貸す。使用中（開始処理からの再入）か、使い回せない型の組み合わせのときは、今までどおり新しく作って貸す。
        internal LifetimeArguments Borrow(T1 argument1, T2 argument2)
        {
            if (!usable || inUse) return LifetimeArguments.Create(argument1, argument2);
            inUse = true;
            slot1.Value = argument1;
            slot2.Value = argument2;
            return arguments;
        }

        // 借りた入れ物を戻す。共有の入れ物だけを空にして解除する（新しく作って貸した入れ物のときは、共有の使用中の印を触らない）。
        internal void Return(LifetimeArguments borrowed)
        {
            if (!ReferenceEquals(borrowed, arguments)) return;
            slot1.Value = default;
            slot2.Value = default;
            inUse = false;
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

        // 共有の入れ物を貸す。使用中（開始処理からの再入）か、使い回せない型の組み合わせのときは、今までどおり新しく作って貸す。
        internal LifetimeArguments Borrow(T1 argument1, T2 argument2, T3 argument3)
        {
            if (!usable || inUse) return LifetimeArguments.Create(argument1, argument2, argument3);
            inUse = true;
            slot1.Value = argument1;
            slot2.Value = argument2;
            slot3.Value = argument3;
            return arguments;
        }

        // 借りた入れ物を戻す。共有の入れ物だけを空にして解除する（新しく作って貸した入れ物のときは、共有の使用中の印を触らない）。
        internal void Return(LifetimeArguments borrowed)
        {
            if (!ReferenceEquals(borrowed, arguments)) return;
            slot1.Value = default;
            slot2.Value = default;
            slot3.Value = default;
            inUse = false;
        }
    }
}
