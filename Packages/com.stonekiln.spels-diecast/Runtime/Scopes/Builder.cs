using DIecast.Prefabs;
using DIecast.Prefabs.Molds;
using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;
using VContainer.Unity;
using DIecast.Scopes.Messages;

namespace DIecast.Scopes
{
    /// <summary>
    /// コンテナをインストールするためのクラス
    /// </summary>
    public class ContainerInstaller
    {
        IContainerBuilder Builder { get; init; }
        [Obsolete("Use the ContainerInstaller passed to LifetimeObject.Install. This constructor becomes internal in 2.0.0.")]
        public ContainerInstaller(IContainerBuilder builder)
        {
            Builder = builder;
        }
        /// <summary>
        /// IInstallerが実装されたコンテナクラスをインストールする
        /// </summary>
        /// <typeparam name="T">インストールする対象となるコンテナクラスの種類</typeparam>
        public void Install<T>() where T : IInstaller, new()
        {
            new T().Install(Builder);
        }
    }

    /// <summary>
    /// ヒエラルキー上のインスタンスをDI登録するためのクラス
    /// </summary>
    public class ComponentRegister
    {
        IContainerBuilder Builder { get; init; }
        MoldMetadata Metadata { get; init; }
        // 手で登録した部品の番号。先頭の 64 個は割り当てなしで覚える。
        ulong registeredByHand;
        bool[] registeredByHandRest;
        bool isAutoRequested;
        [Obsolete("Use the ComponentRegister passed to LifetimeObject.Register. This constructor becomes internal in 2.0.0.")]
        public ComponentRegister(IContainerBuilder builder, MoldMetadata metadata)
        {
            Builder = builder;
            Metadata = metadata;
        }
        /// <summary>
        /// そのLifetimeObjectの配下にあるComponentを探してDI登録する
        /// </summary>
        /// <typeparam name="T">MonoBehaviourの種類</typeparam>
        public RegistrationBuilder ComponentInChild<T>() where T : MonoBehaviour
        {
            // 最初に型が一致したものを使う（LINQ の列挙子を作らない）。破棄済みでも一致したら、下で未保存と同じ扱いにする。
            MonoBehaviour[] components = Metadata.ComponentArray;
            T target = null;
            for (int index = 0; index < components.Length; index++)
            {
                if (components[index] is T match)
                {
                    target = match;
                    MarkRegisteredByHand(index);
                    break;
                }
            }
            if (!target) throw new InvalidOperationException(SpelsMessage.Format(25, typeof(T).Name + " is not in the baked component list."));
            return Builder.RegisterComponent(target);
        }

        internal void RequestAutoRegistration() => isAutoRequested = true;

        // Register の後に呼ぶ。手で登録した部品を除けるように、呼ばれた順に依らず最後にまとめて登録する。
        internal void AddAutoRegistrations()
        {
            if (!isAutoRequested) return;
            int[] indices = Metadata.AutoComponentArray;
            MonoBehaviour[] components = Metadata.ComponentArray;
            List<MonoBehaviour> targets = null;
            foreach (int index in indices)
            {
                MonoBehaviour component = components[index];
                if (!component || IsRegisteredByHand(index)) continue;
                Builder.RegisterInstance((object)component, component.GetType());
                (targets ??= new(indices.Length)).Add(component);
            }
            // RegisterComponent と同じく、構築の直後に [Inject] を1回だけ行う。
            if (targets != null) Builder.RegisterBuildCallback(container =>
            {
                foreach (MonoBehaviour target in targets) container.Inject(target);
            });
        }

        void MarkRegisteredByHand(int index)
        {
            if (index < 64) registeredByHand |= 1UL << index;
            else (registeredByHandRest ??= new bool[Metadata.ComponentArray.Length])[index] = true;
        }

        bool IsRegisteredByHand(int index)
            => index < 64 ? (registeredByHand & (1UL << index)) != 0 : registeredByHandRest != null && registeredByHandRest[index];
    }
}
