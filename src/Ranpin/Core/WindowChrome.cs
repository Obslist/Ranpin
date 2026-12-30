using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace Ranpin.Core;

public static class WindowChrome
{
    public static void Attach(
        Window window,
        Border dragBar,
        Button minimize,
        Button maximize,
        Button close)
    {
        dragBar.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(dragBar).Properties.IsLeftButtonPressed)
            {
                return;
            }

            if (window.WindowState == WindowState.Maximized)
            {
                return;
            }

            window.BeginMoveDrag(e);
        };

        minimize.Click += (_, _) => WindowMotion.AnimateMinimize(window);
        maximize.Click += (_, _) => WindowMotion.AnimateToggleMaximize(window);
        close.Click += (_, _) => WindowMotion.AnimateClose(window);

        if (maximize.Content is TextBlock glyph)
        {
            void UpdateGlyph()
            {
                var text = window.WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
                if (glyph.Text != text)
                {
                    glyph.Text = text;
                }
            }

            UpdateGlyph();
            window.PropertyChanged += (_, e) =>
            {
                if (e.Property == Window.WindowStateProperty)
                {
                    UpdateGlyph();
                }
            };
        }
    }
}
