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
                if (type == null)
                    throw new BuildFailedException(location + ": Mold 引数の型が null です。");
                if (types.Contains(type))
                    throw new BuildFailedException(location + ": 同じ Mold 引数型が複数宣言されています: " + type.FullName);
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
            => "引数 " + type.FullName + " は Unity でシリアライズできないので、この Mold はシーンに置けません。Factory で生成してください。";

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
                throw new BuildFailedException(location + ": " + moldAssetPath + " に MoldMetadata が付いていません。Mold の事前生成を Editor で実行してください。");
            Type[] declaration = ReadDeclaration(metadata, location);
            if (declaration == null)
                throw new BuildFailedException(location + ": 配置した Mold のスコープ型が未設定です。");
            if (!metadata.IsBaked)
                throw new BuildFailedException(location + ": Mold の事前生成情報を Editor で再生成してください。");
            Type runtimeOnly = FindRuntimeOnly(declaration);
            if (runtimeOnly != null)
                throw new BuildFailedException(location + ": " + RuntimeOnlyReason(runtimeOnly));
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
