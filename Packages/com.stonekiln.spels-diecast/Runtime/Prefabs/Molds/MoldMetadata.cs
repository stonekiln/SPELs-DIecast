#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を、中身として使う。
using DIecast.Lifetimes;
using DIecast.Lifetimes.Lifecycle;
using DIecast.Scopes;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DIecast.Scopes.Messages;

namespace DIecast.Prefabs.Molds
{
    [Obsolete("It is internal data of baked Molds. Read ai/index.json (AI output) instead. FactoryBinding becomes internal in 2.0.0.")]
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
        const int CurrentFormat = 6;
        [SerializeField, HideInInspector] int format;
        [SerializeField, HideInInspector] MonoBehaviour[] components = Array.Empty<MonoBehaviour>();
        [SerializeField, HideInInspector] MonoBehaviour[] spawners = Array.Empty<MonoBehaviour>();
        [SerializeField, HideInInspector] MonoBehaviour[] injectables = Array.Empty<MonoBehaviour>();
        [SerializeField, HideInInspector] MonoBehaviour[] views = Array.Empty<MonoBehaviour>();
        [SerializeField, HideInInspector] MonoBehaviour[] subscribers = Array.Empty<MonoBehaviour>();
        [SerializeField, HideInInspector] MonoBehaviour[] releasables = Array.Empty<MonoBehaviour>();
        // 自動登録の対象の、components の中の番号。
        [SerializeField, HideInInspector] int[] autoComponents = Array.Empty<int>();
        [SerializeField, HideInInspector] FactoryBinding[] bindings = Array.Empty<FactoryBinding>();
        [SerializeField, HideInInspector] string scopeTypeName = string.Empty;
        [SerializeField, HideInInspector] MoldArgumentSlot[] argumentSlots = Array.Empty<MoldArgumentSlot>();
        [SerializeField, HideInInspector] MoldPlacement[] placedMolds = Array.Empty<MoldPlacement>();
        // true の Mold は、生成した個体もルートにスコープを付ける（配置した Mold と同じ形）。既定は、スコープ用の GameObject を別に作る従来の形。
        // Bake はこの値を変えない。
        [SerializeField, HideInInspector] bool rootIsScope;
        LifecycleParticipants participants;
        // Type.GetType は文字列の解決で割り当てるので、型名が変わらない間は解決結果を持つ。Inspector で型名を変えたときは名前の比較で解決し直す。
        [NonSerialized] Type resolvedScopeType;
        [NonSerialized] string resolvedScopeTypeName;
        // 読み取り専用の窓は、配列ごとに1回だけ作る（配列を IReadOnlyList のまま返すと、キャストで差し替えられる）。
        [NonSerialized] MonoBehaviour[] viewedComponents;
        [NonSerialized] IReadOnlyList<MonoBehaviour> componentsView;
        [NonSerialized] MonoBehaviour[] viewedSpawners;
        [NonSerialized] IReadOnlyList<MonoBehaviour> spawnersView;
        [NonSerialized] FactoryBinding[] viewedBindings;
        [NonSerialized] IReadOnlyList<FactoryBinding> bindingsView;
        public IReadOnlyList<MonoBehaviour> Components => ReadOnlyViews.Of(components, ref viewedComponents, ref componentsView);
        public IReadOnlyList<MonoBehaviour> Spawners => ReadOnlyViews.Of(spawners, ref viewedSpawners, ref spawnersView);
        [Obsolete("Read ai/index.json (AI output) instead. Bindings becomes internal in 2.0.0.")]
        public IReadOnlyList<FactoryBinding> Bindings => ReadOnlyViews.Of(bindings, ref viewedBindings, ref bindingsView);
        // パッケージ内の使用ごとの経路は、窓を介さず配列を直接読む（列挙子の割り当てと間接呼び出しを増やさない）。
        internal MonoBehaviour[] ComponentArray => components;
        internal MonoBehaviour[] SpawnerArray => spawners;
        internal int[] AutoComponentArray => autoComponents;
        public bool IsBaked => format == CurrentFormat;
        internal bool RootIsScope => rootIsScope;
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
            if (!IsBaked) throw new InvalidOperationException(SpelsMessage.Format(1, "The Mold has not been baked. In the Editor, run SPELs-DIecast > Rebuild open scenes."));
            FactoryBinding match = null;
            string factoryTypeName = factoryType.AssemblyQualifiedName;
            foreach (FactoryBinding binding in bindings)
            {
                if (binding.Owner == owner && binding.FactoryType == factoryTypeName && (fieldName == null || binding.FieldName == fieldName))
                {
                    if (match != null) throw new InvalidOperationException(SpelsMessage.Format(7, owner.GetType().Name + ": There are several Factories of the same type. Select one with Inject(out factory, nameof(factory))."
                        + " Fields: " + match.FieldName + ", " + binding.FieldName + "."));
                    match = binding;
                }
            }
            return match ?? throw new InvalidOperationException(SpelsMessage.Format(8, owner.GetType().Name + ": No factory binding was found. Check the Mold attribute and rebuild."));
        }
        // テストの補助（ComponentTestHost）も使うので、Player にも含める。
        internal static bool IsAutoRegistrable(MonoBehaviour component)
            => component is IInjectable or IViewUpdatable or IViewBindable or IUsageSubscriber or IReleasable or ILifetimeSpawner
                or IAutoRegisteredComponent;

#if UNITY_EDITOR
        // 実行時の参照と同じ順序で保存し、参照先のスクリプトを失っても名前を表示する。
        [SerializeField, HideInInspector] ComponentInfo[] editorComponents = Array.Empty<ComponentInfo>();
        [SerializeField, HideInInspector] MoldViewInputs[] viewInputs = Array.Empty<MoldViewInputs>();
        [NonSerialized] ComponentInfo[] viewedEditorComponents;
        [NonSerialized] IReadOnlyList<ComponentInfo> editorComponentsView;
        public IReadOnlyList<ComponentInfo> EditorComponents => ReadOnlyViews.Of(editorComponents, ref viewedEditorComponents, ref editorComponentsView);
        internal IReadOnlyList<MoldViewInputs> ViewInputs => viewInputs;

        [Obsolete("Use DIecast.Editor.MoldAuthoring to create and bake Molds. EditorBake becomes internal in 2.0.0.")]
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
            autoComponents = AutoRegistrable(targets);
            bindings = factoryBindings;
            viewInputs = previewInputs;
            placedMolds = placements ?? Array.Empty<MoldPlacement>();
            format = CurrentFormat;
            participants = null;
        }

        // テストの補助が、部品を持たない親スコープを作るためのデータ。
        internal void InitializeEmpty() => format = CurrentFormat;

        // 同じ型が2つ以上ある部品は、どれを解決するか決められないので、自動登録しない。
        static int[] AutoRegistrable(MonoBehaviour[] targets)
        {
            HashSet<Type> duplicated = new(targets.Where(IsAutoRegistrable).GroupBy(component => component.GetType())
                .Where(group => group.Count() > 1).Select(group => group.Key));
            return Enumerable.Range(0, targets.Length)
                .Where(index => IsAutoRegistrable(targets[index]) && !duplicated.Contains(targets[index].GetType())).ToArray();
        }

        internal void EditorSetArgumentSlots(MoldArgumentSlot[] slots) => argumentSlots = slots;

        // 型の検証は Baker が行う。ここでは名前だけを保存し、Inspector・テストが同じ入口を使えるようにする。
        internal void EditorSetScopeType(Type scope) => scopeTypeName = scope?.AssemblyQualifiedName ?? string.Empty;

        internal void EditorSetRootIsScope(bool value) => rootIsScope = value;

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
