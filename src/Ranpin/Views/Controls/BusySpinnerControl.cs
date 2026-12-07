using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Ranpin.Views.Controls;

/// <summary>
/// 自绘等待圆环。圆环和旋转高亮弧都直接按控件中心绘制，
/// 不经过布局包围盒或 RenderTransform，避免旋转中心偏移。
/// </summary>
public sealed class BusySpinnerControl : Control
{
    private double _angle;

    public static readonly StyledProperty<IBrush?> StrokeProperty =
        AvaloniaProperty.Register<BusySpinnerControl, IBrush?>(
            nameof(Stroke), Brushes.White);

    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<BusySpinnerControl, double>(
            nameof(StrokeThickness), 2.0);

    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public double StrokeThickness
    {
        get => GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    public double Angle
    {
        get => _angle;
        set
        {
            if (Math.Abs(_angle - value) < 0.01)
            {
                return;
            }

            _angle = value;
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        var thickness = Math.Max(0.5, StrokeThickness);
        var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
        var radius = Math.Max(1, Math.Min(Bounds.Width, Bounds.Height) / 2 - thickness / 2 - 1);

        // 完整圆环始终存在，作为“圈”的主体。
        var trackBrush = new SolidColorBrush(Colors.White, 0.22);
        context.DrawEllipse(null, new Pen(trackBrush, thickness), center, radius, radius);

        // 用锥形渐变做旋转高亮：整个圆环始终是连续的圈，没有圆弧端点。
        var highlight = new ConicGradientBrush
        {
            Center = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
            Angle = _angle,
            GradientStops =
            {
                new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.0),
                new GradientStop(Color.FromArgb(225, 255, 255, 255), 0.10),
                new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.32),
                new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0)
            }
        };

        context.DrawEllipse(null, new Pen(highlight, thickness), center, radius, radius);
    }
}
