#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を、中身として使う。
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
using DIecast.Scopes.Messages;

namespace DIecast.Editor
{
    static class MoldArgumentBaker
    {
        internal static Type[] ReadDeclaration(MoldMetadata metadata, string location)
        {
            if (!metadata || string.IsNullOrEmpty(metadata.ScopeTypeName)) return null;
            Type scope = metadata.ScopeType;
            if (scope == null || !typeof(LifetimeObject).IsAssignableFrom(scope) || scope.IsAbstract || scope.ContainsGenericParameters)
                throw new BuildFailedException(SpelsMessage.Format(6, location + ": Set a concrete, non-generic LifetimeObject subclass as the scope type: " + metadata.ScopeTypeName));

            var types = new List<Type>();
            foreach (MoldArgumentAttribute declaration in scope.GetCustomAttributes<MoldArgumentAttribute>(inherit: true))
            {
                Type type = declaration.Type;
                if (type == typeof(LifetimeArguments) || type == typeof(LifecycleEventHub))
                    throw new BuildFailedException(SpelsMessage.Format(32, location + ": A type managed by SPELs-DIecast cannot be a Mold argument: " + type.FullName));
                if (type == null)
                    throw new BuildFailedException(SpelsMessage.Format(36, location + ": A Mold argument type is null."));
                if (types.Contains(type))
                    throw new BuildFailedException(SpelsMessage.Format(33, location + ": The same Mold argument type is declared more than once: " + type.FullName));
                types.Add(type);
            }
            return types.ToArray();
        }

        // スロットは、Inspector で入力できる型（Unity がシリアライズできる型）にだけ作る。
        // Factory で生成するだけの Mold は、Entity のような実行時の型を引数にできるので、宣言には制限をかけない。
        internal static bool CanHoldValue(Type type) => MoldViewInputBaker.CreateValue(type) != null;

        // 引数を入力できるのは、シーンに置いた Mold だけ。Factory で生成する Mold は Spawn の引数だけを使うので、
        // Prefab の資産側（clearAssigned）は型の宣言だけを持たせ、入力済みの印は付けない。
        // 印が残っていると、置いた Mold が Prefab の値を引き継いで入力済みに見えてしまう。
        internal static void BakeSlots(MoldMetadata metadata, Type[] declaration, bool clearAssigned = false)
        {
            var previous = metadata.ArgumentSlots;
            MoldArgumentSlot[] slots = (declaration ?? Array.Empty<Type>()).Where(CanHoldValue).Select(type =>
            {
                Type slotType = typeof(MoldViewValue<>).MakeGenericType(type);
                return previous.FirstOrDefault(slot => slot?.TypeId == type.AssemblyQualifiedName && slot.Slot?.GetType() == slotType)
                    ?? new MoldArgumentSlot(type, MoldViewInputBaker.CreateValue(type));
            }).ToArray();
            if (clearAssigned)
            {
                foreach (MoldArgumentSlot slot in slots)
                    slot.EditorClearAssigned();
            }
            metadata.EditorSetArgumentSlots(slots);
        }

        // 置いた Mold は引数をシーンに保存するので、Unity でシリアライズできない型の引数を持つ Mold は置けない。
        // Factory で生成するだけの Mold は Spawn の引数を使うので、同じ型でも問題ない（その区別はここでは行わない）。
        static Type FindRuntimeOnly(Type[] declaration) => declaration?.FirstOrDefault(type => !CanHoldValue(type));

        static string RuntimeOnlyReason(Type type)
            => SpelsMessage.Format(58, "The argument " + type.FullName + " cannot be serialized by Unity, so this Mold cannot be placed in a scene. Spawn it from a Factory instead.");

        /// <summary>
        /// 置く前・置いた直後に知らせるための診断。Play やビルドの検査（ValidatePlaced）と同じ理由を、例外にせず文字列で返す。
        /// 問題が無ければ null。宣言そのものが不正なときは declarationInvalid が true（Prefab の事前生成も同じ理由で止まる）。
        /// </summary>
        internal static string DiagnoseRuntimeOnly(MoldMetadata metadata, out bool declarationInvalid)
        {
            declarationInvalid = false;
            // 結果はスコープ型名と、メッセージに入る名前だけで決まる（ReadDeclaration が読むのはこの2つと型の属性）。
            // 階層の変更のたびに全 Mold へ呼ばれるので、同じ組み合わせは覚えておく。型の定義が変わるのはコンパイルのときで、
            // そのときドメインが読み直されて消える。
            if (!metadata) return null;
            (string, string) key = (metadata.ScopeTypeName, metadata.name);
            if (diagnoses.TryGetValue(key, out Diagnosis cached))
            {
                declarationInvalid = cached.DeclarationInvalid;
                return cached.Reason;
            }
            string reason;
            try
            {
                Type runtimeOnly = FindRuntimeOnly(ReadDeclaration(metadata, metadata.name));
                reason = runtimeOnly == null ? null : RuntimeOnlyReason(runtimeOnly);
            }
            catch (BuildFailedException exception)
            {
                declarationInvalid = true;
                reason = exception.Message;
            }
            diagnoses[key] = new Diagnosis(reason, declarationInvalid);
            return reason;
        }

        readonly struct Diagnosis
        {
            internal readonly string Reason;
            internal readonly bool DeclarationInvalid;
            internal Diagnosis(string reason, bool declarationInvalid) { Reason = reason; DeclarationInvalid = declarationInvalid; }
        }

        static readonly Dictionary<(string, string), Diagnosis> diagnoses = new();

        internal static void ValidatePlaced(MoldMetadata metadata, string location, string moldAssetPath)
        {
            // PrefabRoot 配下の Prefab には MoldMetadata が自動で付く。無いのは Bake 前の状態で、スコープ型の未設定とは別の原因。
            if (!metadata)
                throw new BuildFailedException(SpelsMessage.Format(10, location + ": " + moldAssetPath + " has no MoldMetadata. Bake the Mold in the Editor."));
            Type[] declaration = ReadDeclaration(metadata, location);
            if (declaration == null)
                throw new BuildFailedException(SpelsMessage.Format(4, location + ": The scope type of the placed Mold is not set."));
            if (!metadata.IsBaked)
                throw new BuildFailedException(SpelsMessage.Format(1, location + ": The Mold has not been baked. In the Editor, run SPELs-DIecast > Rebuild open scenes."));
            Type runtimeOnly = FindRuntimeOnly(declaration);
            if (runtimeOnly != null)
                throw new BuildFailedException(location + ": " + RuntimeOnlyReason(runtimeOnly));
            if (metadata.ArgumentSlots.Count != declaration.Length)
                throw new BuildFailedException(SpelsMessage.Format(11, location + ": The argument slots of the placed Mold do not match its declaration. Rebuild the Prefab and check the scene overrides."));

            foreach (Type type in declaration)
            {
                Type slotType = typeof(MoldViewValue<>).MakeGenericType(type);
                if (!metadata.ArgumentSlots.Any(slot => slot?.TypeId == type.AssemblyQualifiedName && slot.Slot?.GetType() == slotType && slot.IsAssigned))
                    throw new BuildFailedException(SpelsMessage.Format(12, location + ": The argument " + type.FullName + " of the placed Mold has not been filled in."));
            }
        }
    }
}
