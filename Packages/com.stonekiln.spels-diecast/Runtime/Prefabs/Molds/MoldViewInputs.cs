#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DIecast.Prefabs.Molds
{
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

    [Serializable]
    internal abstract class MoldViewValue
    {
        internal abstract object Value { get; }
    }

    [Serializable]
    internal sealed class MoldViewValue<T> : MoldViewValue
    {
        [SerializeField] T value = default;

        internal override object Value => value;

        internal MoldViewValue() { }
        internal MoldViewValue(T value) => this.value = value;
    }
}
#endif
