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
                    break;
                }
            }
            if (!target) throw new InvalidOperationException(SpelsMessage.Format(25, typeof(T).Name + " is not in the baked component list."));
            return Builder.RegisterComponent(target);
        }
    }
}
