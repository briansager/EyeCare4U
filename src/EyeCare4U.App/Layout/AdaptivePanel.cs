using System.Windows;
using System.Windows.Controls;

namespace EyeCare4U.App.Layout;

/// <summary>One or two equal columns, in reading order. Children stay in the same tree on resize.</summary>
public sealed class AdaptivePanel : Panel
{
    public static readonly DependencyProperty TwoColumnMinWidthProperty = DependencyProperty.Register(
        nameof(TwoColumnMinWidth), typeof(double), typeof(AdaptivePanel),
        new FrameworkPropertyMetadata(760d, FrameworkPropertyMetadataOptions.AffectsMeasure),
        value => value is double width && double.IsFinite(width) && width > 0);
    public static readonly DependencyProperty GapProperty = DependencyProperty.Register(
        nameof(Gap), typeof(double), typeof(AdaptivePanel),
        new FrameworkPropertyMetadata(16d, FrameworkPropertyMetadataOptions.AffectsMeasure),
        value => value is double gap && double.IsFinite(gap) && gap >= 0);

    public double TwoColumnMinWidth
    {
        get => (double)GetValue(TwoColumnMinWidthProperty);
        set => SetValue(TwoColumnMinWidthProperty, value);
    }
    public double Gap
    {
        get => (double)GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }
    private int Columns(double width) => double.IsFinite(width) && width >= TwoColumnMinWidth ? 2 : 1;
    private UIElement[] VisibleChildren() => InternalChildren.Cast<UIElement>().Where(c => c.Visibility != Visibility.Collapsed).ToArray();

    protected override Size MeasureOverride(Size availableSize)
    {
        var children = VisibleChildren();
        var columns = Columns(availableSize.Width);
        var cellWidth = Math.Max(0, (availableSize.Width - (columns - 1) * Gap) / columns);
        var height = 0d;
        var desiredWidth = 0d;
        for (var row = 0; row < children.Length; row += columns)
        {
            var rowHeight = 0d;
            for (var column = 0; column < columns && row + column < children.Length; column++)
            {
                var child = children[row + column];
                child.Measure(new Size(cellWidth, double.PositiveInfinity));
                rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
                desiredWidth = Math.Max(desiredWidth, child.DesiredSize.Width);
            }
            height += rowHeight + (row == 0 ? 0 : Gap);
        }
        return new Size(double.IsFinite(availableSize.Width) ? availableSize.Width : desiredWidth, height);
    }
    protected override Size ArrangeOverride(Size finalSize)
    {
        var children = VisibleChildren();
        var columns = Columns(finalSize.Width);
        var cellWidth = Math.Max(0, (finalSize.Width - (columns - 1) * Gap) / columns);
        var top = 0d;
        for (var row = 0; row < children.Length; row += columns)
        {
            var rowHeight = children.Skip(row).Take(columns).Max(child => child.DesiredSize.Height);
            for (var column = 0; column < columns && row + column < children.Length; column++)
                children[row + column].Arrange(new Rect(column * (cellWidth + Gap), top, cellWidth, rowHeight));
            top += rowHeight + Gap;
        }
        return finalSize;
    }
}
