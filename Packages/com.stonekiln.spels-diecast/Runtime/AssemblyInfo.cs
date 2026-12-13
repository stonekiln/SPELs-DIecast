using System.Runtime.CompilerServices;

// Input System 連携は別アセンブリ（Player にも入る）なので、メッセージの書式（SpelsMessage）を使えるよう、Editor 限定にしない。
[assembly: InternalsVisibleTo("DIecast.Runtime.InputSystem")]

#if UNITY_EDITOR
[assembly: InternalsVisibleTo("DIecast.Editor")]
[assembly: InternalsVisibleTo("DIecast.Editor.InputSystem")]
[assembly: InternalsVisibleTo("DIecast.Tests.Editor")]
#endif
