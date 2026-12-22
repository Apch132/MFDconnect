using Windows.ApplicationModel.DataTransfer;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls.Primitives;
using MFDConnect.Shared.Models.Layout;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using MFDConnect.Shared.Models.Builder;
using MFDConnect.Shared.Models.LayoutBuilder;
using MFDConnect.UI.ViewModels.Launcher;
using MFDConnect.UI.Views.Mfd.Shell;
using G = MFDConnect.Shared.Models.LayoutBuilder.MfdLauncherPhotoGeometry;

namespace MFDConnect.UI.Views.Launcher.LayoutBuilder;

/// <summary>One front projection. Interactive caps and screen flags share physical axes.</summary>
public sealed partial class VirtualMfdView : UserControl
{
    private readonly Dictionary<int, (Button Target, TextBlock Flag)> _views = new();
    private MfdLayoutViewModel? _model;

    private (int Hid, string Function, object Location)? _drag;

    private bool CanMove(int hid)
    {
        if (_drag is not { } drag || drag.Hid == hid || _model?.Editor is not { IsBusy: false } editor ||
            !ReferenceEquals(editor.Location, drag.Location)) return false;
        var menus = editor.Menus();
        return menus.TryGetValue(drag.Hid, out var from) && from.Current?.Function == drag.Function &&
            menus.TryGetValue(hid, out var to) && !to.Reserved &&
            to.Choices.Any(choice => choice.Function == drag.Function);
    }

    public VirtualMfdView()
    {
        InitializeComponent();
        Face.Width = G.Width;
        Face.Height = G.Height;
        Reference.Width = G.Width;
        Reference.Height = G.Height;
        using var stream = typeof(VirtualMfdView).Assembly.GetManifestResourceStream("MFDConnect.Ddi.png")
            ?? throw new InvalidOperationException("Missing DDI reference");
        using var input = stream.AsRandomAccessStream();
        var bitmap = new BitmapImage();
        bitmap.SetSource(input);
        Reference.Source = bitmap;

        Place(Opening, G.Screen);
        foreach (var b in G.Buttons)
        {
            var target = new Button
            {
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                MinWidth = 0, MinHeight = 0, Padding = new Thickness(0), BorderThickness = new Thickness(1)
            };
            target.Click += (_, _) => ShowMenu(target, b.Hid);
            target.CanDrag = target.AllowDrop = true;
            target.DragStarting += (_, args) =>
            {
                _drag = null;
                if (_model?.Editor is not { IsBusy: false } editor ||
                    !editor.Menus().TryGetValue(b.Hid, out var source) || source.Reserved ||
                    source.Current is not { } action)
                {
                    args.Cancel = true;
                    return;
                }
                _drag = (b.Hid, action.Function, editor.Location);
                args.Data.RequestedOperation = DataPackageOperation.Move;
                args.Data.SetText(action.Label);
            };
            target.DragOver += (_, args) =>
            {
                args.AcceptedOperation = CanMove(b.Hid) ? DataPackageOperation.Move : DataPackageOperation.None;
                args.Handled = true;
            };
            target.Drop += async (_, args) =>
            {
                args.Handled = true;
                if (_drag is { } drag && CanMove(b.Hid))
                {
                    _drag = null;
                    await _model!.Editor.AssignAsync(b.Hid, drag.Function);
                }
            };
            target.DropCompleted += (_, _) => _drag = null;
            Place(target, b.Cap);
            Face.Children.Add(target);

            var span = G.Span(b);
            var extent = MfdOsbLabelPresentation.Extent(b.Edge);
            var (host, flag) = MfdOsbLabelPresentation.Create(b.Edge);
            var w = b.Horizontal ? span : extent;
            var h = b.Horizontal ? extent : span;
            // Render the same logical slot as the D1, then scale it onto the photograph.
            var slot = new Grid { Width = w, Height = h, IsHitTestVisible = false };
            slot.Children.Add(host);
            var box = new Viewbox { Child = slot, Stretch = Stretch.Uniform, IsHitTestVisible = false };
            var x = b.Horizontal ? b.Axis - w / 2 : b.Edge == BuilderOsbEdge.Left ? 0 : G.Pixels - w;
            var y = !b.Horizontal ? b.Axis - h / 2 : b.Edge == BuilderOsbEdge.Top ? 0 : G.Pixels - h;
            Place(box, new G.RectPx(G.Screen.Left + x * G.Screen.Width / G.Pixels,
                G.Screen.Top + y * G.Screen.Height / G.Pixels,
                w * G.Screen.Width / G.Pixels, h * G.Screen.Height / G.Pixels));
            Face.Children.Add(box);
            _views.Add(b.Hid, (target, flag));
        }

        DataContextChanged += (_, args) => Attach(args.NewValue as MfdLayoutViewModel);
        Loaded += (_, _) => Attach(DataContext as MfdLayoutViewModel);
        Unloaded += (_, _) => Attach(null);
    }

    private static void Place(FrameworkElement element, G.RectPx rect)
    {
        element.Width = rect.Width;
        element.Height = rect.Height;
        Canvas.SetLeft(element, rect.Left);
        Canvas.SetTop(element, rect.Top);
    }

    private Flyout? _active;

    private void Attach(MfdLayoutViewModel? model)
    {
        _active?.Hide();
        if (_model is not null) _model.Editor.Changed -= Refresh;
        _model = model;
        if (_model is not null) _model.Editor.Changed += Refresh;
        Refresh();
    }

    private void Refresh()
    {
        _active?.Hide();
        if (_model is null || _model.Editor.IsBusy) return;
        var menus = _model.Editor.Menus();
        foreach (var (hid, (target, flag)) in _views)
        {
            var menu = menus[hid];
            var kind = menu.Reserved ? MfdLayoutAssignmentKind.Navigation :
                _model.Editor.Path.Count == 1 ? MfdLayoutAssignmentKind.Page : MfdLayoutAssignmentKind.Function;
            var state = menu.Label.Length == 0 ? MfdLayoutInputVisualState.Free : MfdLayoutInputVisualState.Assigned;
            flag.Text = menu.Label;
            flag.Foreground = MfdLayoutVisuals.SlotLabelBrush(state, kind);
            target.BorderBrush = MfdLayoutVisuals.SlotBorderBrush(state, kind);
            var name = $"HID {hid} · {menu.Location.Title} · {menu.Label}";
            AutomationProperties.SetName(target, name);
            ToolTipService.SetToolTip(target, name);
        }
    }

    private void ShowMenu(Button anchor, int hid)
    {
        if (_model is null || _model.Editor.IsBusy) return;
        var editor = _model.Editor;
        var menus = editor.Menus();
        var menu = menus[hid];
        var size = XamlRoot.Size;
        var panel = new StackPanel { Spacing = 5, Width = Math.Min(260, Math.Max(1, size.Width - 80)) };
        var flyout = new Flyout
        {
            Placement = FlyoutPlacementMode.Right,
            ShouldConstrainToRootBounds = true,
            Content = new ScrollViewer { Content = panel, MaxHeight = Math.Min(460, Math.Max(1, size.Height - 96)),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto }
        };
        panel.Children.Add(new TextBlock { Text = $"{menu.Location.Title}   /   HID {hid}", Opacity = .75 });
        panel.Children.Add(new TextBlock { Text = menu.Label.Length == 0 ? "Unassigned" : menu.Label,
            FontSize = 18, TextWrapping = TextWrapping.Wrap });

        Button Add(string text, Func<Task> command)
        {
            var item = new Button { Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left };
            item.Click += async (_, _) =>
            {
                flyout.Hide();
                if (editor.Location == menu.Location && !editor.IsBusy) await command();
            };
            panel.Children.Add(item);
            return item;
        }

        if (menu.Reserved)
            panel.Children.Add(new TextBlock { Text = "Reserved navigation" });
        else
        {
            if (menu.Current?.Destination is { } destination)
                Add($"Open {destination.Title}  ›", () => { editor.Open(hid); return Task.CompletedTask; });
            if (menu.Label.Length != 0) Add("Remove assignment", () => editor.AssignAsync(hid, null));
            var filter = new TextBox { PlaceholderText = "Filter assignments" };
            if (menu.Choices.Count > 7) panel.Children.Add(filter);
            if (menu.Choices.Count == 0)
                panel.Children.Add(new TextBlock { Text = "No configurable actions", TextWrapping = TextWrapping.Wrap });
            foreach (var choice in menu.Choices)
            {
                var origin = menus.Values.FirstOrDefault(m => m.Hid != hid && m.Current == choice);
                var hint = origin is null ? "" : $"  ·  move from HID {origin.Hid}";
                var item = Add(choice.Label + hint + (choice.Destination is null ? "" : "  ›"),
                    () => editor.AssignAsync(hid, choice.Function));
                item.IsEnabled = choice.Function != menu.Current?.Function;
                filter.TextChanged += (_, _) => item.Visibility =
                    choice.Label.Contains(filter.Text.Trim(), StringComparison.OrdinalIgnoreCase)
                        ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        _active = flyout;
        void CloseOnResize(object sender, SizeChangedEventArgs args) => flyout.Hide();
        SizeChanged += CloseOnResize;
        flyout.Closed += (_, _) =>
        {
            SizeChanged -= CloseOnResize;
            if (_active == flyout) _active = null;
        };
        flyout.ShowAt(anchor);
    }
}

