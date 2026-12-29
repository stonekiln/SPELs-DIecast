using DIecast.Lifetimes;
using DIecast.Prefabs;
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using DIecast.Testing;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace DIecast.Editor
{
    // 2.0.0 で公開範囲を確定した。ここで公開をやめた型とメンバーが、戻っていないことを確かめる。
    public class PublicSurfaceTests
    {
        const BindingFlags Public = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

        // 決定事項の 2.0.0 の表（docs/spels-next-prep/decisions-1.3.0-2.0.0.md）の型。
        static readonly string[] Internal =
        {
            "LifetimeOwnership", "LifetimeArguments", "LifecycleRunner", "LifecycleParticipants",
            "LifetimePoolStorage`1", "LifetimePool", "FactoryBinding", "EventHubMetadata", "PrefabCatalog",
            "MoldEntry", "MoldDependency", "MoldSceneBootstrap", "MoldBaker", "MoldBuildGuard",
        };

        static IEnumerable<Type> Exported()
        {
            List<Assembly> assemblies = new()
            {
                typeof(LifetimeObject).Assembly, typeof(MoldAuthoring).Assembly, typeof(MoldTestHost).Assembly,
            };
            foreach (string name in new[] { "DIecast.Runtime.InputSystem", "DIecast.Runtime.InputSystem.UI", "DIecast.Editor.InputSystem" })
            {
                Assembly assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(candidate => candidate.GetName().Name == name);
                if (assembly != null) assemblies.Add(assembly);
            }
            return assemblies.SelectMany(assembly => assembly.GetExportedTypes());
        }

        [Test]
        public void TheTypesThatLeftThePublicApiStayInternal()
            => Assert.That(Exported().Select(type => type.Name).Intersect(Internal), Is.Empty);

        [Test]
        public void TheObjectsThatSPELsHandsOutCannotBeConstructed()
        {
            foreach (Type type in new[] { typeof(SpawnerBuilder), typeof(ComponentRegister), typeof(ContainerInstaller) })
            {
                Assert.That(type.GetConstructors(), Is.Empty, type.Name);
            }
        }

        [Test]
        public void TheMembersThatLeftThePublicApiStayInternal()
        {
            Assert.That(typeof(UsageLifetime).GetMethod("Dispose", Public), Is.Null, "Dispose は IDisposable の明示的な実装");
            Assert.That(typeof(IDisposable).IsAssignableFrom(typeof(UsageLifetime)), Is.True);
            Assert.That(typeof(LifetimeObject).GetMember("ChildObjects", Public), Is.Empty);
            Assert.That(typeof(MoldMetadata).GetMember("Bindings", Public), Is.Empty);
            Assert.That(typeof(MoldMetadata).GetMember("EditorBake", Public), Is.Empty);
        }

        // 1.x の予告はすべて 2.0.0 で実行した。非推奨のまま公開に残るものはない。
        [Test]
        public void NothingPublicIsStillMarkedObsolete()
        {
            string[] marked = Exported()
                .SelectMany(type => type.GetMembers(Public | BindingFlags.DeclaredOnly).Append(type))
                .Where(member => member.IsDefined(typeof(ObsoleteAttribute), false))
                .Select(member => member.DeclaringType?.Name + "." + member.Name)
                .ToArray();
            Assert.That(marked, Is.Empty);
        }
    }
}
