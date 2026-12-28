using System;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Voidstrap.UI;

internal static class PortableTextInput
{
    private static readonly TimeSpan SameKeyPress = TimeSpan.FromMilliseconds(500);

    private static bool _installed;

    private static WeakReference<object>? _spaceTarget;

    private static long _spaceAt;

    public static void Install()
    {
        if (_installed || !Voidstrap.Utility.Platform.UsesPortableUi)
            return;
        _installed = true;
        EventManager.RegisterClassHandler(typeof(TextBoxBase), UIElement.PreviewKeyDownEvent, new KeyEventHandler(OnPreviewKeyDown), true);
        EventManager.RegisterClassHandler(typeof(TextBoxBase), UIElement.PreviewTextInputEvent, new TextCompositionEventHandler(OnPreviewTextInput));
    }

    private static void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        bool insertsSpace = e.Key == Key.Space && !e.Handled && (Keyboard.Modifiers & ~ModifierKeys.Shift) == ModifierKeys.None;
        _spaceTarget = insertsSpace ? new WeakReference<object>(sender) : null;
        _spaceAt = Environment.TickCount64;
    }

    private static void OnPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (e.Text != " " || _spaceTarget == null || !_spaceTarget.TryGetTarget(out object? target) || !ReferenceEquals(target, sender))
            return;
        _spaceTarget = null;
        if (Environment.TickCount64 - _spaceAt <= SameKeyPress.TotalMilliseconds)
            e.Handled = true;
    }
}
