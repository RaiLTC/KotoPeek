using KotoPeek.Hosting;
using SkiaSharp;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace KotoPeek.Unity;

/// <summary>Keeps mouse and keys from games that use Unity's Input System, and shows the pointer meanwhile.</summary>
public sealed class UnityInput : WindowsInput, IDisposable
{
    private bool _holdBack;
    private float _wheel, _turned;
    private (bool IsVisible, CursorLockMode Lock)? _pointerBefore;

    public UnityInput() : base("UnityWndClass") => InputSystem.onEvent += OnEvent;

    public override float Wheel => _wheel;

    public override bool IsFocused => Application.isFocused;

    public override bool IsPointerVisible => Cursor.visible && Cursor.lockState != CursorLockMode.Locked;

    public override bool HoldBack
    {
        get => _holdBack;
        set
        {
            if (_holdBack == value) return;
            _holdBack = value;
            if (value) return;
            // The game missed when keys were let go, so they would seem to be held forever
            if (Keyboard.current != null) InputSystem.ResetDevice(Keyboard.current);
            if (UnityEngine.InputSystem.Mouse.current != null) InputSystem.ResetDevice(UnityEngine.InputSystem.Mouse.current);
        }
    }

    protected override SKSizeI ScreenSize => new(Screen.width, Screen.height);

    public override void Update()
    {
        base.Update();
        (_wheel, _turned) = (_turned, 0);
    }

    /// <summary>Shows the pointer while <see cref="HoldBack"/> is on, and gives it back to the game after that.</summary>
    public void UpdatePointer()
    {
        if (HoldBack)
        {
            _pointerBefore ??= (Cursor.visible, Cursor.lockState);
            if (!Cursor.visible) Cursor.visible = true;
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
        }
        else if (_pointerBefore is var (isVisible, locked))
        {
            Cursor.visible = isVisible;
            Cursor.lockState = locked;
            _pointerBefore = null;
        }
    }

    public void Dispose()
    {
        HoldBack = false;
        UpdatePointer();
        InputSystem.onEvent -= OnEvent;
    }

    private void OnEvent(InputEventPtr input, InputDevice device)
    {
        if (!_holdBack || device is not (UnityEngine.InputSystem.Mouse or Keyboard)) return;
        if (!input.IsA<StateEvent>() && !input.IsA<DeltaStateEvent>() && !input.IsA<TextEvent>()) return;
        if (device is UnityEngine.InputSystem.Mouse mouse && mouse.scroll.y.ReadValueFromEvent(input, out float turned))
            _turned += Math.Sign(turned);
        input.handled = true;
    }
}
