using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Styling;

namespace Ranpin.Core;

/// <summary>
/// 为主窗口 / 设置窗口提供 WinUI 风格的淡入淡出过渡。
/// 内容根节点做透明度动画，配合透明窗口实现真正的渐隐渐显。
/// </summary>
public static class WindowMotion
{
    private const int OpenMs = 160;
    private const int CloseMs = 120;
    private const int MinimizeMs = 100;
    private const int MaximizeOutMs = 80;
    private const int MaximizeInMs = 140;

    private sealed class MotionState
    {
        public CancellationTokenSource? Fade;
        public bool Busy;
    }

    private static readonly ConditionalWeakTable<Window, MotionState> States = new();

    public static void Attach(Window window)
    {
        if (window.Content is not Control content)
        {
            return;
        }

        GetState(window);
        content.Opacity = 0;

        window.Opened += (_, _) =>
        {
            content.Opacity = 0;
            _ = FadeTo(window, content, 1, OpenMs, new CubicEaseOut());
        };

        window.PropertyChanged += (_, e) =>
        {
            if (e.Property != Window.WindowStateProperty)
            {
                return;
            }

            var oldState = e.OldValue is WindowState o ? o : WindowState.Normal;
            var newState = e.NewValue is WindowState n ? n : WindowState.Normal;

            if (newState == WindowState.Minimized)
            {
                // 无论以何种方式最小化，都让内容保持全透明，还原时从无到有淡入。
                content.Opacity = 0;
            }
            else if (oldState == WindowState.Minimized)
            {
                content.Opacity = 0;
                _ = FadeTo(window, content, 1, OpenMs, new CubicEaseOut());
            }
        };
    }

    public static async void AnimateClose(Window window)
    {
        if (App.IsExiting || App.IsSystemShuttingDown)
        {
            window.Close();
            return;
        }

        var state = GetState(window);
        if (state.Busy)
        {
            return;
        }

        state.Busy = true;
        try
        {
            if (window.Content is Control content)
            {
                await FadeTo(window, content, 0, CloseMs, new QuadraticEaseIn());
            }

            window.Close();
        }
        finally
        {
            state.Busy = false;
        }
    }

    public static async void AnimateMinimize(Window window)
    {
        if (window.WindowState == WindowState.Minimized)
        {
            return;
        }

        var state = GetState(window);
        if (state.Busy)
        {
            return;
        }

        state.Busy = true;
        try
        {
            if (window.Content is Control content)
            {
                await FadeTo(window, content, 0, MinimizeMs, new QuadraticEaseIn());
            }

            window.WindowState = WindowState.Minimized;
        }
        finally
        {
            state.Busy = false;
        }
    }

    public static async void AnimateToggleMaximize(Window window)
    {
        var state = GetState(window);
        if (state.Busy)
        {
            return;
        }

        state.Busy = true;
        try
        {
            if (window.Content is Control content)
            {
                await FadeTo(window, content, 0, MaximizeOutMs, new QuadraticEaseIn());
            }

            window.WindowState = window.WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;

            if (window.Content is Control after)
            {
                await FadeTo(window, after, 1, MaximizeInMs, new CubicEaseOut());
            }
        }
        finally
        {
            state.Busy = false;
        }
    }

    private static MotionState GetState(Window window) => States.GetOrCreateValue(window);

    private static async Task FadeTo(Window window, Control content, double target, int milliseconds, Easing easing)
    {
        var state = GetState(window);
        state.Fade?.Cancel();

        var cts = new CancellationTokenSource();
        state.Fade = cts;

        var from = content.Opacity;
        if (Math.Abs(from - target) < 0.01)
        {
            content.Opacity = target;
            return;
        }

        var animation = new Animation
        {
            Duration = TimeSpan.FromMilliseconds(milliseconds),
            Easing = easing,
            FillMode = FillMode.Forward,
            Children =
            {
                new KeyFrame
                {
                    Cue = new Cue(0d),
                    Setters = { new Setter(Visual.OpacityProperty, from) }
                },
                new KeyFrame
                {
                    Cue = new Cue(1d),
                    Setters = { new Setter(Visual.OpacityProperty, target) }
                }
            }
        };

        try
        {
            await animation.RunAsync(content, cts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (!cts.IsCancellationRequested)
        {
            content.Opacity = target;
        }
    }
}
