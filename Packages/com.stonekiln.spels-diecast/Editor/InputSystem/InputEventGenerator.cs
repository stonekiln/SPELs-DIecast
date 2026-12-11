using System.Collections.Generic;
using System.Text;
using UnityEngine.InputSystem;

namespace DIecast.Editor.InputSystem
{
    /// <summary>
    /// .inputactions から、Action ごとの record イベント・イベントの登録・橋渡しの部品・スコープ型を書き出す。
    /// 対応: Button 型（位相だけ）、Value 型で expectedControlType が Axis（float）・Integer（int）・Vector2・Vector3。
    /// 対象外: PassThrough（位相が定まらないので、手書きの橋渡しで扱う）と、型の決まらない Value。警告を返してスキップする。
    /// 生成物は文字列として返すだけで、書き込みは呼び出し側（メニュー）が行う。出力は型ごとに別ファイル（MonoBehaviour を Prefab に保存できるように）。
    /// </summary>
    public static class InputEventGenerator
    {
        public sealed class Result
        {
            /// <summary>ファイル名の接尾辞（InputEvents.cs など）→ 内容。MonoBehaviour は Prefab に保存するので、型名と同じファイル名で別ファイルにする。</summary>
            public readonly Dictionary<string, string> Files = new();
            /// <summary>全ファイルを連結した内容（確認用）。</summary>
            public string Source => string.Join("\n", Files.Values);
            public readonly List<string> Warnings = new();
            public readonly List<string> EventTypes = new();
        }

        /// <summary>
        /// 生成物の先頭に書く印。同名の既存ファイルがこの印を持つときだけ、生成器の所有物として上書きする。
        /// 利用者が自分で書いた同名のファイルを、無断で上書きしないため。
        /// </summary>
        internal const string GeneratedMarker = "// SPELs-DIecast の Input System 連携が .inputactions から生成した。";

        static readonly Dictionary<string, string> ValueTypes = new()
        {
            ["Axis"] = "float",
            ["Integer"] = "int",
            ["Vector2"] = "Vector2",
            ["Vector3"] = "Vector3",
        };

        public static Result Build(InputActionAsset asset, string baseName, string namespaceName)
        {
            var result = new Result();
            foreach (InputBindingOverlap overlap in InputBindingOverlap.Find(asset, null))
            {
                result.Warnings.Add(overlap.HigherMap + " / " + overlap.LowerMap + ": " + overlap.Path
                    + " が重複しています。同時に有効にする場合は InputMapPriority で順位を設定してください。");
            }

            var events = new List<(string type, string field, string path, string valueType)>();
            // 別の名前（"A B"/"C" と "A"/"B C"）が同じ識別子になると、生成物が型の重複でコンパイルできなくなる。
            var identifiers = new HashSet<string>(System.StringComparer.Ordinal);
            foreach (InputActionMap map in asset.actionMaps)
            {
                foreach (InputAction action in map.actions)
                {
                    if (!TryValueType(action, out string valueType, out string warning))
                    {
                        result.Warnings.Add(map.name + "/" + action.name + ": " + warning);
                        continue;
                    }
                    string identifier = Identifier(map.name) + Identifier(action.name);
                    if (!identifiers.Add(identifier))
                    {
                        result.Warnings.Add(map.name + "/" + action.name + ": 別の Action と同じ識別子（" + identifier + "）になるので生成しません。名前を変えてください。");
                        continue;
                    }
                    events.Add((identifier + "InputEvent", char.ToLowerInvariant(identifier[0]) + identifier.Substring(1) + "Events", map.name + "/" + action.name, valueType));
                }
            }
            foreach (var entry in events) result.EventTypes.Add(entry.type);
            Write(result, baseName, namespaceName, events);
            return result;
        }

        static bool TryValueType(InputAction action, out string valueType, out string warning)
        {
            valueType = null;
            warning = null;
            if (action.type == InputActionType.Button) return true;
            if (action.type == InputActionType.PassThrough)
            {
                warning = "PassThrough は位相が定まらないので生成しません（手書きの橋渡しで扱ってください）。";
                return false;
            }
            string expected = action.expectedControlType ?? string.Empty;
            if (ValueTypes.TryGetValue(expected, out valueType)) return true;
            warning = "Value 型の expectedControlType が「" + expected + "」で、値の型を決められないので生成しません（Axis・Integer・Vector2・Vector3 に対応）。";
            return false;
        }

        static void Write(Result result, string baseName, string namespaceName,
            List<(string type, string field, string path, string valueType)> events)
        {
            result.Files["InputEvents.cs"] = Wrap(namespaceName, indent =>
            {
                var code = new StringBuilder();
                foreach (var entry in events)
                {
                    string parameters = entry.valueType == null ? "InputPhase Phase" : "InputPhase Phase, " + entry.valueType + " Value";
                    code.AppendLine(indent + "public record " + entry.type + "(" + parameters + ") : EventObject;");
                }
                code.AppendLine();
                code.AppendLine(indent + "/// <summary>生成したイベントを DI に登録する。</summary>");
                code.AppendLine(indent + "public class " + baseName + "InputEventInstaller : IInstaller");
                code.AppendLine(indent + "{");
                code.AppendLine(indent + "    public void Install(IContainerBuilder builder)");
                code.AppendLine(indent + "    {");
                foreach (var entry in events) code.AppendLine(indent + "        builder.RegisterEvent<" + entry.type + ">();");
                code.AppendLine(indent + "    }");
                code.AppendLine(indent + "}");
                return code.ToString();
            });

            result.Files["InputBridge.cs"] = Wrap(namespaceName, indent =>
            {
                var code = new StringBuilder();
                code.AppendLine(indent + "/// <summary>Action の通知をイベントへ橋渡しする部品。貸出（InputMapRequester など）とは別に置き、どの Map を有効にするかは貸出側で決める。</summary>");
                code.AppendLine(indent + "public sealed class " + baseName + "InputBridge : MonoBehaviour, ISubscriberComponent");
                code.AppendLine(indent + "{");
                code.AppendLine(indent + "    InputMapLeases leases;");
                foreach (var entry in events) code.AppendLine(indent + "    EventPort<" + entry.type + "> " + entry.field + ";");
                code.AppendLine();
                code.AppendLine(indent + "    public void Injection(InjectableResolver resolver)");
                code.AppendLine(indent + "    {");
                code.AppendLine(indent + "        resolver.Inject(out leases);");
                foreach (var entry in events) code.AppendLine(indent + "        resolver.Inject(out " + entry.field + ");");
                code.AppendLine(indent + "    }");
                code.AppendLine();
                code.AppendLine(indent + "    public void Subscribe(SubscriptionContext context)");
                code.AppendLine(indent + "    {");
                foreach (var entry in events)
                {
                    string create = entry.valueType == null
                        ? "(phase, _) => new " + entry.type + "(phase)"
                        : "(phase, input) => new " + entry.type + "(phase, input.ReadValue<" + entry.valueType + ">())";
                    code.AppendLine(indent + "        InputActionBridge.Publish(leases, leases.Find(\"" + EscapeLiteral(entry.path) + "\"), " + entry.field + ",");
                    code.AppendLine(indent + "            " + create + ").AddTo(context.Lifetime);");
                }
                code.AppendLine(indent + "    }");
                code.AppendLine(indent + "}");
                return code.ToString();
            });

            result.Files["InputLifetime.cs"] = Wrap(namespaceName, indent =>
            {
                var code = new StringBuilder();
                code.AppendLine(indent + "/// <summary>この資産用のスコープ型。Mold の Inspector でスコープ型に選び、子に InputSystemHost と " + baseName + "InputBridge を付ける。</summary>");
                code.AppendLine(indent + "public class " + baseName + "InputLifetime : InputSystemLifetime");
                code.AppendLine(indent + "{");
                code.AppendLine(indent + "    protected override void Install(ContainerInstaller installer)");
                code.AppendLine(indent + "    {");
                code.AppendLine(indent + "        base.Install(installer);");
                code.AppendLine(indent + "        installer.Install<" + baseName + "InputEventInstaller>();");
                code.AppendLine(indent + "    }");
                code.AppendLine();
                code.AppendLine(indent + "    protected override void Register(ComponentRegister register)");
                code.AppendLine(indent + "    {");
                code.AppendLine(indent + "        base.Register(register);");
                code.AppendLine(indent + "        register.ComponentInChild<" + baseName + "InputBridge>();");
                code.AppendLine(indent + "    }");
                code.AppendLine(indent + "}");
                return code.ToString();
            });
        }

        static string Wrap(string namespaceName, System.Func<string, string> body)
        {
            bool hasNamespace = !string.IsNullOrEmpty(namespaceName);
            var code = new StringBuilder();
            code.AppendLine("// <auto-generated>");
            code.AppendLine(GeneratedMarker + "直接編集せず、Project ウィンドウの");
            code.AppendLine("// 「Assets > SPELs-DIecast > Generate Input Events」で作り直す。");
            code.AppendLine("// </auto-generated>");
            code.AppendLine("using DIecast.Events;");
            code.AppendLine("using DIecast.Lifetimes;");
            code.AppendLine("using DIecast.Scopes;");
            code.AppendLine("using UnityEngine;");
            code.AppendLine("using VContainer;");
            code.AppendLine("using VContainer.Unity;");
            code.AppendLine();
            if (hasNamespace)
            {
                code.AppendLine("namespace " + namespaceName);
                code.AppendLine("{");
            }
            code.Append(body(hasNamespace ? "    " : string.Empty));
            if (hasNamespace) code.AppendLine("}");
            return code.ToString();
        }

        /// <summary>
        /// 通常の文字列リテラル（"..."）の中身にできる形へ、名前をエスケープする。
        /// .inputactions は JSON で、Map 名・Action 名に引用符・円記号・改行を書ける。そのまま連結すると、生成物の構文が壊れ、名前の一部がコードとして読まれる。
        /// 通常の名前（英数字・空白・ハイフンなど）は変わらない。
        /// </summary>
        internal static string EscapeLiteral(string text)
        {
            var escaped = new StringBuilder(text.Length);
            foreach (char letter in text)
            {
                switch (letter)
                {
                    case '\\': escaped.Append("\\\\"); break;
                    case '"': escaped.Append("\\\""); break;
                    case '\n': escaped.Append("\\n"); break;
                    case '\r': escaped.Append("\\r"); break;
                    case '\t': escaped.Append("\\t"); break;
                    default:
                        // 制御文字と、行区切りとして扱われる文字（U+2028・U+2029）は、番号の形にする。
                        if (char.IsControl(letter) || letter == '\u2028' || letter == '\u2029') escaped.Append("\\u").Append(((int)letter).ToString("x4"));
                        else escaped.Append(letter);
                        break;
                }
            }
            return escaped.ToString();
        }

        /// <summary>識別子に使える PascalCase の名前にする。記号と空白は区切りとして落とす。</summary>
        public static string Identifier(string name)
        {
            var result = new StringBuilder();
            bool upperNext = true;
            foreach (char letter in name)
            {
                if (!char.IsLetterOrDigit(letter))
                {
                    upperNext = true;
                    continue;
                }
                result.Append(upperNext ? char.ToUpperInvariant(letter) : letter);
                upperNext = false;
            }
            if (result.Length == 0 || char.IsDigit(result[0])) result.Insert(0, '_');
            return result.ToString();
        }
    }
}
