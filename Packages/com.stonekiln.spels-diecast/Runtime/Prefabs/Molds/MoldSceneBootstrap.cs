using DIecast.Lifetimes.Pooling;
using DIecast.Lifetimes.Profiling;
using DIecast.Prefabs.Catalogs;
using DIecast.Scopes;
using DIecast.Scopes.Roots;
using System;
using System.Collections.Generic;
using UnityEngine;
using DIecast.Scopes.Messages;
namespace DIecast.Prefabs.Molds
{
    [Obsolete("The scene bake adds and configures it; do not refer to it. MoldSceneBootstrap becomes internal in 2.0.0.")]
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    public sealed class MoldSceneBootstrap : MonoBehaviour
    {
        [SerializeField, HideInInspector] MoldMetadata metadata;
        [SerializeField, HideInInspector] PrefabCatalog catalog;
        bool attached;
        void Awake()
        {
            if (!metadata || !catalog) throw new InvalidOperationException(SpelsMessage.Format(9, "The scene data has not been generated. In the Editor, run SPELs-DIecast > Rebuild open scenes."));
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
                throw new InvalidOperationException(SpelsMessage.Format(6, $"{mold.name}: The scope type of the placed Mold cannot be resolved. Check its settings in the Editor and rebuild."));

            var arguments = LifetimeArguments.Create();
            foreach (MoldArgumentSlot slot in mold.ArgumentSlots)
            {
                if (slot == null || !slot.IsAssigned)
                    throw new InvalidOperationException(SpelsMessage.Format(12, $"{mold.name}: The argument {slot?.TypeId} of the placed Mold has not been filled in."));
                slot.Slot.AddArgumentTo(arguments);
            }

            // Mold 自身がスコープを持つので、Release で配置した階層ごと破棄できる。
            var scope = (LifetimeObject)mold.gameObject.AddComponent(scopeType);
            if (!scope) throw new InvalidOperationException(SpelsMessage.Format(13, $"{mold.name}: The scope type {scopeType.FullName} could not be added."));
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
