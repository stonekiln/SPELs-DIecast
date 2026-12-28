using DIecast.Events;
using DIecast.Lifetimes;
using DIecast.Lifetimes.Lifecycle;
using DIecast.Lifetimes.Pooling;
using DIecast.Lifetimes.Profiling;
using DIecast.Prefabs;
using DIecast.Prefabs.Catalogs;
using DIecast.Prefabs.Molds;
using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;
using VContainer.Unity;
using DIecast.Scopes.Messages;

namespace DIecast.Scopes
{
    public abstract class LifetimeObject : LifetimeScope
    {
        enum ScopeKind { Spawned, SceneRoot, Placed }

#pragma warning disable 0618 // 利用者向けには廃止予定だが、2.0.0 まで中身として使い、DI にも登録し続ける。
        readonly LifetimeOwnership ownership = new();
#pragma warning restore 0618
        readonly List<LifetimeObject> children = new();
        readonly List<LifetimePool> pools = new();
        LifetimeObject parentOwner;
        LifetimePool poolOwner;
        // 生成元の表示親を見張る部品。表示親が壊れたとき、この部品を手がかりに自分が作った個体を後始末する。
        SpawnHolder spawnHolder;
        LifetimeArguments arguments;
        GameObject model;
        Transform modelParent;
        MoldMetadata metadata;
        PrefabCatalog catalog;
        ScopeKind scopeKind;
        bool prepared;
        internal PrefabCatalog Catalog => catalog;
        bool closed;
        bool destroyScheduled;
        bool finalized;
        bool awakened;
        bool isDestructionRecorded;
        LifecycleRunner lifecycle;
        // 使用ごとの情報を持たない元の resolver。使用のたびに作らず、スコープに1つだけ持つ。
        InjectableResolver containerResolver;
        [Obsolete("ChildObjects becomes internal in 2.0.0. Keep your own references to the objects you track.")]
        public IReadOnlyList<GameObject> ChildObjects => ownership.Objects;
        internal bool IsInitialized => lifecycle?.State == LifecycleState.Active;
        internal bool IsUsable => !closed && Container != null && lifecycle != null;
        internal bool AcceptsSpawning => !closed && (lifecycle?.State == LifecycleState.Starting || lifecycle?.State == LifecycleState.Active);
        internal bool IsFinalized => finalized;
        internal GameObject Model => model;

        protected sealed override void Awake()
        {
            autoRun = false;
            base.Awake();
            awakened = true;
        }

        // ルートがスコープになる形では、部品の Awake を遅らせるため非 active のまま構築するので、Unity の Awake は構築より後になる。
        // VContainer の Awake は診断 on のとき収集器の名前を決めるので、構築の前にここで1回呼ぶ。
        // 後で Unity が呼ぶ2回目は、名前が決まっていれば何も変えない。
        internal void AwakeBeforeBuild() => Awake();

        internal void Prepare(LifetimeObject parent, MoldMetadata metadata, PrefabCatalog catalog,
            LifetimeArguments arguments, LifetimePool pool, Transform displayParent, bool sceneRoot = false)
        {
            PrepareCore(parent, metadata, catalog, arguments, sceneRoot ? ScopeKind.SceneRoot : ScopeKind.Spawned);
            poolOwner = pool;
            modelParent = displayParent;
        }

        // 生成元の見張りを覚える。構築の前に呼ぶ。
        internal void SetSpawnHolder(SpawnHolder holder) => spawnHolder = holder;

        internal void PreparePlaced(LifetimeObject parent, MoldMetadata metadata, PrefabCatalog catalog, LifetimeArguments arguments)
            => PrepareCore(parent, metadata, catalog, arguments, ScopeKind.Placed);

        void PrepareCore(LifetimeObject parent, MoldMetadata metadata, PrefabCatalog catalog, LifetimeArguments arguments, ScopeKind kind)
        {
            if (prepared || Container != null) throw new InvalidOperationException(SpelsMessage.Format(20, "The Lifetime has already been prepared."));
            if (!metadata || !metadata.IsBaked) throw new InvalidOperationException(SpelsMessage.Format(1, "The Mold has not been baked, or its baked data is in an old format. In the Editor, run SPELs-DIecast > Rebuild open scenes."));
            this.metadata = metadata;
            this.catalog = catalog;
            // Factory が使い回す入れ物は、次の Spawn で書き換わるので、個体が自分のものとして複製して持つ。
            // プールの初回の個体は渡された入れ物をそのまま持ち続けるため、この複製が無いと貸出中の引数が変わる。
            this.arguments = arguments == null ? LifetimeArguments.Create() : arguments.Own();
            scopeKind = kind;
            parentReference.Object = parent;
            if (kind == ScopeKind.Spawned)
            {
                model = metadata.gameObject;
                ownership.TrackRoot(model);
            }
            prepared = true;
        }

        internal void BuildPrepared()
        {
            if (!prepared || Container != null) throw new InvalidOperationException(SpelsMessage.Format(21, "The scope is not prepared yet, or its container has already been built."));
            if (parentReference.Object && parentReference.Object.Container == null)
                throw new InvalidOperationException(SpelsMessage.Format(22, "Build the parent container first."));
            using (LifetimeMarkers.Build.Auto())
            {
                using (EnqueueParent(parentReference.Object)) Build();
            }
        }

        protected override void OnDestroy()
        {
            destroyScheduled = true;
            finalized = true;
            try { CloseOwned(); }
            catch (Exception exception) { Debug.LogException(exception); }
            finally
            {
                try { base.OnDestroy(); }
                finally { DisposeOwnership(); }
            }
        }

        /// <summary>このスコープのサービスを登録する。コンテナを構築するときに、個体ごとに1回呼ばれる。</summary>
        protected virtual void Install(ContainerInstaller installer) { }
        /// <summary>
        /// このスコープの部品（Mold の中の MonoBehaviour）を登録する。コンテナを構築するときに、個体ごとに1回呼ばれる。
        /// 上書きしなければ（または base を呼べば）、SPELs のライフサイクルや Factory を持つ部品を、その型で自動登録する。
        /// 同じ型が2つ以上ある部品と、<see cref="ComponentRegister.ComponentInChild{T}"/> で登録した部品は、自動登録しない。
        /// </summary>
        protected virtual void Register(ComponentRegister register) => register.RequestAutoRegistration();

        protected sealed override void Configure(IContainerBuilder builder)
        {
            if (!prepared) throw new InvalidOperationException(SpelsMessage.Format(23, "The container cannot be built before the scope is prepared."));
            builder.RegisterEventHub<LifecycleEventHub>();
#pragma warning disable 0618
            // 登録は1件のまま、型を2つにする（登録1件ごとに、診断 on の費用がかかる）。
            builder.RegisterInstance<LifetimeOwnership, IOwnershipTracker>(ownership);
#pragma warning restore 0618
            arguments ??= LifetimeArguments.Create();
            arguments.Register(builder);
            Install(new(builder));
            ComponentRegister register = new(builder, metadata);
            Register(register);
            register.AddAutoRegistrations();
            builder.RegisterBuildCallback(BuildCallback);
        }

        void BuildCallback(IObjectResolver container)
        {
            if (!prepared) throw new InvalidOperationException(SpelsMessage.Format(23, "The container cannot be built before the scope is prepared."));
            if (model) model.transform.SetParent(modelParent, false);
            // 配置した Mold の DI 上の親は、シーンの Transform の親とは独立している。ルートがスコープになる個体も、表示親の下に置く。
            if (scopeKind != ScopeKind.Placed && Parent && model != gameObject) transform.SetParent(Parent.transform, false);
            parentOwner = Parent as LifetimeObject;
            parentOwner?.children.Add(this);
            foreach (MonoBehaviour component in metadata.SpawnerArray)
            {
                if (component) ((ILifetimeSpawner)component).SpawnConfigure(new(component, this, metadata));
            }

            LifetimeStatistics.RecordCreated();
            lifecycle = new LifecycleRunner(scopeKind == ScopeKind.SceneRoot ? LifecycleParticipants.From(Array.Empty<object>()) : metadata.Participants,
                container.Resolve<LifecycleEventHub>(),
                () => ownership.SetVisible(true), ownership.EndUsage, ScheduleDestroy,
                EndChildUses, poolOwner ? ReturnToPool : null, arguments.Clear);

        }

        internal void BeginUse(LifetimeArguments next)
        {
            using (LifetimeMarkers.BeginUse.Auto())
            {
                if (!IsUsable) throw new ObjectDisposedException(GetType().Name);
                arguments.Replace(next);
                if (model && model.transform.parent != modelParent) model.transform.SetParent(modelParent, false);
                ownership.BeginUsage();
                try { lifecycle.Run(containerResolver ??= new InjectableResolver(Container)); }
                catch (VContainerException exception) when (ReportUnresolved(exception)) { throw; }
                if (!IsInitialized) throw new InvalidOperationException(SpelsMessage.Format(24, $"{GetType().Name}: Starting use did not finish."));
            }
        }

        // VContainer の例外は「どの型か」しか言わないので、「どの Mold の、どの部品が求めたか」を、部品を選べる形で先に出す。
        // 例外の型と発生位置は利用者のコードが頼りうるので、包まずそのまま通す（常に false を返し、catch の本体には入らない）。
        bool ReportUnresolved(VContainerException exception)
        {
            if (lifecycle.Injecting is MonoBehaviour component && component)
                Debug.LogWarning(SpelsMessage.Format(111, metadata.name + ": " + component.name + ": " + component.GetType().Name + " could not be injected because "
                    + (exception.InvalidType?.FullName ?? "a type") + " could not be resolved in " + GetType().Name + " or its parents. Register it in the Install method of the scope that should own it, "
                    + "or check that this Mold is spawned under the parent you expect."), component);
            return false;
        }

        internal ScopeSnapshot CaptureSnapshot(int parentIndex)
            => new(parentIndex, GetType(), scopeKind == ScopeKind.SceneRoot || !metadata ? string.Empty : metadata.name, lifecycle?.State ?? LifecycleState.Created, gameObject);

        internal void CapturePools(int scopeIndex, List<PoolSnapshot> results)
        {
            foreach (LifetimePool pool in pools)
            {
                if (pool) results.Add(pool.CaptureSnapshot(scopeIndex));
            }
        }

        internal void TrackPool(LifetimePool pool)
        {
            if (closed) throw new ObjectDisposedException(GetType().Name);
            pools.Add(pool);
        }

        internal void UntrackPool(LifetimePool pool) => pools.Remove(pool);

        // PooledFactory.EndAll から呼ぶ。先に壊された個体は、返せないので後始末する。
        internal void EndByFactory()
        {
            if (!this) DestroyForOwner();
            else lifecycle?.EndForOwner();
        }

        void ReturnToPool()
        {
            if (!poolOwner || !poolOwner.Return(this)) DestroyForOwner();
        }

        void EndChildUses()
        {
            // 子がいない個体が大半なので、その場合は配列も例外の一覧も作らない。
            if (children.Count == 0) return;
            List<Exception> failures = null;
            // 子の終了で children から外れるため、配列に写してから回す。
            foreach (LifetimeObject child in children.ToArray())
            {
                if (child is null || child.closed) continue;
                try
                {
                    // 一度も active にならないまま壊された子には OnDestroy が届かないので、ここで後始末する。
                    if (!child) child.DestroyForOwner();
                    else child.lifecycle?.EndForOwner();
                }
                catch (Exception exception) { (failures ??= new()).Add(exception); }
            }
            if (failures != null) throw new AggregateException(failures);
        }

        void CloseOwned()
        {
            if (closed) return;
            closed = true;
            List<Exception> failures = null;
            try { lifecycle?.Dispose(); }
            catch (Exception exception)
            {
                if (this) (failures ??= new()).Add(exception);
                // 先に壊されたオブジェクトでは、部品の Release が Unity のオブジェクトに触れて失敗しうる。残りの後始末を続ける。
                else Debug.LogWarning(SpelsMessage.Format(116, GetType().Name + ": Cleanup of an instance whose GameObject had already been destroyed failed. " + exception));
            }
            foreach (LifetimePool pool in pools.ToArray())
            {
                if (!pool) continue;
                try { pool.Dispose(); }
                catch (Exception exception) { (failures ??= new()).Add(exception); }
            }
            pools.Clear();
            foreach (LifetimeObject child in children.ToArray())
            {
                // 壊された GameObject は == null になるが、管理側の後始末が済んでいなければ、ここで行う。
                if (child is null) continue;
                try { child.DestroyForOwner(); }
                catch (Exception exception) { (failures ??= new()).Add(exception); }
            }
            children.Clear();
            arguments?.Clear();
            if (failures != null) throw new AggregateException(failures);
        }

        internal void DestroyForOwner()
        {
            if (finalized) return;
            finalized = true;
            destroyScheduled = true;
            try { CloseOwned(); }
            finally
            {
                try { DisposeContainer(); }
                finally
                {
                    try { DisposeOwnership(); }
                    finally { DestroyObject(); }
                }
            }
        }

        void ScheduleDestroy()
        {
            if (destroyScheduled) return;
            destroyScheduled = true;
            // コンテナの解放は OnDestroy が行うが、一度も active にならなかった個体には届かないので、ここで解放する。
            bool isUnreachable = !this || !didAwake;
            try { CloseOwned(); }
            finally
            {
                try
                {
                    if (isUnreachable)
                    {
                        finalized = true;
                        DisposeContainer();
                    }
                }
                finally
                {
                    try { DisposeOwnership(); }
                    finally { DestroyObject(); }
                }
            }
        }

        // 収集器の名前は Awake で決まるので、Awake 前の失敗では VContainer の DisposeCore を呼ばず、コンテナだけを解放する。
        void DisposeContainer()
        {
            if (awakened) DisposeCore();
            else Container?.Dispose();
        }

        void DestroyObject()
        {
            if (this) Destroy(gameObject);
        }

        // 表示親が壊れるとき、見張りから呼ぶ。自分が作り、まだその表示親の下にある個体だけを後始末する。
        internal void CloseSpawnedBy(SpawnHolder holder)
        {
            if (closed) return;
            List<Exception> failures = null;
            foreach (LifetimeObject child in children.ToArray())
            {
                if (child is null || !ReferenceEquals(child.spawnHolder, holder) || !child.IsUnderDisplayParent()) continue;
                try { child.DestroyForOwner(); }
                catch (Exception exception) { (failures ??= new()).Add(exception); }
            }
            if (failures != null) throw new AggregateException(failures);
        }

        bool IsUnderDisplayParent() => !this || !model || model.transform.parent == modelParent;

        // 預かった対象の破棄に失敗しても、親とプールへの通知は必ず届ける。
        void DisposeOwnership()
        {
            try { ownership.Dispose(); }
            finally { NotifyDestroyed(); }
        }

        void NotifyDestroyed()
        {
            // OnDestroy と明示の破棄の両方から呼ばれる。構築を終えたスコープだけを、1回だけ数える。
            if (lifecycle != null && !isDestructionRecorded)
            {
                isDestructionRecorded = true;
                LifetimeStatistics.RecordDestroyed();
            }
            parentOwner?.children.Remove(this);
            if (poolOwner) poolOwner.NotifyDestroyed(this);
            poolOwner = null;
        }
    }
}
