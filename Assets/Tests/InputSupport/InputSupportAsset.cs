using UnityEngine;
using UnityEngine.InputSystem;

namespace DIecast.Tests.InputSupport
{
    /// <summary>試験用の Action 資産をコードで作る（資産の読み込みに頼らない）。</summary>
    static class InputSupportAsset
    {
        public const string Gameplay = "Gameplay";
        public const string Menu = "Menu";

        // Gameplay: Fire と Charge が同じキー（space）。同じ Map に Value があると、Enable 直後に押されていたキーで Button の初期通知も出る（実験 E2）。
        // Confirm は Gameplay と Menu が同じキー（enter）を bind する。優先順位の試験に使う。
        public static InputActionAsset Create()
        {
            InputActionAsset asset = ScriptableObject.CreateInstance<InputActionAsset>();
            InputActionMap gameplay = asset.AddActionMap(Gameplay);
            gameplay.AddAction("Confirm", InputActionType.Button, "<Keyboard>/enter");
            gameplay.AddAction("Fire", InputActionType.Button, "<Keyboard>/space");
            gameplay.AddAction("Charge", InputActionType.Value, "<Keyboard>/space", expectedControlLayout: "Axis");
            gameplay.AddAction("Raw", InputActionType.PassThrough, "<Keyboard>/f1");
            gameplay.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2").AddBinding("<Gamepad>/leftStick");
            InputActionMap menu = asset.AddActionMap(Menu);
            menu.AddAction("Confirm", InputActionType.Button, "<Keyboard>/enter");
            menu.AddAction("Cancel", InputActionType.Button, "<Keyboard>/escape");
            asset.AddActionMap("Pause").AddAction("Resume", InputActionType.Button, "<Keyboard>/p");
            return asset;
        }
    }
}
