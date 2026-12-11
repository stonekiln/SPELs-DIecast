using DIecast.Lifetimes;
using DIecast.Prefabs.Molds;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using DIecast.Scopes.Messages;

namespace DIecast.Editor
{
    static class MoldViewInputBaker
    {
        static readonly Dictionary<Type, bool> editableTypes = new();

        internal static MoldViewInputs[] Build(MoldMetadata metadata, IReadOnlyList<MonoBehaviour> components)
        {
            var previous = metadata.ViewInputs.Where(row => row.Owner).ToDictionary(row => row.Owner);
            var result = new List<MoldViewInputs>();
            foreach (MonoBehaviour component in components)
            {
                if (!component || component is not IViewBindable bindable) continue;
                previous.Remove(component, out MoldViewInputs prior);
                result.Add(Collect(component, bindable, prior));
            }
            if (metadata.ViewInputs.Any(row => !row.Owner && row.Inputs.Count != 0)
                || previous.Values.Any(row => row.Inputs.Count != 0))
                Debug.LogWarning(SpelsMessage.Format(88, "Saved preview inputs were discarded because the components changed."), metadata);
            return result.ToArray();
        }

        static MoldViewInputs Collect(MonoBehaviour component, IViewBindable bindable, MoldViewInputs prior)
        {
            ViewBinding binding;
            try
            {
                binding = bindable.View ?? throw new InvalidOperationException(SpelsMessage.Format(28, "View is null."));
            }
            catch (Exception exception)
            {
                string error = SpelsMessage.Format(89, component.GetType().Name + ".View could not be read. " + exception.Message);
                if (prior?.Error != error) Debug.LogWarning(error, component);
                if (prior != null) return new MoldViewInputs(component, prior.Inputs.ToArray(), error);
                return new MoldViewInputs(component, Array.Empty<MoldViewInput>(), error);
            }

            var description = binding.Describe();
            var inputs = new MoldViewInput[description.Length];
            bool discarded = prior != null && prior.Inputs.Count > description.Length;
            for (int index = 0; index < description.Length; index++)
            {
                ViewBinding.Input input = description[index];
                var oldInput = prior != null && prior.Inputs.Count > index ? prior.Inputs[index] : null;
                MoldViewValue slot = CreateValue(input.Type);
                if (slot == null)
                    throw new BuildFailedException(SpelsMessage.Format(90, component.GetType().Name + "." + input.Name
                        + ": the type " + input.Type.FullName + " cannot be serialized in the Unity Inspector."));

                if (oldInput != null && oldInput.Name == input.Name && oldInput.TypeId == input.Type.AssemblyQualifiedName
                    && oldInput.Slot?.GetType() == slot.GetType())
                {
                    inputs[index] = oldInput;
                }
                else
                {
                    discarded |= oldInput != null;
                    inputs[index] = new MoldViewInput(input.Name, input.Type, slot);
                }
            }
            if (discarded)
                Debug.LogWarning(SpelsMessage.Format(91, "Old preview inputs of " + component.GetType().Name + " were discarded because the argument set changed."), component);
            return new MoldViewInputs(component, inputs);
        }

        internal static MoldViewValue CreateValue(Type type)
        {
            if (type == null || type == typeof(void) || type.ContainsGenericParameters || type.IsByRef || type.IsPointer || type.IsByRefLike)
                return null;
            Type slotType = typeof(MoldViewValue<>).MakeGenericType(type);
            var slot = (MoldViewValue)Activator.CreateInstance(slotType, nonPublic: true);
            return CanEdit(type, slot) ? slot : null;
        }

        static bool CanEdit(Type type, MoldViewValue slot)
        {
            if (editableTypes.TryGetValue(type, out bool editable)) return editable;
            var probe = ScriptableObject.CreateInstance<MoldViewInputProbe>();
            try
            {
                probe.Value = slot;
                using var serialized = new SerializedObject(probe);
                using var value = serialized.FindProperty("Value");
                using var field = value?.FindPropertyRelative("value");
                editable = field != null;
                editableTypes.Add(type, editable);
                return editable;
            }
            finally { UnityEngine.Object.DestroyImmediate(probe); }
        }
    }

    sealed class MoldViewInputProbe : ScriptableObject
    {
        [SerializeReference] internal MoldViewValue Value;
    }
}
