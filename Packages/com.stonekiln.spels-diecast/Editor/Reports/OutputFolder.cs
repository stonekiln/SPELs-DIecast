using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using DIecast.Editor.Json;
using DIecast.Editor.Settings;

namespace DIecast.Editor.Reports
{
    /// <summary>
    /// AI 向けの出力フォルダへの書き出し。index.json に載っているファイルだけを自分のものとみなし、無くなった Mold の分を消す。
    /// 利用者が同じフォルダに置いた別のファイルには触らない。
    /// </summary>
    internal static class OutputFolder
    {
        internal const string IndexName = "index.json";
        const string FilesKey = "files";

        /// <summary>
        /// 今の内容に合わせる。<paramref name="index"/> には書いたファイルの一覧を足してから保存する。変わったファイルの数を返す。
        /// </summary>
        /// <param name="delete">ファイル1つを消す方法。Assets の中では、.meta も一緒に消える AssetDatabase を使わせる。</param>
        internal static int Synchronize(string fullRoot, JsonObject index, IReadOnlyDictionary<string, JsonObject> files, Action<string> delete)
        {
            string[] names = files.Keys.OrderBy(name => name, StringComparer.Ordinal).ToArray();
            int changed = 0;
            foreach (string stale in OwnedFiles(fullRoot).Except(names, StringComparer.OrdinalIgnoreCase))
            {
                if (!File.Exists(Path.Combine(fullRoot, stale))) continue;
                delete(stale);
                changed++;
            }
            foreach (string name in names)
            {
                if (AtomicTextFile.Write(Path.Combine(fullRoot, name), JsonText.Write(files[name]))) changed++;
            }
            index[FilesKey] = new JsonArray(names);
            // 一覧は最後に書く。途中で止まっても、前の一覧が残り、次の書き出しが続きを片付けられる。
            if (AtomicTextFile.Write(Path.Combine(fullRoot, IndexName), JsonText.Write(index))) changed++;
            return changed;
        }

        static IEnumerable<string> OwnedFiles(string fullRoot)
        {
            string indexPath = Path.Combine(fullRoot, IndexName);
            if (!File.Exists(indexPath)) return Array.Empty<string>();
            try
            {
                return JsonText.Parse(File.ReadAllText(indexPath)) is JsonObject index && index.TryGetValue(FilesKey, out object raw) && raw is JsonArray names
                    ? names.OfType<string>().Where(IsInside).ToArray() : Array.Empty<string>();
            }
            catch (FormatException)
            {
                // 壊れた一覧（マージの衝突など）からは消す対象を決めない。残った古いファイルより、別のファイルを消す方が困る。
                return Array.Empty<string>();
            }

            // 一覧は編集できるファイルなので、フォルダの外を指す名前は信じない。
            bool IsInside(string name)
                => name.EndsWith(".json", StringComparison.Ordinal)
                    && Path.GetFullPath(Path.Combine(fullRoot, name)).StartsWith(Path.GetFullPath(fullRoot) + Path.DirectorySeparatorChar, StringComparison.Ordinal);
        }

        /// <summary>
        /// 元の資産の内容の印。出力が古いかを、Unity を動かさずに確かめるために載せる。
        /// 改行を LF に揃えてから計算するので、git の改行の変換があっても、どの環境でも同じ値になる。
        /// </summary>
        internal static string SourceHash(string fullPath)
        {
            using SHA256 algorithm = SHA256.Create();
            byte[] hash = algorithm.ComputeHash(Encoding.UTF8.GetBytes(File.ReadAllText(fullPath).Replace("\r\n", "\n")));
            return string.Concat(hash.Take(8).Select(value => value.ToString("x2")));
        }
    }
}
