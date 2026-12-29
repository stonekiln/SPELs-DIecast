#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using DIecast.Editor.Inspectors;
using DIecast.Prefabs;
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DIecast.Editor
{
    // MoldMetadata の Inspector でスコープ型を選ぶ。型を変えると、[MoldArgument] の宣言に合わせて引数スロットが更新される。
    public sealed class MoldScopePanelTests
    {
        GameObject root;
        string folder;

        [TearDown]
        public void TearDown()
        {
            if (root) UnityEngine.Object.DestroyImmediate(root);
            if (folder != null) AssetDatabase.DeleteAsset(folder);
        }

        [Test]
        public void ChangingTheScopeTypeCreatesSlotsForItsDeclaredArguments()
        {
            MoldMetadata metadata = Mold();
            var panel = new MoldScopePanel(metadata);

            panel.ApplyScopeType(typeof(IntAndStringScope));

            Assert.That(panel.Error, Is.Null);
            Assert.That(metadata.ScopeType, Is.EqualTo(typeof(IntAndStringScope)));
            Assert.That(metadata.ArgumentSlots.Select(slot => slot.TypeId),
                Is.EquivalentTo(new[] { typeof(int).AssemblyQualifiedName, typeof(string).AssemblyQualifiedName }));
            Assert.That(metadata.ArgumentSlots.Any(slot => slot.IsAssigned), Is.False);
        }

        [Test]
        public void SlotsOfTheSameTypeKeepTheirValuesWhenTheScopeTypeChanges()
        {
            MoldMetadata metadata = Mold();
            var panel = new MoldScopePanel(metadata);
            panel.ApplyScopeType(typeof(IntAndStringScope));
            using (var serialized = new SerializedObject(metadata))
            {
                SerializedProperty slots = serialized.FindProperty("argumentSlots");
                for (int index = 0; index < slots.arraySize; index++)
                {
                    SerializedProperty element = slots.GetArrayElementAtIndex(index);
                    if (metadata.ArgumentSlots[index].TypeId != typeof(int).AssemblyQualifiedName) continue;
                    element.FindPropertyRelative("slot").FindPropertyRelative("value").intValue = 7;
                    element.FindPropertyRelative("assigned").boolValue = true;
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            panel.ApplyScopeType(typeof(IntScope));

            Assert.That(metadata.ArgumentSlots.Count, Is.EqualTo(1));
            Assert.That(metadata.ArgumentSlots[0].IsAssigned, Is.True);
            Assert.That(metadata.ArgumentSlots[0].Value, Is.EqualTo(7));
        }

        [Test]
        public void ClearingTheScopeTypeRemovesTheSlots()
        {
            MoldMetadata metadata = Mold();
            var panel = new MoldScopePanel(metadata);
            panel.ApplyScopeType(typeof(IntScope));

            panel.ApplyScopeType(null);

            Assert.That(metadata.ScopeTypeName, Is.Empty);
            Assert.That(metadata.ArgumentSlots, Is.Empty);
        }

        [Test]
        public void RuntimeOnlyArgumentHasNoSlotAndIsNotAnError()
        {
            MoldMetadata metadata = Mold();
            var panel = new MoldScopePanel(metadata);

            panel.ApplyScopeType(typeof(UnsupportedScope));

            Assert.That(metadata.ScopeType, Is.EqualTo(typeof(UnsupportedScope)));
            Assert.That(metadata.ArgumentSlots, Is.Empty);
            Assert.That(panel.Error, Is.Null);
        }

        [Test]
        public void RuntimeOnlyDiagnosisFollowsTheScopeTypeEvenAfterItWasRemembered()
        {
            MoldMetadata metadata = Mold();
            var panel = new MoldScopePanel(metadata);

            panel.ApplyScopeType(typeof(UnsupportedScope));
            Assert.That(MoldArgumentBaker.DiagnoseRuntimeOnly(metadata, out bool invalid), Does.Contain("SPELS0058"));
            Assert.That(invalid, Is.False);
            Assert.That(MoldArgumentBaker.DiagnoseRuntimeOnly(metadata, out _), Does.Contain("SPELS0058"), "2回目（覚えた結果）も同じ");

            panel.ApplyScopeType(typeof(IntScope));
            Assert.That(MoldArgumentBaker.DiagnoseRuntimeOnly(metadata, out _), Is.Null, "シリアライズできる型に変えたら診断が消える");

            panel.ApplyScopeType(typeof(UnsupportedScope));
            Assert.That(MoldArgumentBaker.DiagnoseRuntimeOnly(metadata, out _), Does.Contain("SPELS0058"), "戻せば再び出る");
        }

        [Test]
        public void EnsureMetadataAddsMoldMetadataToPrefabsThatLackIt()
        {
            folder = "Assets/MoldScopePanelTests-" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", folder.Substring("Assets/".Length));
            string path = folder + "/Plain.prefab";
            var plain = new GameObject("Plain");
            try { PrefabUtility.SaveAsPrefabAsset(plain, path); }
            finally { UnityEngine.Object.DestroyImmediate(plain); }

            MoldBaker.EnsureMetadata(new Dictionary<string, string> { ["Plain"] = path });

            Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(path).TryGetComponent(out MoldMetadata _), Is.True);
            Assert.That(MoldBaker.WrittenPrefabs.Remove(path), Is.True);
        }

        MoldMetadata Mold()
        {
            root = new GameObject("mold");
            MoldMetadata metadata = root.AddComponent<MoldMetadata>();
            metadata.EditorBake(Array.Empty<MonoBehaviour>(), Array.Empty<FactoryBinding>());
            return metadata;
        }

        public class PlainScope : LifetimeObject
        {
            protected override void Install(ContainerInstaller installer) { }
            protected override void Register(ComponentRegister register) { }
        }

        [MoldArgument(typeof(int))]
        public sealed class IntScope : PlainScope { }

        [MoldArgument(typeof(int))]
        [MoldArgument(typeof(string))]
        public sealed class IntAndStringScope : PlainScope { }

        [MoldArgument(typeof(Dictionary<int, string>))]
        public sealed class UnsupportedScope : PlainScope { }
    }
}
