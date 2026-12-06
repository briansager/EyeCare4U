using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using EyeCare4U.App.Layout;

namespace EyeCare4U.App.Tests;

public sealed class AdaptivePanelTests
{
    private static void OnSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() => { try { action(); } catch (Exception error) { failure = error; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(10)), "Layout thread did not complete.");
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }
    private static void Layout(FrameworkElement element, double width)
    {
        element.Measure(new Size(width, double.PositiveInfinity));
        element.Arrange(new Rect(0, 0, width, element.DesiredSize.Height));
    }
    [Theory]
    [InlineData(280, 1)]
    [InlineData(759, 1)]
    [InlineData(760, 2)]
    [InlineData(984, 2)]
    [InlineData(1326, 2)]
    [InlineData(1880, 2)]
    [InlineData(2520, 2)]
    public void PanelsFillWidthWithoutOverlapAndKeepReadingOrder(double width, int columns) => OnSta(() =>
    {
        var panel = new AdaptivePanel();
        foreach (var height in new[] { 130d, 210d, 90d, 170d }) panel.Children.Add(new Border { Height = height, VerticalAlignment = VerticalAlignment.Top });
        Layout(panel, width);
        var bounds = panel.Children.Cast<FrameworkElement>().Select(child =>
            child.TransformToAncestor(panel).TransformBounds(new Rect(child.RenderSize))).ToArray();
        Assert.Equal(width, bounds[columns - 1].Right, 5);
        Assert.Equal((width - (columns - 1) * panel.Gap) / columns, bounds[0].Width, 5);
        for (var i = 0; i < bounds.Length; i++)
        {
            Assert.InRange(bounds[i].Left, 0, width);
            Assert.InRange(bounds[i].Right, 0, width);
            for (var j = i + 1; j < bounds.Length; j++) Assert.False(bounds[i].IntersectsWith(bounds[j]));
        }
        if (columns == 2) { Assert.Equal(bounds[0].Top, bounds[1].Top); Assert.True(bounds[2].Top >= bounds[1].Bottom + panel.Gap); }
        else Assert.True(bounds[1].Top >= bounds[0].Bottom + panel.Gap);
    });
    [Fact]
    public void RepeatedThresholdCrossingsKeepControlsValuesAndDataContext() => OnSta(() =>
    {
        var context = new object();
        var input = new TextBox { Text = "137" };
        var selection = new ComboBox { ItemsSource = new[] { "20", "30", "Custom" }, SelectedIndex = 2 };
        var panel = new AdaptivePanel { DataContext = context };
        panel.Children.Add(input); panel.Children.Add(selection);
        for (var i = 0; i < 5; i++) foreach (var width in new[] { 320d, 760d, 1880d, 759d }) Layout(panel, width);
        Assert.Same(input, panel.Children[0]); Assert.Same(selection, panel.Children[1]);
        Assert.Same(context, input.DataContext); Assert.Same(context, selection.DataContext);
        Assert.Equal("137", input.Text); Assert.Equal("Custom", selection.SelectedItem);
    });
    [Fact]
    public void HistoryUsesItsOwnBreakpointAndCollapsedPanelsLeaveNoEmptySlot() => OnSta(() =>
    {
        var panel = new AdaptivePanel { TwoColumnMinWidth = 1120 };
        panel.Children.Add(new Border { Height = 100 });
        panel.Children.Add(new Border { Visibility = Visibility.Collapsed, Height = 500 });
        panel.Children.Add(new Border { Height = 100 });
        Layout(panel, 1119); Assert.Equal(216, panel.DesiredSize.Height);
        Layout(panel, 1120); Assert.Equal(100, panel.DesiredSize.Height);
        Assert.Equal(568, panel.Children[2].TranslatePoint(new Point(), panel).X);
    });
    [Theory]
    [InlineData(320, 320)]
    [InlineData(800, 600)]
    [InlineData(1024, 768)]
    [InlineData(1366, 768)]
    [InlineData(1920, 1080)]
    [InlineData(2560, 1080)]
    public void ActualPageUsesClientWidthAndKeepsActionsInsideItsHorizontalBounds(double width, double height) => OnSta(() =>
    {
        // Unshown XAML only: no App startup, monitoring, history service or camera adapter is created.
        var window = new MainWindow();
        try
        {
            var root = (FrameworkElement)window.Content;
            root.Measure(new Size(width, height)); root.Arrange(new Rect(0, 0, width, height)); root.UpdateLayout();
            var dashboard = (AdaptivePanel)window.FindName("DashboardPanels");
            Assert.True(dashboard.ActualWidth >= width - 80, "Page still has a width cap.");
            foreach (var name in new[] { "IdleThresholdInput", "IntervalSelector", "CameraSelector", "CameraStopButton", "HistoryRefreshButton", "HistoryClearButton" })
            {
                var control = (FrameworkElement)window.FindName(name);
                var bounds = control.TransformToAncestor(root).TransformBounds(new Rect(control.RenderSize));
                Assert.InRange(bounds.Left, 0, width); Assert.InRange(bounds.Right, 0, width);
            }
            var first = (FrameworkElement)dashboard.Children[0]; var second = (FrameworkElement)dashboard.Children[1];
            var firstTop = first.TranslatePoint(new Point(), dashboard).Y;
            var secondTop = second.TranslatePoint(new Point(), dashboard).Y;
            if (dashboard.ActualWidth >= 760) Assert.Equal(firstTop, secondTop);
            else Assert.True(secondTop > firstTop);
        }
        finally { window.Close(); }
    });
    [Fact]
    public void SyntheticPreviewFitsNarrowSpaceWithoutChangingAspectRatio() => OnSta(() =>
    {
        var window = new MainWindow();
        try
        {
            var image = (Image)window.FindName("CameraPreview");
            image.Source = BitmapSource.Create(320, 240, 96, 96, PixelFormats.Gray8, null, new byte[320 * 240], 320);
            Layout(image, 250);
            Assert.InRange(image.ActualWidth, 1, 250);
            // Window UseLayoutRounding can round 187.5 DIPs to a physical pixel boundary.
            var onePixel = 1 / VisualTreeHelper.GetDpi(image).DpiScaleY;
            Assert.InRange(Math.Abs(image.ActualHeight - image.ActualWidth * 3 / 4), 0, onePixel);
            Layout(image, 1000); Assert.Equal(320, image.ActualWidth); Assert.Equal(240, image.ActualHeight);
        }
        finally { window.Close(); }
    });
}
