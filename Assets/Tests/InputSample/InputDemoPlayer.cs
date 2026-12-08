using DIecast.Lifetimes;
using DIecast.Prefabs;
using System;
using DIecast.Scopes;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DIecast.Tests.InputSample
{
    /// <summary>Gameplay Map を借りる側。Tab で Menu を生成する。</summary>
    public sealed class InputDemoPlayer : MonoBehaviour, ISubscriberComponent, ILifetimeSpawner
    {
        [Mold("InputDemo/Menu")]
        Factory<Func<InputDemoMenu>> menuFactory;

        InputMapLender input;
        InputDemoMenu menu;

        public int AttackCount { get; private set; }
        public Vector2 Move { get; private set; }
        public InputDemoMenu Menu => menu;

        public void SpawnConfigure(SpawnerBuilder builder)
        {
            builder.Register().Inject(out menuFactory);
        }

        public void Injection(InjectableResolver resolver)
        {
            resolver.Inject(out input);
        }

        public void Subscribe(SubscriptionContext context)
        {
            input.Find("Gameplay/Attack").OnPerformed().Subscribe(_ =>
            {
                AttackCount++;
                Debug.Log($"Input Demo: Attack ({AttackCount})", this);
            }).AddTo(context.Lifetime);

            InputAction move = input.Find("Gameplay/Move");
            move.OnPerformed().Merge(move.OnCanceled()).Subscribe(value =>
            {
                Move = value.ReadValue<Vector2>();
                Debug.Log($"Input Demo: Move {Move}", this);
            }).AddTo(context.Lifetime);

            input.Find("Gameplay/OpenMenu").OnPerformed().Subscribe(_ =>
            {
                if (!menu || !menu.IsOpen) menu = menuFactory.Spawn();
            }).AddTo(context.Lifetime);

            // 購読の後に借りる。
            input.Borrow("Gameplay").AddTo(context.Lifetime);
        }
    }
}
