using DIecast.Lifetimes;
using DIecast.Lifetimes.Lifecycle;
using DIecast.Scopes;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DIecast.Prefabs.Molds
{
    [Serializable]
    public sealed class FactoryBinding
    {
        [SerializeField] MonoBehaviour owner;
        [SerializeField] string fieldName;
        [SerializeField] string factoryType;
        [SerializeField] string path;
        public MonoBehaviour Owner => owner;
        public string FieldName => fieldName;
        public string FactoryType => factoryType;
        public string Path => path;
#if UNITY_EDITOR
        [SerializeField] string ownerName;
        public string OwnerName => ownerName;
#endif

        public FactoryBinding(MonoBehaviour owner, string fieldName, string factoryType, string path)
        {
            this.owner = owner;
            this.fieldName = fieldName;
            this.factoryType = factoryType;
            this.path = path;
#if UNITY_EDITOR
            ownerName = owner ? owner.GetType().Name : string.Empty;
#endif
        }
    }

    [DisallowMultipleComponent]
    public sealed class MoldMetadata : MonoBehaviour
    {
        const int CurrentFormat = 5;
        [SerializeField, HideInInspector] int format;
        [SerializeField, HideInInspector] MonoBehaviour[] components = Array.Empty<MonoBehaviour>();
        [SerializeField, HideInInspector] MonoBehaviour[] spawners = Array.Empty<MonoBehaviour>();
        [SerializeField, HideInInspector] MonoBehaviour[] injectables = Array.Empty<MonoBehaviour>();
        [SerializeField, HideInInspector] MonoBehaviour[] views = Array.Empty<MonoBehaviour>();
        [SerializeField, HideInInspector] MonoBehaviour[] subscribers = Array.Empty<MonoBehaviour>();
        [SerializeField, HideInInspector] MonoBehaviour[] releasables = Array.Empty<MonoBehaviour>();
        [SerializeField, HideInInspector] FactoryBinding[] bindings = Array.Empty<FactoryBinding>();
        [SerializeField, HideInInspector] string scopeTypeName = string.Empty;
        [SerializeField, HideInInspector] MoldArgumentSlot[] argumentSlots = Array.Empty<MoldArgumentSlot>();
        [SerializeField, HideInInspector] MoldPlacement[] placedMolds = Array.Empty<MoldPlacement>();
        LifecycleParticipants participants;
        // Type.GetType は文字列の解決で割り当てるので、型名が変わらない間は解決結果を持つ。Inspector で型名を変えたときは名前の比較で解決し直す。
        [NonSerialized] Type resolvedScopeType;
        [NonSerialized] string resolvedScopeTypeName;
        public IReadOnlyList<MonoBehaviour> Components => components;
        public IReadOnlyList<MonoBehaviour> Spawners => spawners;
        public IReadOnlyList<FactoryBinding> Bindings => bindings;
        public bool IsBaked => format == CurrentFormat;
        internal string ScopeTypeName => scopeTypeName;
        internal Type ScopeType
        {
            get
            {
                if (string.IsNullOrEmpty(scopeTypeName)) return null;
                if (resolvedScopeType == null || resolvedScopeTypeName != scopeTypeName)
                {
                    resolvedScopeType = Type.GetType(scopeTypeName, throwOnError: false);
                    resolvedScopeTypeName = scopeTypeName;
                }
                return resolvedScopeType;
            }
        }
        internal IReadOnlyList<MoldArgumentSlot> ArgumentSlots => argumentSlots;
        internal IReadOnlyList<MoldPlacement> PlacedMolds => placedMolds;
        internal LifecycleParticipants Participants => participants ??= new(
            CastAll<IInjectable>(injectables),
            LifecycleParticipants.CreateViews(views), CastAll<IUsageSubscriber>(subscribers),
            CastAll<IReleasable>(releasables));
        // Cast<T>().ToArray() と同じ結果（型が合わなければ InvalidCastException）を、長さを決めた配列へ直接写して得る。
        static T[] CastAll<T>(MonoBehaviour[] source)
        {
            T[] result = new T[source.Length];
            for (int index = 0; index < source.Length; index++) result[index] = (T)(object)source[index];
            return result;
        }
        internal FactoryBinding Select(MonoBehaviour owner, Type factoryType, string fieldName)
        {
            if (!IsBaked) throw new InvalidOperationException("Moldの事前生成情報がありません。Editorで再生成してください。");
            FactoryBinding match = null;
            string factoryTypeName = factoryType.AssemblyQualifiedName;
            foreach (FactoryBinding binding in bindings)
            {
                if (binding.Owner == owner && binding.FactoryType == factoryTypeName && (fieldName == null || binding.FieldName == fieldName))
                {
                    if (match != null) throw new InvalidOperationException(owner.GetType().Name + ": 同型Factoryが複数あります。Inject(out factory, nameof(factory))で指定してください。");
                    match = binding;
                }
            }
            return match ?? throw new InvalidOperationException(owner.GetType().Name + ": Factory対応表がありません。Mold属性と再生成を確認してください。");
        }
#if UNITY_EDITOR
        // 実行時の参照と同じ順序で保存し、参照先のスクリプトを失っても名前を表示する。
        [SerializeField, HideInInspector] ComponentInfo[] editorComponents = Array.Empty<ComponentInfo>();
        [SerializeField, HideInInspector] MoldViewInputs[] viewInputs = Array.Empty<MoldViewInputs>();
        public IReadOnlyList<ComponentInfo> EditorComponents => editorComponents;
        internal IReadOnlyList<MoldViewInputs> ViewInputs => viewInputs;

        public void EditorBake(MonoBehaviour[] targets, FactoryBinding[] factoryBindings)
            => EditorBake(targets, factoryBindings, viewInputs);

        internal void EditorBake(MonoBehaviour[] targets, FactoryBinding[] factoryBindings, MoldViewInputs[] previewInputs,
            MoldPlacement[] placements = null)
        {
            editorComponents = targets.Select(component => new ComponentInfo(component)).ToArray();
            components = targets;
            spawners = targets.Where(c => c is ILifetimeSpawner).ToArray();
            injectables = targets.Where(c => c is IInjectable).ToArray();
            views = targets.Where(c => c is IViewUpdatable || c is IViewBindable).ToArray();
            subscribers = targets.Where(c => c is IUsageSubscriber).ToArray();
            releasables = targets.Where(c => c is IReleasable).ToArray();
            bindings = factoryBindings;
            viewInputs = previewInputs;
            placedMolds = placements ?? Array.Empty<MoldPlacement>();
            format = CurrentFormat;
            participants = null;
        }

        internal void EditorSetArgumentSlots(MoldArgumentSlot[] slots) => argumentSlots = slots;

        // 型の検証は Baker が行う。ここでは名前だけを保存し、Inspector・テストが同じ入口を使えるようにする。
        internal void EditorSetScopeType(Type scope) => scopeTypeName = scope?.AssemblyQualifiedName ?? string.Empty;

        [Serializable]
        public sealed class ComponentInfo
        {
            [SerializeField] string name;
            [SerializeField] InterfaceInfo[] interfaces;

            public string Name => name;
            public IReadOnlyList<InterfaceInfo> Interfaces => interfaces;

            internal ComponentInfo(MonoBehaviour component)
            {
                Type componentType = component ? component.GetType() : null;
                name = componentType?.Name ?? string.Empty;
                interfaces = componentType == null ? Array.Empty<InterfaceInfo>() : componentType.GetInterfaces()
                    .Where(contract => contract.Namespace?.StartsWith("DIecast.", StringComparison.Ordinal) == true)
                    .OrderBy(contract => contract.FullName, StringComparer.Ordinal)
                    .Select(contract => new InterfaceInfo(contract)).ToArray();
            }
        }

        [Serializable]
        public sealed class InterfaceInfo
        {
            [SerializeField] string name;
            [SerializeField] string typeId;
            [SerializeField] string[] details;

            public string Name => name;
            public string TypeId => typeId;
            public IReadOnlyList<string> Details => details;

            internal InterfaceInfo(Type contract, string[] details = null)
            {
                name = contract.Name;
                typeId = contract.AssemblyQualifiedName;
                this.details = details ?? Array.Empty<string>();
            }
        }
#endif
    }

    [Serializable]
    internal sealed class MoldPlacement
    {
        [SerializeField] MoldMetadata metadata;
        [SerializeField] MoldMetadata parent;

        internal MoldMetadata Metadata => metadata;
        internal MoldMetadata Parent => parent;

        internal MoldPlacement(MoldMetadata metadata, MoldMetadata parent)
        {
            this.metadata = metadata;
            this.parent = parent;
        }
    }
}
