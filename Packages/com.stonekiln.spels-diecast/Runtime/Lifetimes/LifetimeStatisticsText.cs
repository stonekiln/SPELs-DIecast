using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DIecast.Lifetimes
{
    // LifetimeStatistics の内容を、ログやテストの出力にそのまま貼れる文字列にする。画面を見られない道具が、実行中の状態を読むための窓口。
    public static partial class LifetimeStatistics
    {
        /// <summary>今のスコープの木とプールの状態を、人が読める形で返す。リリースビルドでは数えていないことだけを返す。</summary>
        public static string Describe()
        {
            if (!IsAvailable) return "Lifetime statistics are available only in the Editor and in Development Builds.";
            List<ScopeSnapshot> scopes = new();
            List<PoolSnapshot> pools = new();
            Capture(scopes, pools);
            LifetimeCounters total = Counters;
            StringBuilder text = new();
            text.Append("scopes: ").Append(total.Alive).Append(" alive, ").Append(total.InUse).Append(" in use; created ").Append(total.Created)
                .Append(", destroyed ").Append(total.Destroyed).Append(", pool hits ").Append(total.PoolHits).Append(", pool misses ").Append(total.PoolMisses).Append('\n');
            int[] depths = new int[scopes.Count];
            for (int index = 0; index < scopes.Count; index++)
            {
                ScopeSnapshot scope = scopes[index];
                if (scope.ParentIndex >= 0) depths[index] = depths[scope.ParentIndex] + 1;
                text.Append(' ', depths[index] * 2).Append("- ").Append(scope.ScopeType.Name);
                if (scope.MoldName.Length != 0) text.Append(" \"").Append(scope.MoldName).Append('"');
                text.Append(" [").Append(scope.State).Append("]\n");
                foreach (PoolSnapshot pool in pools)
                {
                    if (pool.ScopeIndex != index) continue;
                    text.Append(' ', depths[index] * 2 + 4).Append("pool \"").Append(pool.MoldName).Append("\": active ").Append(pool.Active)
                        .Append(", idle ").Append(pool.Idle).Append(", max ").Append(pool.MaxRetained).Append(", hits ").Append(pool.Hits)
                        .Append(", misses ").Append(pool.Misses).Append(", discarded ").Append(pool.Discarded).Append('\n');
                }
            }
            return text.ToString();
        }

        /// <summary><see cref="Describe"/> と同じ内容の JSON。番号は、同じ出力の中でだけ対応する。</summary>
        public static string DescribeJson()
        {
            List<ScopeSnapshot> scopes = new();
            List<PoolSnapshot> pools = new();
            Capture(scopes, pools);
            LifetimeCounters total = Counters;
            StringBuilder json = new();
            json.Append("{\"schemaVersion\":1,\"available\":").Append(IsAvailable ? "true" : "false");
            json.Append(",\"counters\":{");
            Member(json, "created", total.Created).Append(',');
            Member(json, "destroyed", total.Destroyed).Append(',');
            Member(json, "started", total.Started).Append(',');
            Member(json, "ended", total.Ended).Append(',');
            Member(json, "poolHits", total.PoolHits).Append(',');
            Member(json, "poolMisses", total.PoolMisses).Append("},\"scopes\":[");
            for (int index = 0; index < scopes.Count; index++)
            {
                ScopeSnapshot scope = scopes[index];
                if (index != 0) json.Append(',');
                json.Append('{');
                Member(json, "index", index).Append(',');
                Member(json, "parent", scope.ParentIndex).Append(',');
                Member(json, "type", scope.ScopeType.FullName).Append(',');
                Member(json, "mold", scope.MoldName).Append(',');
                Member(json, "state", scope.State.ToString()).Append(',');
                Member(json, "object", scope.GameObject ? scope.GameObject.name : string.Empty).Append('}');
            }
            json.Append("],\"pools\":[");
            for (int index = 0; index < pools.Count; index++)
            {
                PoolSnapshot pool = pools[index];
                if (index != 0) json.Append(',');
                json.Append('{');
                Member(json, "scope", pool.ScopeIndex).Append(',');
                Member(json, "mold", pool.MoldName).Append(',');
                Member(json, "active", pool.Active).Append(',');
                Member(json, "idle", pool.Idle).Append(',');
                Member(json, "maxRetained", pool.MaxRetained).Append(',');
                Member(json, "hits", pool.Hits).Append(',');
                Member(json, "misses", pool.Misses).Append(',');
                Member(json, "discarded", pool.Discarded).Append('}');
            }
            return json.Append("]}").ToString();
        }

        static StringBuilder Member(StringBuilder json, string name, int value)
            => json.Append('"').Append(name).Append("\":").Append(value.ToString(CultureInfo.InvariantCulture));

        static StringBuilder Member(StringBuilder json, string name, string value)
        {
            json.Append('"').Append(name).Append("\":\"");
            foreach (char letter in value ?? string.Empty)
            {
                if (letter == '"' || letter == '\\') json.Append('\\').Append(letter);
                else if (letter < ' ') json.Append("\\u").Append(((int)letter).ToString("x4", CultureInfo.InvariantCulture));
                else json.Append(letter);
            }
            return json.Append('"');
        }
    }
}
