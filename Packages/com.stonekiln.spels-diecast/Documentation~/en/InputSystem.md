# Input System integration reference

This feature connects Actions of the new Input System (`com.unity.inputsystem`) to SPELs-DIecast events (`EventPort`) and usage lifetimes (`UsageLifetime`). It is **experimental**, and has been checked in Unity only with virtual devices (see the end for what is not verified).

## When it is active

It compiles only in projects that have `com.unity.inputsystem` (the asmdef `versionDefines` define `DIECAST_INPUT_SYSTEM`). Without it, nothing is active. The UI gate also needs `com.unity.ugui` (`DIECAST_UGUI`).

## Features and how to remove them

The features are split into asmdefs, so you can delete the folders you do not need.

| Feature | Location | If removed | Depends on |
|---|---|---|---|
| Leases, exclusivity, priority, bridging, scope components (core) | `Runtime/InputSystem` | The whole integration is gone | Input System |
| UI gate | `Runtime/InputSystem.UI` | No protection against click-through | Core, uGUI |
| Priority Inspector, overlapping key display, event generator | `Editor/InputSystem` | Editor helpers are gone (runtime still works) | Core |

## Types

| Type | Role |
|---|---|
| `InputMapLeases` | Enables Maps on lease. Keeps a copy of the asset. Injected through DI |
| `InputSystemHost` | Component where you set the **Action asset** and the **priority** in the Inspector (put it on a child of the Mold) |
| `InputSystemLifetime` | Ready-made scope type. Registers the leases and the Host in DI |
| `InputMapRequester` | Component that borrows the Maps listed in the Inspector for one use (with an exclusive flag) |
| `InputActionBridge.Publish` | Sends started / performed / canceled of an Action to an `EventPort` (a thin wrapper over `InputMapLeases.Subscribe`; call `Subscribe` directly if you do not use EventPort) |
| `InputPhase` | `Started` / `Performed` / `Canceled`. Kept distinct because Interactions such as Hold change their meaning |
| `InputMapPriority` | List of Map priorities (ScriptableObject), expressed by **order, not numbers** |
| `IInputPressFilter` | Decides at the start of a press whether to let it through |
| `UiPressFilter` / `InputUiGate` | Blocks pointer operations that start on the UI (click-through protection) |
| `InputEventGenerator` (Editor) | Generates records, registration, bridge and scope type from `.inputactions` |

## Getting started

1. Create an `.inputactions` asset and run Assets > SPELs-DIecast > **Generate Input Events**. It creates `<Name>InputEvents.cs`, `<Name>InputBridge.cs` and `<Name>InputLifetime.cs`. MonoBehaviours are saved in prefabs, so each type has its own file. The namespace is `<root>.<Name>Input` per asset, so equal Map or Action names in different assets do not collide. Editing the `.inputactions` regenerates them.
2. Create the Mold prefab and choose the generated `<Name>InputLifetime` as the scope type on `MoldMetadata`.
3. On a child GameObject, add `InputSystemHost` (set the asset), the generated `<Name>InputBridge` and `InputMapRequester`. If you set the Requester's Action Reference to the same asset as the Host, you can pick the Map names from a list.
4. Put the scope that uses input (a Stage, for example) under this Mold as a child. From there, inject and subscribe to `EventPort<GameplayConfirmInputEvent>` and the like.

The generator handles Button actions (phases only) and Value actions whose `expectedControlType` is Axis, Integer, Vector2 or Vector3. PassThrough and untyped Value actions are not generated and produce a warning (write the bridge by hand). If the same binding path is found in several Maps, the generator prints the Map names and the path to the Console.

## Rules

- **Leases are reference counted.** Several borrowers may borrow one Map; it is disabled when the last lease returns (the Input System does not count Enable calls, so the leases do).
- **Shared or exclusive.** With exclusive leases, only the last one borrowed is active; everything else, including shared borrowers, is paused until it is returned. There is no priority among exclusive leases.
- **Priority applies only between Maps that bind the same control.** If a higher Map is active and binds the same control, only it receives the press. Non-overlapping keys still reach lower Maps.
- **The owner of a press is decided the moment it starts and does not change until release.** A higher Map going away mid-press does not pass the press down. **After a lease changes, the player must press again** (use lease changes as the cue to press again).
- **Initial notifications for keys held before the lease are not sent.** The "held down" notification that appears on the Update after Enable is dropped per control.
- **Order of teardown.** Register bridge subscriptions first and the lease last (`InputMapRequester` does this automatically because it borrows after all subscriptions of the use). Release runs in registration order, so subscriptions end before Disable, and subscribers do not receive canceled during teardown.
- **Subscribe to each Action once and distribute it.** Press ownership is decided once per Action, so subscribers in several places get the same result. canceled reaches only the subscribers that received the press. PassThrough has no release notification, so it is decided per notification.
- **Map Enable/Disable waits until after the update if the Input System is updating.** Returning a lease inside a callback does not change the set of active Maps during the same press, so nothing leaks to lower Maps.
- **One MonoBehaviour per file.** Unity requires it for saving in prefabs (generated code and samples follow this).
- **The asset is copied.** Enabling the original would share the enabled state with, for example, the EventSystem input module.
- **Interactions and continuous values are left to the Input System.** SPELs-DIecast passes the phase and a copy of the value at notification time. R3 is for composing and filtering after that.

## Examples

### 1. Active only during battle (following a scope)

Match the Map to the Stage scope's use: attach `InputMapRequester` (Maps = `Gameplay`) to the Stage. It is enabled when the Stage's use starts and disabled when it ends.

### 2. Pause and dialogs (exclusive)

On the pause screen's `InputMapRequester`, set Maps = `Pause` with **exclusive**. Gameplay is paused while it is open and comes back when it closes. Keys held down at that moment are discarded, so the player presses again. With a dialog on a dialog, the last one is active, and closing it returns to the previous one.

### 3. A menu and gameplay use the same key (priority)

Create an `InputMapPriority` (Create > SPELs-DIecast > Input Map Priority), assign the Action asset and order the Maps.

```
#1 Menu       ← higher
#2 Gameplay
```

The Inspector shows pairs of Maps that bind the same key, such as "Menu > Gameplay  <Keyboard>/enter". With it set as the Host's **Priority**, Enter reaches only the menu while the menu is open, and Space (used only by Gameplay) still reaches Gameplay. To stop Gameplay entirely, use the exclusive lease of example 2.

### 4. Do not pass clicks on the UI to gameplay

If a Map binds the left mouse button (click to move, for example), a click on a UI button also reaches the Action. Put `InputUiGate` on a child of the scope that holds the lease. A click that starts on UI that receives clicks is blocked until release. Keyboard and gamepad input are not affected.

### 5. Translate into game intentions

The bridge emits facts about input (`GameplayConfirmInputEvent`). The game translates them into intentions (use a card).

```csharp
confirmEvents
    .Where(input => input.Phase == InputPhase.Performed)
    .Subscribe(_ => cardInvokeEvents.OnNext(new CardInvokeEvent()))
    .AddTo(context.Lifetime);
```

### 6. Compose with R3

Use `using System;` and `using R3;`. For example, when separate input streams emit the same confirm event type, merge them with `Observable.Merge`. `canConfirm` is a `BehaviorSubject<bool>` with an initial value that says whether confirming is possible. With R3 1.3.1:

```csharp
Observable.Merge(keyboardConfirmEvents, gamepadConfirmEvents)
    .Where(input => input.Phase == InputPhase.Performed)
    .WithLatestFrom(canConfirm, (_, allowed) => allowed)
    .Where(allowed => allowed)
    .ThrottleFirst(TimeSpan.FromMilliseconds(200))
    .Subscribe(_ => cardInvokeEvents.OnNext(new CardInvokeEvent()))
    .AddTo(context.Lifetime);
```

The first allowed confirm passes immediately and confirms in the following 200 ms are suppressed. If one Action binds both keyboard and gamepad, use its events directly. Configure long press and double tap with Input System Interactions.

## Writing your own bridge

To send a single Action without the generator:

```csharp
public void Subscribe(SubscriptionContext context)
{
    InputActionBridge.Publish(leases, leases.Find("Gameplay/Confirm"), confirmEvents,
        (phase, _) => new ConfirmInputEvent(phase)).AddTo(context.Lifetime);
}
```

Receive `leases` with `resolver.Inject(out leases)`. `CallbackContext` is valid only during the callback, so copy the value inside `create`.

## Unverified and limitations

- Checks in Unity cover virtual devices (`InputTestFixture`) and Play Mode. Physical mouse, touch and gamepads, and IL2CPP builds, are not verified.
- The UI gate uses `EventSystem.RaycastAll` so that it also works when the pointer moves and presses in the same frame. How hotkeys behave while a text field has focus is up to the game.
- Input that depends on the pointer position (hover, drag) is left to the EventSystem (`ObservableEventTrigger`) and is not put into Maps.
