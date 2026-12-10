using DIecast.Lifetimes.Pooling;
using DIecast.Lifetimes.Profiling;
using DIecast.Prefabs.Catalogs;
using DIecast.Scopes;
using DIecast.Scopes.Roots;
using System;
using System.Collections.Generic;
using UnityEngine;
namespace DIecast.Prefabs.Molds
{
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    public sealed class MoldSceneBootstrap : MonoBehaviour
    {
        [SerializeField, HideInInspector] MoldMetadata metadata;
        [SerializeField, HideInInspector] PrefabCatalog catalog;
        bool attached;
        void Awake()
        {
            if (!metadata || !catalog) throw new InvalidOperationException("SPELs-DIecastのシーン情報をEditorで生成してください。");
            MoldObjects.Attach(catalog);
            attached = true;
            RootLifetimeScope scope = null;
            try
            {
                using (LifetimeMarkers.SceneStart.Auto())
                {
                    scope = gameObject.AddComponent<RootLifetimeScope>();
                    var arguments = LifetimeArguments.Create();
                    scope.Prepare(null, metadata, catalog, arguments, null, null, true);
                    scope.BuildPrepared();
                    scope.BeginUse(arguments);
                    StartPlacedMolds(scope);
                }
            }
            catch (Exception startupFailure)
            {
                try
                {
                    if (scope) scope.DestroyForOwner();
                }
                catch (Exception cleanupFailure) { throw new AggregateException(startupFailure, cleanupFailure); }
                finally { DetachCatalog(); }
                throw;
            }
        }

        void StartPlacedMolds(RootLifetimeScope root)
        {
            var scopes = new Dictionary<MoldMetadata, LifetimeObject>();
            foreach (MoldPlacement placement in metadata.PlacedMolds)
            {
                MoldMetadata mold = placement?.Metadata;
                if (!mold || !mold.gameObject.activeInHierarchy) continue;
                LifetimeObject parent = root;
                if (placement.Parent is MoldMetadata owner && !scopes.TryGetValue(owner, out parent)) continue;
                if (!parent || !parent.IsInitialized) continue;

                scopes.Add(mold, StartPlacedMold(mold, parent));
            }
        }

        LifetimeObject StartPlacedMold(MoldMetadata mold, LifetimeObject parent)
        {
            Type scopeType = mold.ScopeType;
            if (scopeType == null || !typeof(LifetimeObject).IsAssignableFrom(scopeType) || scopeType.IsAbstract || scopeType.ContainsGenericParameters)
                throw new InvalidOperationException($"{mold.name}: 配置した Mold のスコープ型を解決できません。Editor で設定と再生成を確認してください。");

            var arguments = LifetimeArguments.Create();
            foreach (MoldArgumentSlot slot in mold.ArgumentSlots)
            {
                if (slot == null || !slot.IsAssigned)
                    throw new InvalidOperationException($"{mold.name}: 配置した Mold の引数 {slot?.TypeId} が未入力です。");
                slot.Slot.AddArgumentTo(arguments);
            }

            // Mold 自身がスコープを持つので、Release で配置した階層ごと破棄できる。
            var scope = (LifetimeObject)mold.gameObject.AddComponent(scopeType);
            if (!scope) throw new InvalidOperationException($"{mold.name}: スコープ型 {scopeType.FullName} を追加できません。");
            try
            {
                scope.PreparePlaced(parent, mold, catalog, arguments);
                scope.BuildPrepared();
                scope.BeginUse(arguments);
                return scope;
            }
            catch (Exception startupFailure)
            {
                try { scope.DestroyForOwner(); }
                catch (Exception cleanupFailure) { throw new AggregateException(startupFailure, cleanupFailure); }
                throw;
            }
        }

        void OnDestroy() => DetachCatalog();

        void DetachCatalog()
        {
            if (!attached) return;
            attached = false;
            MoldObjects.Detach(catalog);
        }
#if UNITY_EDITOR
        public void EditorConfigure(MoldMetadata metadata, PrefabCatalog catalog)
        { this.metadata = metadata; this.catalog = catalog; }
#endif
    }
}
