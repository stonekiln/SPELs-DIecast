using System.IO;
using System.Text;

namespace DIecast.Editor.Settings
{
    /// <summary>
    /// 書き込みの途中で止まっても、元のファイルを壊さない書き込み。
    /// 同じフォルダの一時ファイルに全部書いてから差し替える（別のドライブに書くと、差し替えが移動ではなくコピーになる）。
    /// </summary>
    internal static class AtomicTextFile
    {
        static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

        /// <summary>内容が同じなら触らない。更新日時が変わると、Unity の再取り込みや git の表示が無駄に動くため。書いたら true。</summary>
        internal static bool Write(string fullPath, string text)
        {
            if (File.Exists(fullPath) && File.ReadAllText(fullPath) == text) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            string temporaryPath = fullPath + ".tmp";
            try
            {
                File.WriteAllText(temporaryPath, text, Utf8);
                if (File.Exists(fullPath)) File.Replace(temporaryPath, fullPath, null);
                else File.Move(temporaryPath, fullPath);
            }
            finally
            {
                if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
            }
            return true;
        }
    }
}
