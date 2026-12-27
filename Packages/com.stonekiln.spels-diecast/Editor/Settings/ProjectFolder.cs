using System;
using DIecast.Scopes.Messages;

namespace DIecast.Editor.Settings
{
    /// <summary>設定で受け取るフォルダの検査。Unity の状態に依存しない、文字列だけの規則をまとめる。</summary>
    internal static class ProjectFolder
    {
        // 名前だけで Unity の扱いが変わるフォルダ。生成物のカタログはシーンから参照されてビルドに入る必要があるので、置けない。
        static readonly string[] SpecialFolders = { "Editor", "Editor Default Resources", "Resources", "StreamingAssets" };
        static readonly char[] PortablyInvalid = { '<', '>', ':', '"', '|', '?', '*' };

        /// <summary>Assets の下のフォルダとして正しければ、区切りを / に揃え、末尾の / を除いた形を返す。</summary>
        internal static bool TryNormalize(string raw, string example, out string normalized, out string error)
        {
            normalized = null;
            string path = Unify(raw);
            string[] segments = path.Split('/');
            if (segments.Length < 2 || segments[0] != "Assets")
            {
                error = SpelsMessage.Format(83, "Specify a folder under Assets (for example: " + example + ").");
                return false;
            }
            if (HasRelativeSegment(segments))
            {
                error = SpelsMessage.Format(84, "The path cannot contain empty separators, \".\" or \"..\".");
                return false;
            }
            normalized = path;
            error = null;
            return true;
        }

        /// <summary>生成物の置き場所にできない区間（取り込まれない、またはビルドでの扱いが変わる名前）があれば、理由を返す。無ければ null。</summary>
        internal static string DiagnoseGenerated(string path)
        {
            foreach (string segment in path.Split('/'))
            {
                if (Array.Exists(SpecialFolders, special => string.Equals(special, segment, StringComparison.OrdinalIgnoreCase)))
                    return SpelsMessage.Format(100, "The generated folder cannot be inside a folder named \"" + segment + "\", because Unity excludes it from the build or always includes it.");
                if (segment[0] == '.' || segment[segment.Length - 1] == '~' || string.Equals(segment, "cvs", StringComparison.OrdinalIgnoreCase)
                    || segment.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
                    return SpelsMessage.Format(101, "The generated folder cannot contain \"" + segment + "\", because Unity does not import folders with this name.");
                if (segment.IndexOfAny(PortablyInvalid) >= 0 || segment[segment.Length - 1] == '.' || segment[segment.Length - 1] == ' ')
                    return SpelsMessage.Format(102, "The generated folder cannot contain \"" + segment + "\", because the name is not valid on every platform.");
            }
            return null;
        }

        /// <summary>片方がもう片方と同じか、中にあるか。大文字小文字を区別しないファイルシステムでも同じ答えにする。</summary>
        internal static bool Overlaps(string left, string right) => IsInside(left, right) || IsInside(right, left);

        internal static bool IsInside(string path, string folder)
            => string.Equals(path, folder, StringComparison.OrdinalIgnoreCase)
                || path.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// AI 向けの出力の置き場所。Assets の外（Docs など）でもよいが、プロジェクトの中に限る。
        /// Unity や git が管理する場所は、書くと壊れるか、消されるので断る。
        /// </summary>
        internal static bool TryNormalizeOutput(string raw, out string normalized, out string error)
        {
            normalized = null;
            string path = Unify(raw);
            string[] segments = path.Split('/');
            string first = segments[0];
            bool isReserved = Array.Exists(new[] { "Library", "Temp", "Obj", "Logs", "UserSettings", "ProjectSettings", "Packages" },
                reserved => string.Equals(reserved, first, StringComparison.OrdinalIgnoreCase));
            if (path.Length == 0 || HasRelativeSegment(segments) || isReserved || first[0] == '.' || path.IndexOfAny(PortablyInvalid) >= 0
                || string.Equals(path, "Assets", StringComparison.OrdinalIgnoreCase))
            {
                error = SpelsMessage.Format(103, "Specify a folder inside the project, relative to its root (for example: Docs/spels). "
                    + "Folders managed by Unity or git cannot be used.");
                return false;
            }
            normalized = path;
            error = null;
            return true;
        }

        static string Unify(string raw) => (raw ?? string.Empty).Trim().Replace('\\', '/').TrimEnd('/');

        static bool HasRelativeSegment(string[] segments)
            => Array.Exists(segments, segment => segment.Length == 0 || segment == "." || segment == "..");
    }
}
