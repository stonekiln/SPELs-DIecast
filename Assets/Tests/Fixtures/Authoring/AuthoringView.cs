using DIecast.Lifetimes;
using UnityEngine;

namespace DIecast.Tests.Fixtures.Authoring
{
    public class AuthoringView : MonoBehaviour, IReleasable
    {
        public Transform target;
        public void Release() { }
    }
}
