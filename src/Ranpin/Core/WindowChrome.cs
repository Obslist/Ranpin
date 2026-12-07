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

        minimize.Click += (_, _) => window.WindowState = WindowState.Minimized;
        maximize.Click += (_, _) =>
        {
            window.WindowState = window.WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
        };
        close.Click += (_, _) => window.Close();
    }
}
