using DIecast.Lifetimes;
using DIecast.Scopes;
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer;
using VContainer.Unity;

namespace DIecast.Events
{
    /// <summary>貸出を DI に登録する。スコープの Install から呼ぶ（<c>installer.Install&lt;InputSystemInstaller&gt;()</c>）。</summary>
    public class InputSystemInstaller : IInstaller
    {
        public void Install(IContainerBuilder builder)
        {
            builder.Register(resolver => resolver.Resolve<InputSystemHost>().Leases, VContainer.Lifetime.Singleton);
        }
    }
}
