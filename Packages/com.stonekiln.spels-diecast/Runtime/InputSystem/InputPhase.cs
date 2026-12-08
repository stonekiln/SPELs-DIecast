namespace DIecast.Events
{
    /// <summary>
    /// 入力の位相。Input System の InputActionPhase をそのままゲームへ出さず、ゲーム側が Input System の型を知らなくて済むようにする。
    /// Hold などの Interaction を付けた Action では performed の意味が変わるので、位相は「押した」に潰さず渡す。
    /// </summary>
    public enum InputPhase { Started, Performed, Canceled }
}
