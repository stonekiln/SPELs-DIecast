using DIecast.Lifetimes;
using DIecast.Scopes;
using System;
using UnityEngine;

namespace DIecast.Tests.Fixtures.MoldInspector
{
    [Serializable]
    public sealed class MoldInspectorDemoLabel
    {
        [SerializeField] string name;

        public string Name => name;

        public MoldInspectorDemoLabel(string name) => this.name = name;
    }

    public sealed class MoldInspectorDemoView : MonoBehaviour, IViewUpdater
    {
        MoldInspectorDemoLabel label;

        public void Injection(InjectableResolver resolver) => resolver.Inject(out label);

        public void UpdateView(ViewContext context)
            => Debug.Log($"Mold Inspector Demo: {label.Name} / UpdateView", this);
    }
}
