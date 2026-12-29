using DIecast.Scopes;
using DIecast.Testing;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace DIecast.Editor
{
    // 2.0.0 の移行は「1.5.0 で警告を 0 にする → 2.0.0 に上げる」の2段で済む形を守る。
    public class ObsoleteSurfaceTests
    {
        const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        // 決定事項の 2.0.0 の表（docs/spels-next-prep/decisions-1.3.0-2.0.0.md）の型。
        static readonly string[] Announced =
        {
            "LifetimeOwnership", "LifetimeArguments", "LifecycleRunner", "LifecycleParticipants",
            "LifetimePoolStorage`1", "LifetimePool", "FactoryBinding", "EventHubMetadata", "PrefabCatalog",
            "MoldEntry", "MoldDependency", "MoldSceneBootstrap", "MoldBaker", "MoldBuildGuard",
        };

        static IEnumerable<Assembly> Assemblies()
        {
            yield return typeof(LifetimeObject).Assembly;
            yield return typeof(MoldAuthoring).Assembly;
            yield return typeof(MoldTestHost).Assembly;
            foreach (string name in new[] { "DIecast.Runtime.InputSystem", "DIecast.Runtime.InputSystem.UI", "DIecast.Editor.InputSystem" })
            {
                Assembly assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(candidate => candidate.GetName().Name == name);
                if (assembly != null) yield return assembly;
            }
        }

        [Test]
        public void TheTypesLeavingThePublicApiAreAnnounced()
        {
            Type[] exported = Assemblies().SelectMany(assembly => assembly.GetExportedTypes()).ToArray();
            foreach (string name in Announced)
            {
                Type type = exported.Single(candidate => candidate.Name == name);
                Assert.That(type.GetCustomAttribute<ObsoleteAttribute>()?.Message, Does.Contain("2.0.0"), name);
            }
        }

        [Test]
        public void NoMemberThatStaysPublicExposesAnAnnouncedType()
        {
            List<string> found = new();
            foreach (Type type in Assemblies().SelectMany(assembly => assembly.GetExportedTypes()))
            {
                if (IsAnnounced(type)) continue;
                if (IsAnnouncedInSignature(type.BaseType)) found.Add(type.FullName + " : " + type.BaseType);
                found.AddRange(type.GetInterfaces().Where(IsAnnouncedInSignature).Select(contract => type.FullName + " : " + contract));
                foreach (MemberInfo member in type.GetMembers(Declared))
                {
                    if (member.IsDefined(typeof(ObsoleteAttribute), false)) continue;
                    if (SignatureOf(member).Any(IsAnnouncedInSignature)) found.Add(type.FullName + "." + member.Name);
                }
            }
            Assert.That(found, Is.Empty);
        }

        static bool IsAnnounced(Type type)
        {
            for (Type current = type; current != null; current = current.DeclaringType)
            {
                if (current.IsDefined(typeof(ObsoleteAttribute), false)) return true;
            }
            return false;
        }

        static bool IsAnnouncedInSignature(Type type)
        {
            if (type == null || type.IsGenericParameter) return false;
            if (type.HasElementType) return IsAnnouncedInSignature(type.GetElementType());
            if (type.IsGenericType && type.GetGenericArguments().Any(IsAnnouncedInSignature)) return true;
            return IsAnnounced(type.IsGenericType ? type.GetGenericTypeDefinition() : type);
        }

        // 利用者から見える（public か protected の）メンバーが、署名に使う型。
        static IEnumerable<Type> SignatureOf(MemberInfo member) => member switch
        {
            FieldInfo field when field.IsPublic || field.IsFamily || field.IsFamilyOrAssembly => new[] { field.FieldType },
            MethodBase method when (method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly) && !method.IsSpecialName
                => Parameters(method),
            ConstructorInfo constructor when constructor.IsPublic || constructor.IsFamily => Parameters(constructor),
            PropertyInfo property when property.GetAccessors().Length > 0
                => property.GetIndexParameters().Select(parameter => parameter.ParameterType).Append(property.PropertyType),
            EventInfo evt when evt.AddMethod?.IsPublic == true => new[] { evt.EventHandlerType },
            _ => Type.EmptyTypes,
        };

        static IEnumerable<Type> Parameters(MethodBase method)
        {
            IEnumerable<Type> types = method.GetParameters().Select(parameter => parameter.ParameterType);
            return method is MethodInfo info ? types.Append(info.ReturnType) : types;
        }
    }
}
