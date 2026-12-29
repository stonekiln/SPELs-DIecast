#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を、中身として使う。
using DIecast.Lifetimes.Pooling;
using System;
#if UNITY_EDITOR
using System.Collections.Generic;
#endif
using UnityEngine;

namespace DIecast.Prefabs.Molds
{
#if UNITY_EDITOR
    [Serializable]
    internal sealed class MoldViewInputs
    {
        [SerializeField] MonoBehaviour owner;
        [SerializeField] MoldViewInput[] inputs;
        [SerializeField] string error;

        internal MonoBehaviour Owner => owner;
        internal IReadOnlyList<MoldViewInput> Inputs => inputs;
        internal string Error => error;

        internal MoldViewInputs(MonoBehaviour owner, MoldViewInput[] inputs, string error = "")
        {
            this.owner = owner;
            this.inputs = inputs;
            this.error = error;
        }
    }

    [Serializable]
    internal sealed class MoldViewInput
    {
        [SerializeField] string name;
        [SerializeField] string typeId;
        [SerializeField] string typeName;
        [SerializeReference] MoldViewValue slot;

        internal string Name => name;
        internal string TypeId => typeId;
        internal string TypeName => typeName;
        internal MoldViewValue Slot => slot;

        internal MoldViewInput(string name, Type type, MoldViewValue slot)
        {
            this.name = name;
            typeId = type.AssemblyQualifiedName;
            typeName = type.Name;
            this.slot = slot;
        }
    }
#endif

    [Serializable]
    internal sealed class MoldArgumentSlot
    {
        [SerializeField] string typeId;
        [SerializeReference] MoldViewValue slot;
        [SerializeField] bool assigned = false;

        internal string TypeId => typeId;
        internal MoldViewValue Slot => slot;
        internal object Value => slot?.Value;
        // 0 や false を明示的に入力した場合も、未入力と区別する。
        internal bool IsAssigned => assigned && Value != null && (Value is not UnityEngine.Object reference || reference);

        internal MoldArgumentSlot(Type type, MoldViewValue slot)
        {
            typeId = type.AssemblyQualifiedName;
            this.slot = slot;
        }

        // Prefab の資産側では入力済みにしない。置いた Mold が Prefab の値を引き継いで入力済みになるのを防ぐ。
        internal void EditorClearAssigned() => assigned = false;
    }

    [Serializable]
    internal abstract class MoldViewValue
    {
        internal abstract object Value { get; }
        internal abstract void AddArgumentTo(LifetimeArguments arguments);
    }

    [Serializable]
    internal sealed class MoldViewValue<T> : MoldViewValue
    {
        [SerializeField] T value = default;

        internal override object Value => value;
        internal override void AddArgumentTo(LifetimeArguments arguments) => arguments.Add(value);

        internal MoldViewValue() { }
        internal MoldViewValue(T value) => this.value = value;
    }
}
