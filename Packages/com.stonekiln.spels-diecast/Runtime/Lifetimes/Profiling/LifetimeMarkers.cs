using Unity.Profiling;

namespace DIecast.Lifetimes.Profiling
{
    /// <summary>
    /// Profiler で SPELs-DIecast の区間を分けて見るためのマーカー。構築が Awake の外（BuildPrepared）にあるため、
    /// 生成・構築・使用開始・終了を Hierarchy 上で切り分けられるようにする。挙動は変えず、リリースビルドでは記録されない。
    /// 入れ子: Spawn ⊃ CreateScope ⊃ Build、Spawn ⊃ BeginUse ⊃ Injection・UpdateView・Subscribe・Show（この順）。
    /// 各段階の区間には、その段階の完了通知（Injected など）で呼ばれる処理も入る。
    /// </summary>
    internal static class LifetimeMarkers
    {
        // Factory の呼び出し全体。新規生成なら生成・構築・使用開始、再利用なら使用開始。
        public static readonly ProfilerMarker Spawn = new(ProfilerCategory.Scripts, "SPELs-DIecast.Spawn");
        // スコープの GameObject 作成から BuildPrepared まで。
        public static readonly ProfilerMarker CreateScope = new(ProfilerCategory.Scripts, "SPELs-DIecast.CreateScope");
        // VContainer のコンテナ構築。
        public static readonly ProfilerMarker Build = new(ProfilerCategory.Scripts, "SPELs-DIecast.Build");
        // Injection から表示までの使用開始。
        public static readonly ProfilerMarker BeginUse = new(ProfilerCategory.Scripts, "SPELs-DIecast.BeginUse");
        // 全部品の Injection。注入する型の解決（初めて使うサービスの生成を含む）が入る。
        public static readonly ProfilerMarker Injection = new(ProfilerCategory.Scripts, "SPELs-DIecast.Injection");
        // 全部品の UpdateView。対象の部品がなければ記録しない。
        public static readonly ProfilerMarker UpdateView = new(ProfilerCategory.Scripts, "SPELs-DIecast.UpdateView");
        // 全部品の Subscribe。対象の部品がなければ記録しない。
        public static readonly ProfilerMarker Subscribe = new(ProfilerCategory.Scripts, "SPELs-DIecast.Subscribe");
        // 表示の有効化。Mold の Awake・OnEnable は、この中で走る。
        public static readonly ProfilerMarker Show = new(ProfilerCategory.Scripts, "SPELs-DIecast.Show");
        // 使用終了の後始末と、プールへの返却または破棄。
        public static readonly ProfilerMarker End = new(ProfilerCategory.Scripts, "SPELs-DIecast.End");
        // シーン開始時の Root の構築と、置いた Mold の起動。
        public static readonly ProfilerMarker SceneStart = new(ProfilerCategory.Scripts, "SPELs-DIecast.SceneStart");
    }
}
