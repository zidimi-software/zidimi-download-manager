using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace Zidimi.DownloadManager.Behaviors;

/// <summary>
/// Adds horizontal mouse and touchpad scrolling to ScrollViewer-based controls
/// such as DataGrid and ListView. Shift + vertical wheel, a tilted wheel
/// (WM_MOUSEHWHEEL) and touchpad horizontal swipes scroll the inner ScrollViewer.
/// </summary>
public static class HorizontalScroll
{
    private const int WmMouseHWheel = 0x020E;
    private const double PixelsPerWheelNotch = 48.0;

    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(HorizontalScroll),
            new PropertyMetadata(false, OnIsEnabledChanged));

    private static readonly DependencyProperty StateProperty =
        DependencyProperty.RegisterAttached(
            "State",
            typeof(ScrollState),
            typeof(HorizontalScroll),
            new PropertyMetadata(null));

    public static bool GetIsEnabled(DependencyObject element)
    {
        return (bool)element.GetValue(IsEnabledProperty);
    }

    public static void SetIsEnabled(DependencyObject element, bool value)
    {
        element.SetValue(IsEnabledProperty, value);
    }

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element)
        {
            return;
        }

        if (e.NewValue is true)
        {
            element.Loaded += OnLoaded;
            element.Unloaded += OnUnloaded;

            if (element.IsLoaded)
            {
                Attach(element);
            }
        }
        else
        {
            element.Loaded -= OnLoaded;
            element.Unloaded -= OnUnloaded;
            Detach(element);
        }
    }

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element)
        {
            Attach(element);
        }
    }

    private static void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element)
        {
            Detach(element);
        }
    }

    private static void Attach(FrameworkElement element)
    {
        if (element.GetValue(StateProperty) is ScrollState)
        {
            return;
        }

        var state = new ScrollState(element);
        element.SetValue(StateProperty, state);
        element.PreviewMouseWheel += state.OnPreviewMouseWheel;

        if (PresentationSource.FromVisual(element) is HwndSource source)
        {
            state.Source = source;
            state.Hook = state.OnWndProc;
            source.AddHook(state.Hook);
        }
    }

    private static void Detach(FrameworkElement element)
    {
        if (element.GetValue(StateProperty) is not ScrollState state)
        {
            return;
        }

        element.PreviewMouseWheel -= state.OnPreviewMouseWheel;

        if (state.Source is not null && state.Hook is not null)
        {
            state.Source.RemoveHook(state.Hook);
        }

        state.Source = null;
        state.Hook = null;
        element.ClearValue(StateProperty);
    }

    private static ScrollViewer? FindScrollViewer(DependencyObject root)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is ScrollViewer viewer)
            {
                return viewer;
            }

            if (FindScrollViewer(child) is { } nested)
            {
                return nested;
            }
        }

        return null;
    }

    private static void ScrollHorizontal(ScrollViewer viewer, double delta)
    {
        var step = delta / 120.0 * PixelsPerWheelNotch;
        var target = Math.Clamp(viewer.HorizontalOffset + step, 0, viewer.ScrollableWidth);
        viewer.ScrollToHorizontalOffset(target);
    }

    private sealed class ScrollState
    {
        private readonly FrameworkElement _element;
        private ScrollViewer? _viewer;

        public ScrollState(FrameworkElement element)
        {
            _element = element;
        }

        public HwndSource? Source { get; set; }

        public HwndSourceHook? Hook { get; set; }

        public void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Shift) != ModifierKeys.Shift || e.Delta == 0)
            {
                return;
            }

            var viewer = ResolveViewer();
            if (viewer is null || viewer.ScrollableWidth <= 0)
            {
                return;
            }

            ScrollHorizontal(viewer, -e.Delta);
            e.Handled = true;
        }

        public IntPtr OnWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg != WmMouseHWheel || handled || !_element.IsMouseOver)
            {
                return IntPtr.Zero;
            }

            var viewer = ResolveViewer();
            if (viewer is null || viewer.ScrollableWidth <= 0)
            {
                return IntPtr.Zero;
            }

            var delta = (short)((long)wParam >> 16);
            if (delta == 0)
            {
                return IntPtr.Zero;
            }

            ScrollHorizontal(viewer, delta);
            handled = true;
            return IntPtr.Zero;
        }

        private ScrollViewer? ResolveViewer()
        {
            if (_viewer is not null)
            {
                return _viewer;
            }

            _viewer = FindScrollViewer(_element);
            return _viewer;
        }
    }
}
