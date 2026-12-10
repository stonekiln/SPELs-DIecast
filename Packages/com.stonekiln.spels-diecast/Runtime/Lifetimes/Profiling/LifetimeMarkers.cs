using Unity.Profiling;

namespace DIecast.Lifetimes.Profiling
{
    /// <summary>
    /// Profiler で SPELs-DIecast の区間を分けて見るためのマーカー。構築が Awake の外（BuildPrepared）にあるため、
    /// 生成・構築・使用開始・終了を Hierarchy 上で切り分けられるようにする。挙動は変えず、リリースビルドでは記録されない。
    /// 入れ子: Spawn ⊃ CreateScope ⊃ Build、Spawn ⊃ BeginUse。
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
        // 使用終了の後始末と、プールへの返却または破棄。
        public static readonly ProfilerMarker End = new(ProfilerCategory.Scripts, "SPELs-DIecast.End");
        // シーン開始時の Root の構築と、置いた Mold の起動。
        public static readonly ProfilerMarker SceneStart = new(ProfilerCategory.Scripts, "SPELs-DIecast.SceneStart");
    }
}
