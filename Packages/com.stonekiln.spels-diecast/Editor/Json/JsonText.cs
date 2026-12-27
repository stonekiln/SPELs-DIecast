using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DIecast.Editor.Json
{
    /// <summary>
    /// 小さな JSON の読み書き。Newtonsoft.Json への依存を利用者のプロジェクトに増やさないために持つ。
    /// 同じ入力からは必ず同じ文字列を作る（git の差分を、内容が変わった行だけにするため）。
    /// </summary>
    internal static class JsonText
    {
        // 壊れた（または悪意のある）ファイルで、読み取りの再帰が Editor を落とさないための上限。
        const int MaxDepth = 64;

        internal static object Parse(string text)
        {
            var reader = new Reader(text ?? string.Empty);
            return reader.ReadDocument();
        }

        internal static string Write(object value)
        {
            var builder = new StringBuilder();
            WriteValue(builder, value, 0);
            return builder.Append('\n').ToString();
        }

        static void WriteValue(StringBuilder builder, object value, int depth)
        {
            switch (value)
            {
                case null: builder.Append("null"); break;
                case string text: WriteString(builder, text); break;
                case bool flag: builder.Append(flag ? "true" : "false"); break;
                case JsonNumber number: builder.Append(number.Token); break;
                case int integer: builder.Append(integer.ToString(CultureInfo.InvariantCulture)); break;
                case long integer: builder.Append(integer.ToString(CultureInfo.InvariantCulture)); break;
                case JsonObject item: WriteObject(builder, item, depth); break;
                case JsonArray items: WriteArray(builder, items, depth); break;
                default: throw new ArgumentException("Unsupported JSON value: " + value.GetType().FullName, nameof(value));
            }
        }

        static void WriteObject(StringBuilder builder, JsonObject item, int depth)
        {
            if (item.Count == 0)
            {
                builder.Append("{}");
                return;
            }
            builder.Append('{');
            string separator = "\n";
            foreach (KeyValuePair<string, object> pair in item)
            {
                builder.Append(separator);
                Indent(builder, depth + 1);
                WriteString(builder, pair.Key);
                builder.Append(": ");
                WriteValue(builder, pair.Value, depth + 1);
                separator = ",\n";
            }
            builder.Append('\n');
            Indent(builder, depth);
            builder.Append('}');
        }

        static void WriteArray(StringBuilder builder, JsonArray items, int depth)
        {
            if (items.Count == 0)
            {
                builder.Append("[]");
                return;
            }
            builder.Append('[');
            string separator = "\n";
            foreach (object item in items)
            {
                builder.Append(separator);
                Indent(builder, depth + 1);
                WriteValue(builder, item, depth + 1);
                separator = ",\n";
            }
            builder.Append('\n');
            Indent(builder, depth);
            builder.Append(']');
        }

        // JsonUtility.ToJson(prettyPrint: true) と同じ4文字。既存の設定ファイルに字下げの差分を出さない。
        static void Indent(StringBuilder builder, int depth) => builder.Append(' ', depth * 4);

        static void WriteString(StringBuilder builder, string text)
        {
            builder.Append('"');
            for (int index = 0; index < text.Length; index++)
            {
                char character = text[index];
                switch (character)
                {
                    case '"': builder.Append("\\\""); break;
                    case '\\': builder.Append("\\\\"); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\t': builder.Append("\\t"); break;
                    default:
                        // 日本語の名前はそのまま書く。対になっていないサロゲートだけは、UTF-8 にできないので逃がす。
                        if (char.IsSurrogatePair(text, index))
                            builder.Append(character).Append(text[++index]);
                        else if (character < ' ' || char.IsSurrogate(character))
                            builder.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            builder.Append(character);
                        break;
                }
            }
            builder.Append('"');
        }

        // 再帰下降。間違いは行と桁つきの FormatException にして、呼び出し側が利用者向けの文へ入れる。
        sealed class Reader
        {
            readonly string text;
            int position;

            internal Reader(string text)
            {
                this.text = text;
                if (text.Length != 0 && text[0] == '\uFEFF') position = 1;
            }

            internal object ReadDocument()
            {
                object value = ReadValue(0);
                SkipSpace();
                if (position != text.Length) throw Error("unexpected text after the value");
                return value;
            }

            object ReadValue(int depth)
            {
                if (depth > MaxDepth) throw Error("nested too deeply");
                SkipSpace();
                if (position == text.Length) throw Error("unexpected end");
                switch (text[position])
                {
                    case '{': return ReadObject(depth);
                    case '[': return ReadArray(depth);
                    case '"': return ReadString();
                    case 't': return ReadWord("true", true);
                    case 'f': return ReadWord("false", false);
                    case 'n': return ReadWord("null", null);
                    default: return ReadNumber();
                }
            }

            JsonObject ReadObject(int depth)
            {
                var item = new JsonObject();
                position++;
                if (TryRead('}')) return item;
                while (true)
                {
                    SkipSpace();
                    if (position == text.Length || text[position] != '"') throw Error("a key is expected");
                    string key = ReadString();
                    // 後勝ちで黙って読むと、手で書き足したキーがどちらになるか分からない。
                    if (item.TryGetValue(key, out _)) throw Error("the key \"" + key + "\" appears twice");
                    if (!TryRead(':')) throw Error("':' is expected");
                    item[key] = ReadValue(depth + 1);
                    if (TryRead(',')) continue;
                    if (TryRead('}')) return item;
                    throw Error("',' or '}' is expected");
                }
            }

            JsonArray ReadArray(int depth)
            {
                var items = new JsonArray();
                position++;
                if (TryRead(']')) return items;
                while (true)
                {
                    items.Add(ReadValue(depth + 1));
                    if (TryRead(',')) continue;
                    if (TryRead(']')) return items;
                    throw Error("',' or ']' is expected");
                }
            }

            string ReadString()
            {
                var builder = new StringBuilder();
                position++;
                while (position < text.Length)
                {
                    char character = text[position++];
                    if (character == '"') return builder.ToString();
                    if (character < ' ') throw Error("a control character must be escaped");
                    builder.Append(character == '\\' ? ReadEscape() : character);
                }
                throw Error("the string is not closed");
            }

            char ReadEscape()
            {
                if (position == text.Length) throw Error("the string is not closed");
                char character = text[position++];
                switch (character)
                {
                    case '"': case '\\': case '/': return character;
                    case 'b': return '\b';
                    case 'f': return '\f';
                    case 'n': return '\n';
                    case 'r': return '\r';
                    case 't': return '\t';
                    case 'u':
                        if (position + 4 <= text.Length && ushort.TryParse(text.Substring(position, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ushort code))
                        {
                            position += 4;
                            return (char)code;
                        }
                        break;
                }
                throw Error("invalid escape");
            }

            object ReadWord(string word, object value)
            {
                if (string.CompareOrdinal(text, position, word, 0, word.Length) != 0) throw Error("unexpected character");
                position += word.Length;
                return value;
            }

            object ReadNumber()
            {
                int start = position;
                if (Peek() == '-') position++;
                if (Peek() == '0') position++;
                else ReadDigits();
                if (Peek() == '.')
                {
                    position++;
                    ReadDigits();
                }
                if (Peek() == 'e' || Peek() == 'E')
                {
                    position++;
                    if (Peek() == '+' || Peek() == '-') position++;
                    ReadDigits();
                }
                return new JsonNumber(text.Substring(start, position - start));
            }

            void ReadDigits()
            {
                int start = position;
                while (Peek() >= '0' && Peek() <= '9') position++;
                if (position == start) throw Error("unexpected character");
            }

            char Peek() => position < text.Length ? text[position] : '\0';

            bool TryRead(char expected)
            {
                SkipSpace();
                if (Peek() != expected) return false;
                position++;
                return true;
            }

            void SkipSpace()
            {
                while (position < text.Length && (text[position] == ' ' || text[position] == '\t' || text[position] == '\r' || text[position] == '\n')) position++;
            }

            FormatException Error(string reason)
            {
                int line = 1;
                int column = 1;
                for (int index = 0; index < position && index < text.Length; index++)
                {
                    column++;
                    if (text[index] != '\n') continue;
                    line++;
                    column = 1;
                }
                return new FormatException("line " + line + ", column " + column + ": " + reason + ".");
            }
        }
    }
}
