using DIecast.Testing;
using NUnit.Framework;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor.Compilation;
using UnityEngine.TestTools;

namespace DIecast.Editor
{
    public sealed class TestingReferenceAnalyzerTests
    {
        const string Folder = "Temp/SpelsTestingAnalyzer";
        const string Dll = "Packages/com.stonekiln.spels-diecast/Analyzers/DIecast.Compat.Generator.dll";

        // ゲーム本体（asmdef のないアセンブリ）の名前でコンパイルしたときだけ、エラーにする。
        [UnityTest]
        public IEnumerator GameAssemblyCannotUseTheTestingHelpers([Values("Assembly-CSharp", "Assembly-CSharp-firstpass")] string name)
        {
            List<CompilerMessage> messages = new();
            yield return Compile(name, messages);
            CompilerMessage[] errors = messages.Where(message => message.type == CompilerMessageType.Error).ToArray();
            Assert.That(errors, Is.Not.Empty);
            Assert.That(errors.Select(message => message.message), Has.All.Contains("SPELS0127").And.All.Contains("ComponentTestHost"));
        }

        [UnityTest]
        public IEnumerator EditorAndTestAssembliesCanUseTheTestingHelpers([Values("Assembly-CSharp-Editor", "Game.Tests")] string name)
        {
            List<CompilerMessage> messages = new();
            yield return Compile(name, messages);
            Assert.That(messages.Where(message => message.type == CompilerMessageType.Error).Select(message => message.message), Is.Empty);
        }

        static IEnumerator Compile(string name, List<CompilerMessage> messages)
        {
            string folder = Folder + "/" + name;
            Directory.CreateDirectory(folder);
            string source = folder + "/Probe.cs";
            File.WriteAllText(source, "public static class Probe { public static System.Type Host => typeof(DIecast.Testing.ComponentTestHost); }\n");
#pragma warning disable 0618 // AssemblyBuilder は非推奨の予告中だが、生成器を指定してコンパイルする手段がほかにない。
            AssemblyBuilder builder = new(folder + "/" + name + ".dll", source)
            {
                additionalReferences = new[] { typeof(ComponentTestHost).Assembly.Location },
                flags = AssemblyBuilderFlags.EditorAssembly,
                compilerOptions = new ScriptCompilerOptions { RoslynAnalyzerDllPaths = new[] { Path.GetFullPath(Dll) } },
            };
#pragma warning restore 0618
            bool finished = false;
            builder.buildFinished += (_, result) =>
            {
                messages.AddRange(result);
                finished = true;
            };
            Assert.That(builder.Build(), Is.True, "AssemblyBuilder did not start");
            while (!finished) yield return null;
        }
    }
}
