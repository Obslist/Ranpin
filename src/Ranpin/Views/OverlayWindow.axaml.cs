using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Threading;
using Ranpin.Core;
using Ranpin.Views.Controls;

namespace Ranpin.Views;

public partial class OverlayWindow : Window
{
    private const double NormalSize = 64;
    private const double CollapsedWidth = 40;
    private const double CollapsedHeight = 30;
    private const double CollapsedOpacity = 0.7;

    private Border _root = null!;
    private StackPanel _normalPanel = null!;
    private TextBlock _collapsedText = null!;
    private Panel _busyPanel = null!;
    private BusySpinnerControl _busySpinner = null!;
    private DispatcherTimer? _busySpinnerTimer;

    private bool _pressed;
    private bool _dragging;
    private bool _collapsed;
    private bool _busy;
    private PixelPoint _pressCursor;
    private PixelPoint _pressPosition;
    private DispatcherTimer? _collapseTimer;
    private DispatcherTimer? _topmostTimer;
    private HorizontalEdge _horizontalEdge;
    private VerticalEdge _verticalEdge;

    private enum HorizontalEdge
    {
        None,
        Left,
        Right
    }

    private enum VerticalEdge
    {
        None,
        Top,
        Bottom
    }

    public OverlayWindow()
    {
        AvaloniaXamlLoader.Load(this);

        _root = this.FindControl<Border>("Root")!;
        _normalPanel = this.FindControl<StackPanel>("NormalPanel")!;
        _collapsedText = this.FindControl<TextBlock>("CollapsedText")!;
        _busyPanel = this.FindControl<Panel>("BusyPanel")!;
        _busySpinner = this.FindControl<BusySpinnerControl>("BusySpinner")!;

        _collapsed = App.State.Data.Settings.OverlayCollapsed;
        ApplyCollapsedVisuals();
        WindowTheme.Attach(this);
        AddHandler(PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, OnPointerReleased, RoutingStrategies.Tunnel, handledEventsToo: true);

        Opened += (_, _) =>
        {
            TopmostKeeper.MakeNoActivate(this);
            RestorePlacement();
            ApplyCollapsedVisuals();
            if (_collapsed)
            {
                _collapsedText.IsVisible = true;
                _normalPanel.IsVisible = false;
            }

            StartTopmostKeeper();
        };
        Closing += (_, _) =>
        {
            if (!App.IsExiting && !App.IsSystemShuttingDown)
            {
                SavePlacement();
            }
        };
        Closed += (_, _) =>
        {
            StopCollapseTimer();
            StopTopmostKeeper();
        };
    }

    private void StartTopmostKeeper()
    {
        StopTopmostKeeper();
        _topmostTimer = new DispatcherTimer(
            TimeSpan.FromMilliseconds(150),
            DispatcherPriority.Normal,
            (_, _) =>
            {
                if (IsVisible)
                {
                    TopmostKeeper.Reassert(this);
                }
            });
        _topmostTimer.Start();
    }

    private void StopTopmostKeeper()
    {
        _topmostTimer?.Stop();
        _topmostTimer = null;
    }

    private void ApplyCollapsedVisuals()
    {
        Width = _collapsed ? CollapsedWidth : NormalSize;
        Height = _collapsed ? CollapsedHeight : NormalSize;
        // 展开态是大圆角方块；收拢态改为横向圆角矩形，并降低不透明度。
        _root.CornerRadius = _collapsed
            ? new CornerRadius(7)
            : new CornerRadius(14);
        _root.Opacity = _collapsed ? CollapsedOpacity : 1;
        _normalPanel.IsVisible = !_collapsed;
        _collapsedText.IsVisible = _collapsed;
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        _busyPanel.IsVisible = busy;
        _normalPanel.Opacity = busy ? 0.35 : 1;

        if (busy)
        {
            // 等待 ClassIsland 回执期间不允许收拢，也不允许再点击。
            _collapsed = false;
            StopCollapseTimer();
            ApplyCollapsedVisuals();
            _busySpinnerTimer ??= new DispatcherTimer(
                TimeSpan.FromMilliseconds(20),
                DispatcherPriority.Normal,
                (_, _) =>
                {
                    // 20ms × 12° = 0.6s 一圈，和视觉规范一致。
                    _busySpinner.Angle = (_busySpinner.Angle + 12) % 360;
                });
            _busySpinnerTimer.Start();
        }
        else
        {
            _busySpinnerTimer?.Stop();
            if (_horizontalEdge != HorizontalEdge.None || _verticalEdge != VerticalEdge.None)
            {
                ScheduleCollapse();
            }
        }
    }

    private void RestorePlacement()
    {
        var screen = Screens.ScreenFromPoint(Position) ?? Screens.Primary;
        if (screen == null)
        {
            return;
        }

        var area = screen.WorkingArea;
        var scale = screen.Scaling <= 0 ? 1 : screen.Scaling;
        var width = (int)Math.Ceiling((_collapsed ? CollapsedWidth : NormalSize) * scale);
        var height = (int)Math.Ceiling((_collapsed ? CollapsedHeight : NormalSize) * scale);

        var x = App.State.Data.Settings.OverlayX;
        var y = App.State.Data.Settings.OverlayY;
        if (x == 0 && y == 0)
        {
            // 旧版本关机时可能把 (0,0) 写进配置，不能据此把悬浮窗放到左上角。
            x = null;
            y = null;
        }

        var px = x is null ? area.Right - width - (int)(22 * scale) : (int)x.Value;
        var py = y is null ? area.Y + (area.Height - height) / 2 : (int)y.Value;

        Position = new PixelPoint(
            Math.Clamp(px, area.X, Math.Max(area.X, area.Right - width)),
            Math.Clamp(py, area.Y, Math.Max(area.Y, area.Bottom - height)));

        // 启动/重新显示时，如果已经在屏幕边缘附近，直接贴边并开始 3 秒收纳计时。
        SnapToEdge();
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_busy ||
            e.GetCurrentPoint(this).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed)
        {
            return;
        }

        _pressed = true;
        _dragging = false;
        Native.GetCursorPos(out var cursor);
        _pressCursor = new PixelPoint(cursor.X, cursor.Y);
        _pressPosition = Position;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (!_pressed)
        {
            return;
        }

        Native.GetCursorPos(out var cursor);
        var dx = cursor.X - _pressCursor.X;
        var dy = cursor.Y - _pressCursor.Y;

        if (!_dragging && Math.Abs(dx) + Math.Abs(dy) < 4)
        {
            return;
        }

        _dragging = true;
        var screen = Screens.ScreenFromPoint(new PixelPoint(cursor.X, cursor.Y)) ?? Screens.Primary;
        if (screen == null)
        {
            return;
        }

        var area = screen.WorkingArea;
        var scale = screen.Scaling <= 0 ? 1 : screen.Scaling;
        var width = (int)Math.Ceiling((_collapsed ? CollapsedWidth : NormalSize) * scale);
        var height = (int)Math.Ceiling((_collapsed ? CollapsedHeight : NormalSize) * scale);
        var x = Math.Clamp(_pressPosition.X + dx, area.X, Math.Max(area.X, area.Right - width));
        var y = Math.Clamp(_pressPosition.Y + dy, area.Y, Math.Max(area.Y, area.Bottom - height));
        Position = new PixelPoint(x, y);
        e.Handled = true;
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_busy || !_pressed)
        {
            return;
        }

        _pressed = false;
        e.Pointer.Capture(null);
        e.Handled = true;

        if (_dragging)
        {
            _dragging = false;
            SnapToEdge();
            return;
        }

        if (_collapsed)
        {
            Expand();
        }
        else
        {
            _ = TriggerFlashAsync();
        }
    }

    private void SnapToEdge()
    {
        var screen = Screens.ScreenFromPoint(Position) ?? Screens.Primary;
        if (screen == null)
        {
            return;
        }

        var area = screen.WorkingArea;
        var scale = screen.Scaling <= 0 ? 1 : screen.Scaling;
        var width = (int)Math.Ceiling((_collapsed ? CollapsedWidth : NormalSize) * scale);
        var height = (int)Math.Ceiling((_collapsed ? CollapsedHeight : NormalSize) * scale);
        var threshold = (int)(26 * scale);

        var left = Position.X - area.X;
        var right = area.Right - (Position.X + width);
        var top = Position.Y - area.Y;
        var bottom = area.Bottom - (Position.Y + height);

        _horizontalEdge = HorizontalEdge.None;
        _verticalEdge = VerticalEdge.None;

        if (left <= threshold && left <= right)
        {
            _horizontalEdge = HorizontalEdge.Left;
        }
        else if (right <= threshold)
        {
            _horizontalEdge = HorizontalEdge.Right;
        }

        if (top <= threshold && top <= bottom)
        {
            _verticalEdge = VerticalEdge.Top;
        }
        else if (bottom <= threshold)
        {
            _verticalEdge = VerticalEdge.Bottom;
        }

        var x = _horizontalEdge switch
        {
            HorizontalEdge.Left => area.X,
            HorizontalEdge.Right => area.Right - width,
            _ => Position.X
        };
        var y = _verticalEdge switch
        {
            VerticalEdge.Top => area.Y,
            VerticalEdge.Bottom => area.Bottom - height,
            _ => Position.Y
        };

        Position = new PixelPoint(x, y);
        SavePlacement();

        if (_horizontalEdge != HorizontalEdge.None || _verticalEdge != VerticalEdge.None)
        {
            ScheduleCollapse();
        }
        else
        {
            StopCollapseTimer();
        }
    }

    private void ScheduleCollapse()
    {
        if (_collapsed || _busy)
        {
            return;
        }

        StopCollapseTimer();
        _collapseTimer = new DispatcherTimer(TimeSpan.FromSeconds(3), DispatcherPriority.Normal, (_, _) =>
        {
            StopCollapseTimer();
            if (_busy || _dragging || _pressed || _collapsed)
            {
                ScheduleCollapse();
                return;
            }

            _collapsed = true;
            ApplyCollapsedVisuals();
            ClampToEdge();
            SavePlacement();
        });
        _collapseTimer.Start();
    }

    private void StopCollapseTimer()
    {
        _collapseTimer?.Stop();
        _collapseTimer = null;
    }

    private void Expand()
    {
        _collapsed = false;
        ApplyCollapsedVisuals();
        ClampToEdge();
        SavePlacement();
        if (_horizontalEdge != HorizontalEdge.None || _verticalEdge != VerticalEdge.None)
        {
            ScheduleCollapse();
        }
    }

    private void ClampToEdge()
    {
        var screen = Screens.ScreenFromPoint(Position) ?? Screens.Primary;
        if (screen == null)
        {
            return;
        }

        var area = screen.WorkingArea;
        var scale = screen.Scaling <= 0 ? 1 : screen.Scaling;
        var width = (int)Math.Ceiling((_collapsed ? CollapsedWidth : NormalSize) * scale);
        var height = (int)Math.Ceiling((_collapsed ? CollapsedHeight : NormalSize) * scale);

        var x = _horizontalEdge switch
        {
            HorizontalEdge.Left => area.X,
            HorizontalEdge.Right => area.Right - width,
            _ => Math.Clamp(Position.X, area.X, Math.Max(area.X, area.Right - width))
        };
        var y = _verticalEdge switch
        {
            VerticalEdge.Top => area.Y,
            VerticalEdge.Bottom => area.Bottom - height,
            _ => Math.Clamp(Position.Y, area.Y, Math.Max(area.Y, area.Bottom - height))
        };

        Position = new PixelPoint(x, y);
    }

    private void SavePlacement()
    {
        // Windows 关机时会先隐藏/移动窗口，随后进程被结束。此时若正好有
        // 收纳计时器触发，会把临时坐标（通常是 0,0）写进配置，导致下次启动
        // 悬浮窗跑到屏幕左上角。关机/退出阶段不再写位置。
        if (App.IsExiting || App.IsSystemShuttingDown)
        {
            return;
        }

        if (Position.X == 0 && Position.Y == 0)
        {
            return;
        }

        // 窗口被最小化/隐藏时坐标可能是 -32000 之类的越界值，不能写进配置。
        if (Screens.ScreenFromPoint(Position) == null)
        {
            return;
        }

        App.State.Data.Settings.OverlayX = Position.X;
        App.State.Data.Settings.OverlayY = Position.Y;
        App.State.Data.Settings.OverlayCollapsed = _collapsed;
        App.State.Save();
    }

    private bool NearLeft(PixelRect area, int size) => Position.X - area.X <= 4;

    private bool NearRight(PixelRect area, int size) => area.Right - (Position.X + size) <= 4;

    private bool NearTop(PixelRect area, int size) => Position.Y - area.Y <= 4;

    private bool NearBottom(PixelRect area, int size) => area.Bottom - (Position.Y + size) <= 4;

    private async Task TriggerFlashAsync()
    {
        if (_busy)
        {
            return;
        }

        var group = App.State.CurrentClass;
        if (group.Students.Count == 0)
        {
            ToastWindow.Show("请先在设置中添加名单", "提示");
            return;
        }

        if (!await BreakGuard.ConfirmDrawAsync(App.Main is { IsVisible: true } ? App.Main : null))
        {
            return;
        }

        SetBusy(true);
        try
        {
            var result = App.State.Draw(1, "悬浮窗闪抽");
            var name = result.Students.FirstOrDefault()?.Name;
            if (string.IsNullOrEmpty(name))
            {
                return;
            }

            // 插件会在 ClassIsland 把提醒推进到 Playing 状态后回执；
            // 最多等 5 秒，超时也结束转圈并回退到本地 Toast。
            var reply = await BridgeClient.NotifyAsync(name, 5, timeoutMs: 5000);
            if (reply.Ok)
            {
                // 收到 ClassIsland 成功回执后，转圈动画再多显示 1 秒再结束。
                await Task.Delay(1000);
            }
            else
            {
                ToastWindow.Show(name, "本次闪抽");
            }
        }
        finally
        {
            SetBusy(false);
        }
    }
}
