using System.Runtime.CompilerServices;

// Input System 連携は別アセンブリ（Player にも入る）なので、メッセージの書式（SpelsMessage）を使えるよう、Editor 限定にしない。
[assembly: InternalsVisibleTo("DIecast.Runtime.InputSystem")]
// テストの補助（UNITY_INCLUDE_TESTS のときだけコンパイルする）。PlayMode のテストは Player でも動くので、Editor 限定にしない。
[assembly: InternalsVisibleTo("DIecast.Testing")]

#if UNITY_EDITOR
[assembly: InternalsVisibleTo("DIecast.Editor")]
[assembly: InternalsVisibleTo("DIecast.Editor.InputSystem")]
[assembly: InternalsVisibleTo("DIecast.Tests.Editor")]
#endif
