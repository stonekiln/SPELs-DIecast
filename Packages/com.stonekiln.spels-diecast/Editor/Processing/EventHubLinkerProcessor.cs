#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を、中身として使う。
using DIecast.Events;
using DIecast.Events.Registration;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Compilation;
using UnityEditor.UnityLinker;
using UnityEngine;
using DIecast.Scopes.Messages;

namespace DIecast.Editor.Processing
{
    /// <summary>
    /// Hubの追加時に保持設定を手作業で更新せずに済むよう、ビルドごとに生成する。
    /// </summary>
    public sealed class EventHubLinkerProcessor : IUnityLinkerProcessor
    {
        public int callbackOrder => 0;

        public string GenerateAdditionalLinkXmlFile(BuildReport report, UnityLinkerBuildPipelineData buildData)
        {
            Assembly[] playerAssemblies = CompilationPipeline.GetAssemblies(AssembliesType.Player);
            HashSet<string> playerAssemblyNames = new(playerAssemblies.Select(assembly => assembly.name));
            foreach (Assembly assembly in playerAssemblies)
            {
                foreach (string referencePath in assembly.compiledAssemblyReferences)
                    playerAssemblyNames.Add(Path.GetFileNameWithoutExtension(referencePath));
            }

            Type[] hubTypes = TypeCache.GetTypesWithAttribute<EventHubAttribute>()
                .Where(hubType => playerAssemblyNames.Contains(hubType.Assembly.GetName().Name)).ToArray();

            XDocument document;
            try
            {
                document = CreateDocument(hubTypes, MoldBaker.ScopeTypes());
            }
            catch (InvalidOperationException exception)
            {
                throw new BuildFailedException(SpelsMessage.Format(82, $"Cannot generate the EventHub retention settings: {exception.Message}"));
            }

            // 既存のlink.xmlとAssetsを変更せず、このビルドの追加設定として渡す。
            string outputPath = Path.GetFullPath(Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Temp", "SPELs-DIecast", buildData.target.ToString(), "link.xml"));
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
            using (XmlWriter writer = XmlWriter.Create(outputPath, new XmlWriterSettings
            {
                Encoding = new UTF8Encoding(false),
                Indent = true,
                NewLineChars = "\n"
            }))
                document.Save(writer);

            return outputPath;
        }

        internal static XDocument CreateDocument(IEnumerable<Type> hubTypes, IEnumerable<Type> scopeTypes = null)
        {
            // Hubを使わずRegisterEventだけで登録するEventPortも保持する。
            HashSet<Type> preservedTypes = new() { typeof(EventPort<>), typeof(EventHubAttribute) };
            // スコープ型は MoldMetadata に型名の文字列で保存し、実行時に AddComponent するだけで、コードからは参照されない。
            // 型の参照を持つ Register<TScope> を廃止したので、IL2CPP のストリッピングで消えないよう保持する。
            if (scopeTypes != null) preservedTypes.UnionWith(scopeTypes);
            HashSet<Type> visitedHubs = new();
            foreach (Type hubType in hubTypes) Visit(hubType);

            XElement linker = new("linker");
            foreach (IGrouping<string, Type> assemblyGroup in preservedTypes
                .GroupBy(preservedType => preservedType.Assembly.GetName().Name)
                .OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                XElement assemblyElement = new("assembly", new XAttribute("fullname", assemblyGroup.Key));
                foreach (Type preservedType in assemblyGroup.OrderBy(candidate => candidate.FullName, StringComparer.Ordinal))
                {
                    assemblyElement.Add(
                        new XElement("type", new XAttribute("fullname", preservedType.FullName.Replace('+', '/')),
                        new XAttribute("preserve", "all")));
                }
                // 型ごとに Add すると、親を持つ要素が毎回複製されて assembly が重複する。アセンブリごとに1回だけ追加する。
                linker.Add(assemblyElement);
            }

            return new XDocument(linker);

            void Visit(Type hubType)
            {
                Type definitionType = hubType.IsGenericType ? hubType.GetGenericTypeDefinition() : hubType;
                if (!visitedHubs.Add(definitionType)) return;

                EventHubMetadata metadata = EventHubMetadata.Get(definitionType);
                // 派生Hubの保持だけでは、基底型にあるprivateなInjectメソッドを保持できない。
                for (Type declaringType = definitionType; declaringType != null && declaringType != typeof(object);
                     declaringType = declaringType.BaseType)
                    preservedTypes.Add(declaringType.IsGenericType ? declaringType.GetGenericTypeDefinition() : declaringType);
                foreach (Type dependencyType in metadata.Dependencies)
                {
                    if (dependencyType.IsGenericType && dependencyType.GetGenericTypeDefinition() == typeof(EventPort<>))
                        continue;
                    Visit(dependencyType);
                }
            }
        }
    }
}
