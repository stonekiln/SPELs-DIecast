using DIecast.Lifetimes;
using DIecast.Lifetimes.Pooling;
using DIecast.Prefabs;
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor.Build;

namespace DIecast.Editor
{
    static class MoldArgumentBaker
    {
        internal static Type[] ReadDeclaration(MoldMetadata metadata, string location)
        {
            if (!metadata || string.IsNullOrEmpty(metadata.ScopeTypeName)) return null;
            Type scope = metadata.ScopeType;
            if (scope == null || !typeof(LifetimeObject).IsAssignableFrom(scope) || scope.IsAbstract || scope.ContainsGenericParameters)
                throw new BuildFailedException(location + ": スコープ型に生成可能な LifetimeObject の派生型を設定してください: " + metadata.ScopeTypeName);

            var types = new List<Type>();
            foreach (MoldArgumentAttribute declaration in scope.GetCustomAttributes<MoldArgumentAttribute>(inherit: true))
            {
                Type type = declaration.Type;
                if (type == typeof(LifetimeArguments) || type == typeof(LifecycleEventHub))
                    throw new BuildFailedException(location + ": SPELs-DIecast 管理用の型を Mold 引数にできません: " + type.FullName);
                if (MoldViewInputBaker.CreateValue(type) == null)
                    throw new BuildFailedException(location + ": Mold 引数の型 " + (type?.FullName ?? "(null)") + " は Unity でシリアライズできません。");
                if (types.Contains(type))
                    throw new BuildFailedException(location + ": 同じ Mold 引数型が複数宣言されています: " + type.FullName);
                types.Add(type);
            }
            return types.ToArray();
        }

        internal static void BakeSlots(MoldMetadata metadata, Type[] declaration)
        {
            var previous = metadata.ArgumentSlots;
            MoldArgumentSlot[] slots = (declaration ?? Array.Empty<Type>()).Select(type =>
            {
                Type slotType = typeof(MoldViewValue<>).MakeGenericType(type);
                return previous.FirstOrDefault(slot => slot?.TypeId == type.AssemblyQualifiedName && slot.Slot?.GetType() == slotType)
                    ?? new MoldArgumentSlot(type, MoldViewInputBaker.CreateValue(type));
            }).ToArray();
            metadata.EditorSetArgumentSlots(slots);
        }

        internal static void ValidatePlaced(MoldMetadata metadata, string location)
        {
            Type[] declaration = ReadDeclaration(metadata, location);
            if (declaration == null)
                throw new BuildFailedException(location + ": 配置した Mold のスコープ型が未設定です。");
            if (!metadata.IsBaked)
                throw new BuildFailedException(location + ": Mold の事前生成情報を Editor で再生成してください。");
            if (metadata.ArgumentSlots.Count != declaration.Length)
                throw new BuildFailedException(location + ": 配置した Mold の引数スロットが宣言と一致しません。Prefab の再生成とシーン側の上書きを確認してください。");

            foreach (Type type in declaration)
            {
                Type slotType = typeof(MoldViewValue<>).MakeGenericType(type);
                if (!metadata.ArgumentSlots.Any(slot => slot?.TypeId == type.AssemblyQualifiedName && slot.Slot?.GetType() == slotType && slot.IsAssigned))
                    throw new BuildFailedException(location + ": 配置した Mold の引数 " + type.FullName + " が未入力です。");
            }
        }
    }
}
