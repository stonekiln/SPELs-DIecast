using DIecast.Lifetimes;
using DIecast.Scopes;
using UnityEngine;
using VContainer;

namespace Layer1Perf
{
    public sealed class LadderPayload { }

    [UnityEngine.Scripting.Preserve]
    public sealed class LadderPart : MonoBehaviour, IInjectable
    {
        [SerializeField] bool primary;
        LadderPayload payload;
        internal LifecycleEventHub Events { get; private set; }
        internal bool Injected => payload != null;
        public void SetPrimary(bool value) => primary = value;

        [Inject, UnityEngine.Scripting.Preserve]
        public void SetPayload(LadderPayload value) => payload = value;

        public void Injection(InjectableResolver resolver)
        {
            resolver.Inject(out payload);
            if (primary)
            {
                resolver.Inject(out LifecycleEventHub events);
                Events = events;
            }
        }
    }
}
