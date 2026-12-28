using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DIecast.Editor.Settings;
using DIecast.Prefabs.Catalogs;
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using DIecast.Scopes.Messages;
using DIecast.Scopes.Roots;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace DIecast.Editor
{
    /// <summary><see cref="MoldAuthoring.GenerateScripts"/> の指定。指定しない項目は、Project Settings の値と Prefab の名前から決める。</summary>
    public sealed class MoldScriptOptions
    {
        /// <summary>クラス名。null なら「Prefab の名前 + Lifetime」。</summary>
        public string ClassName;
        /// <summary>置き場所（Assets 起点）。null なら設定の値。"{name}" は Prefab の名前に置き換える。</summary>
        public string Folder;
        /// <summary>名前空間。null なら設定の値、空なら付けない。"{name}" は Prefab の名前に置き換える。</summary>
        public string Namespace;
        /// <summary>スコープが受け取る引数の型。指定した型に [MoldArgument] を付ける。</summary>
        public Type[] ArgumentTypes;
        /// <summary>イベントと Installer のファイルも作り、生成する Lifetime で登録する。</summary>
        public bool WithEvents;
        /// <summary>指定すると、ファイルを作らず、この型をスコープ型に設定する。</summary>
        public Type ExistingScopeType;
    }

    internal enum MoldScriptState
    {
        /// <summary>スコープ型が未設定。</summary>
        NotGenerated,
        /// <summary>未設定で、名前が合うスコープ型が1つだけある。</summary>
        CandidateFound,
        /// <summary>生成したスクリプトのコンパイル後に設定する。</summary>
        Compiling,
        Configured,
        /// <summary>設定した型が見つからない（改名・削除）。</summary>
        TypeNotFound
    }

    public static partial class MoldAuthoring
    {
        // コンパイルをまたいで覚える。画面なしで Unity を起動し直しても続けられるよう、Library に置く。
        const string PendingPath = "Library/SPELs-DIecast/pending-scripts.txt";

        internal sealed class PendingScript
        {
            internal string MoldPath;
            internal string TypeName;
            internal string[] Files;
        }

        /// <summary>
        /// Mold の Lifetime のスクリプトを1回だけ書き出す。コンパイルの後に、その型をスコープ型に設定して事前生成する
        /// （画面なしでは、次の起動か <see cref="ApplyPendingScripts"/> で行う）。同じ名前のファイルや型があれば、何も書かずに止める。
        /// 書き出したファイルの資産パスを返す。
        /// </summary>
        public static IReadOnlyList<string> GenerateScripts(string moldPath, MoldScriptOptions options = null)
        {
            RequireEditMode();
            options ??= new MoldScriptOptions();
            string logicalPath = MoldPath.Normalize(moldPath);
            string assetPath = RequireExisting(logicalPath);
            if (options.ExistingScopeType != null)
            {
                SetScopeType(logicalPath, options.ExistingScopeType);
                return Array.Empty<string>();
            }

            string prefabName = Identifier(Path.GetFileNameWithoutExtension(assetPath));
            string className = options.ClassName ?? prefabName + "Lifetime";
            string scriptNamespace = (options.Namespace ?? MoldSettings.ScriptNamespace).Replace("{name}", prefabName);
            string folder = (options.Folder ?? MoldSettings.ScriptFolder).Replace("{name}", prefabName).Replace('\\', '/').TrimEnd('/');
            RequireIdentifier(className, "class name");
            if (scriptNamespace.Length != 0)
            {
                foreach (string part in scriptNamespace.Split('.')) RequireIdentifier(part, "namespace");
            }
            if (folder != "Assets" && !folder.StartsWith("Assets/", StringComparison.Ordinal))
                throw new ArgumentException(SpelsMessage.Format(124, "The script folder must be under Assets: " + folder), nameof(options));

            SortedDictionary<string, string> sources = BuildSources(className, scriptNamespace, options.ArgumentTypes, options.WithEvents);
            string prefix = scriptNamespace.Length == 0 ? string.Empty : scriptNamespace + ".";
            foreach (string fileName in sources.Keys)
            {
                if (File.Exists(folder + "/" + fileName))
                    throw new InvalidOperationException(SpelsMessage.Format(124, "A script already exists: " + folder + "/" + fileName));
            }
            foreach (string typeName in sources.Keys.Select(fileName => prefix + Path.GetFileNameWithoutExtension(fileName)))
            {
                if (FindType(typeName) != null) throw new InvalidOperationException(SpelsMessage.Format(124, "A type with this name already exists: " + typeName));
            }

            List<string> written = new();
            foreach (KeyValuePair<string, string> source in sources)
            {
                AtomicTextFile.Write(MoldSettings.FullPath(folder + "/" + source.Key), source.Value);
                written.Add(folder + "/" + source.Key);
            }
            List<PendingScript> pending = ReadPending();
            pending.RemoveAll(item => item.MoldPath == logicalPath);
            pending.Add(new PendingScript { MoldPath = logicalPath, TypeName = prefix + className, Files = written.ToArray() });
            WritePending(pending);
            AssetDatabase.Refresh();
            return written;
        }

        /// <summary>生成したスクリプトがコンパイルできていれば、スコープ型に設定して事前生成する。設定した Mold の数を返す。</summary>
        public static int ApplyPendingScripts()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorUtility.scriptCompilationFailed) return 0;
            List<PendingScript> pending = ReadPending();
            if (pending.Count == 0) return 0;
            int applied = 0;
            List<PendingScript> waiting = new();
            foreach (PendingScript item in pending)
            {
                Type type = FindType(item.TypeName);
                if (type == null)
                {
                    // まだコンパイルされていないものは残す。ファイルが消されたものは忘れる。
                    if (item.Files.Any(File.Exists)) waiting.Add(item);
                    continue;
                }
                try
                {
                    SetScopeType(item.MoldPath, type);
                    applied++;
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
            WritePending(waiting);
            return applied;
        }

        /// <summary>コンパイル待ちをやめる。<paramref name="deleteFiles"/> なら、書き出したスクリプトも消す。</summary>
        internal static void CancelPending(string logicalPath, bool deleteFiles)
        {
            List<PendingScript> pending = ReadPending();
            foreach (PendingScript item in pending.Where(item => item.MoldPath == logicalPath))
            {
                if (!deleteFiles) continue;
                foreach (string file in item.Files) AssetDatabase.DeleteAsset(file);
            }
            pending.RemoveAll(item => item.MoldPath == logicalPath);
            WritePending(pending);
        }

        [UnityEditor.Callbacks.DidReloadScripts]
        static void ApplyAfterCompile()
        {
            if (File.Exists(MoldSettings.FullPath(PendingPath))) EditorApplication.delayCall += () => ApplyPendingScripts();
        }

        /// <summary>Mold のスコープ型を設定して、事前生成して保存する。失敗したら保存しない。</summary>
        internal static void SetScopeType(string logicalPath, Type scopeType)
        {
            string assetPath = RequireExisting(logicalPath);
            GameObject root = PrefabUtility.LoadPrefabContents(assetPath);
            try
            {
                Prepare(root, scopeType, logicalPath, assetPath);
                Save(root, assetPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        internal static MoldScriptState StateOf(MoldMetadata metadata, string logicalPath, ICollection<string> pending, out Type candidate)
        {
            candidate = null;
            if (pending.Contains(logicalPath)) return MoldScriptState.Compiling;
            if (metadata && metadata.ScopeType != null) return MoldScriptState.Configured;
            if (metadata && !string.IsNullOrEmpty(metadata.ScopeTypeName)) return MoldScriptState.TypeNotFound;
            candidate = FindCandidate(Identifier(logicalPath.Substring(logicalPath.LastIndexOf('/') + 1)) + "Lifetime");
            return candidate == null ? MoldScriptState.NotGenerated : MoldScriptState.CandidateFound;
        }

        internal static HashSet<string> PendingMolds() => new(ReadPending().Select(item => item.MoldPath), StringComparer.Ordinal);

        // スコープ型にできる型のうち、名前が合うものが1つだけならそれを返す。
        static Type FindCandidate(string className)
        {
            HashSet<string> playerAssemblies = new(CompilationPipeline.GetAssemblies(AssembliesType.Player).Select(assembly => assembly.name));
            Type[] matches = TypeCache.GetTypesDerivedFrom<LifetimeObject>()
                .Where(type => type.Name == className && !type.IsAbstract && !type.ContainsGenericParameters && type != typeof(RootLifetimeScope)
                    && playerAssemblies.Contains(type.Assembly.GetName().Name)).Take(2).ToArray();
            return matches.Length == 1 ? matches[0] : null;
        }

        static Type FindType(string fullName)
            => AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType(fullName, throwOnError: false)).FirstOrDefault(type => type != null);

        // Prefab の名前を、C# の識別子にする。
        internal static string Identifier(string name)
        {
            StringBuilder result = new();
            foreach (char letter in name)
            {
                if (char.IsLetterOrDigit(letter) || letter == '_') result.Append(letter);
            }
            if (result.Length == 0 || char.IsDigit(result[0])) result.Insert(0, '_');
            return result.ToString();
        }

        static void RequireIdentifier(string value, string what)
        {
            if (string.IsNullOrEmpty(value) || value != Identifier(value))
                throw new ArgumentException(SpelsMessage.Format(124, "The " + what + " is not a valid C# name: " + value));
        }

        // ファイル名と中身。中身は、手で書いたスクリプトと同じ扱いになる普通のコード。
        internal static SortedDictionary<string, string> BuildSources(string className, string scriptNamespace, Type[] argumentTypes, bool withEvents)
        {
            argumentTypes ??= Array.Empty<Type>();
            SortedDictionary<string, string> sources = new(StringComparer.Ordinal);
            string baseName = className.EndsWith("Lifetime", StringComparison.Ordinal) && className.Length > "Lifetime".Length
                ? className.Substring(0, className.Length - "Lifetime".Length) : className;

            List<string> usings = new() { "DIecast.Scopes" };
            if (argumentTypes.Length != 0) usings.Add("DIecast.Prefabs");
            List<string> body = argumentTypes.Select(type => "[MoldArgument(typeof(" + TypeName(type) + "))]").ToList();
            body.Add("public class " + className + " : LifetimeObject");
            body.Add("{");
            if (withEvents) body.Add("    protected override void Install(ContainerInstaller installer) => installer.Install<" + baseName + "EventInstaller>();");
            body.Add("}");
            sources.Add(className + ".cs", Source(usings, scriptNamespace, body));

            if (withEvents)
            {
                sources.Add(baseName + "EventInstaller.cs", Source(new List<string> { "DIecast.Events", "VContainer", "VContainer.Unity" }, scriptNamespace, new List<string>
                {
                    "public class " + baseName + "EventInstaller : IInstaller",
                    "{",
                    "    public void Install(IContainerBuilder builder)",
                    "    {",
                    "        builder.RegisterEvent<" + baseName + "Event>();",
                    "    }",
                    "}"
                }));
                sources.Add(baseName + "Event.cs", Source(new List<string> { "DIecast.Events" }, scriptNamespace,
                    new List<string> { "public record " + baseName + "Event : EventObject;" }));
            }
            return sources;
        }

        static string Source(List<string> usings, string scriptNamespace, List<string> body)
        {
            StringBuilder code = new();
            foreach (string name in usings.OrderBy(name => name, StringComparer.Ordinal)) code.Append("using ").Append(name).Append(";\n");
            code.Append('\n');
            string indent = string.Empty;
            if (scriptNamespace.Length != 0)
            {
                code.Append("namespace ").Append(scriptNamespace).Append("\n{\n");
                indent = "    ";
            }
            foreach (string line in body) code.Append(indent).Append(line).Append('\n');
            if (scriptNamespace.Length != 0) code.Append("}\n");
            return code.ToString();
        }

        static string TypeName(Type type)
        {
            if (type == null || type.IsGenericType || type.IsArray || string.IsNullOrEmpty(type.FullName))
                throw new ArgumentException(SpelsMessage.Format(124, "Use a non-generic named type as a Mold argument: " + type));
            return "global::" + type.FullName.Replace('+', '.');
        }

        static List<PendingScript> ReadPending()
        {
            List<PendingScript> result = new();
            string path = MoldSettings.FullPath(PendingPath);
            if (!File.Exists(path)) return result;
            foreach (string line in File.ReadAllLines(path))
            {
                string[] parts = line.Split('\t');
                if (parts.Length == 3) result.Add(new PendingScript { MoldPath = parts[0], TypeName = parts[1], Files = parts[2].Split('|') });
            }
            return result;
        }

        internal static void WritePending(List<PendingScript> pending)
        {
            string path = MoldSettings.FullPath(PendingPath);
            if (pending.Count == 0)
            {
                if (File.Exists(path)) File.Delete(path);
                return;
            }
            AtomicTextFile.Write(path, string.Concat(pending.Select(item => item.MoldPath + "\t" + item.TypeName + "\t" + string.Join("|", item.Files) + "\n")));
        }
    }
}
