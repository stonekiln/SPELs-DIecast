using System;
#if UNITY_EDITOR
using System.Collections.Generic;
using DIecast.Scopes.Messages;
#endif

namespace DIecast.Lifetimes
{
    /// <summary>表示に使う値の取得と、値から表示を更新する処理をまとめて定義する。</summary>
    public interface IViewBindable
    {
        ViewBinding View { get; }
    }

    /// <summary>実行時と Editor プレビューで描画処理を共有する。</summary>
    public abstract class ViewBinding
    {
        internal Action Updated { get; }

        ViewBinding(Action updated) => Updated = updated;

        public static ViewBinding Of<T1>(Func<T1> source, Action<T1> update, Action updated = null)
            => new Binding<T1>(source, update, updated);

        public static ViewBinding Of<T1, T2>(Func<T1> source1, Func<T2> source2, Action<T1, T2> update, Action updated = null)
            => new Binding<T1, T2>(source1, source2, update, updated);

        public static ViewBinding Of<T1, T2, T3>(Func<T1> source1, Func<T2> source2, Func<T3> source3, Action<T1, T2, T3> update, Action updated = null)
            => new Binding<T1, T2, T3>(source1, source2, source3, update, updated);

        internal abstract void ApplyFromSource();

#if UNITY_EDITOR
        internal readonly struct Input
        {
            internal string Name { get; }
            internal Type Type { get; }

            internal Input(string name, Type type)
            {
                Name = name;
                Type = type;
            }
        }

        internal abstract Input[] Describe();
        internal abstract void ApplyPreview(IReadOnlyList<object> values);

        static Input[] DescribeInputs(Delegate update, params Type[] types)
        {
            var parameters = update.Method.GetParameters();
            int first = parameters.Length - types.Length;
            Input[] inputs = new Input[types.Length];
            for (int index = 0; index < inputs.Length; index++)
            {
                string name = first >= 0 ? parameters[first + index].Name : null;
                inputs[index] = new Input(name ?? $"value{index + 1}", types[index]);
            }
            return inputs;
        }

        static void RequireCount(IReadOnlyList<object> values, int count)
        {
            if (values == null) throw new ArgumentNullException(nameof(values));
            if (values.Count != count) throw new ArgumentException(SpelsMessage.Format(31, $"Exactly {count} view input(s) are required."), nameof(values));
        }
#endif

        sealed class Binding<T1> : ViewBinding
        {
            readonly Func<T1> source;
            readonly Action<T1> update;

            internal Binding(Func<T1> source, Action<T1> update, Action updated)
                : base(updated)
            {
                this.source = source ?? throw new ArgumentNullException(nameof(source));
                this.update = update ?? throw new ArgumentNullException(nameof(update));
            }

            internal override void ApplyFromSource() => update(source());

#if UNITY_EDITOR
            internal override Input[] Describe() => DescribeInputs(update, typeof(T1));

            internal override void ApplyPreview(IReadOnlyList<object> values)
            {
                RequireCount(values, 1);
                update((T1)values[0]);
            }
#endif
        }

        sealed class Binding<T1, T2> : ViewBinding
        {
            readonly Func<T1> source1;
            readonly Func<T2> source2;
            readonly Action<T1, T2> update;

            internal Binding(Func<T1> source1, Func<T2> source2, Action<T1, T2> update, Action updated)
                : base(updated)
            {
                this.source1 = source1 ?? throw new ArgumentNullException(nameof(source1));
                this.source2 = source2 ?? throw new ArgumentNullException(nameof(source2));
                this.update = update ?? throw new ArgumentNullException(nameof(update));
            }

            internal override void ApplyFromSource() => update(source1(), source2());

#if UNITY_EDITOR
            internal override Input[] Describe() => DescribeInputs(update, typeof(T1), typeof(T2));

            internal override void ApplyPreview(IReadOnlyList<object> values)
            {
                RequireCount(values, 2);
                update((T1)values[0], (T2)values[1]);
            }
#endif
        }

        sealed class Binding<T1, T2, T3> : ViewBinding
        {
            readonly Func<T1> source1;
            readonly Func<T2> source2;
            readonly Func<T3> source3;
            readonly Action<T1, T2, T3> update;

            internal Binding(Func<T1> source1, Func<T2> source2, Func<T3> source3, Action<T1, T2, T3> update, Action updated)
                : base(updated)
            {
                this.source1 = source1 ?? throw new ArgumentNullException(nameof(source1));
                this.source2 = source2 ?? throw new ArgumentNullException(nameof(source2));
                this.source3 = source3 ?? throw new ArgumentNullException(nameof(source3));
                this.update = update ?? throw new ArgumentNullException(nameof(update));
            }

            internal override void ApplyFromSource() => update(source1(), source2(), source3());

#if UNITY_EDITOR
            internal override Input[] Describe() => DescribeInputs(update, typeof(T1), typeof(T2), typeof(T3));

            internal override void ApplyPreview(IReadOnlyList<object> values)
            {
                RequireCount(values, 3);
                update((T1)values[0], (T2)values[1], (T3)values[2]);
            }
#endif
        }
    }
}
