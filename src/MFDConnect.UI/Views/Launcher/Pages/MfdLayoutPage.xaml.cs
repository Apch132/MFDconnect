using MFDConnect.UI.ViewModels.Launcher;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Views.Launcher.Pages;

public sealed partial class MfdLayoutPage : Page
{
    public MfdLayoutViewModel ViewModel { get; }

    public MfdLayoutPage(MfdLayoutViewModel viewModel)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        Loaded += (_, _) =>
        {
            ViewModel.Editor.Changed += Refresh;
            Refresh();
        };
        Unloaded += (_, _) => ViewModel.Editor.Changed -= Refresh;
        Crumbs.SizeChanged += (_, _) => Trail.ChangeView(Trail.ScrollableWidth, null, null, true);
    }

    private void EditMode(object sender, SelectionChangedEventArgs args)
    {
        if (sender is ComboBox { SelectedIndex: >= 0 } mode)
            ViewModel.Editor.SelectTheme(mode.SelectedIndex == 1);
    }

    private void Refresh()
    {
        var editor = ViewModel.Editor;
        RootLabel.Content = editor.Path[0].Title;
        IsEnabled = !editor.IsBusy;
        Status.Text = editor.Status;
        ToolTipService.SetToolTip(Status, editor.Status);
        Previous.IsEnabled = editor.Path.Count > 1;
        Crumbs.Children.Clear();
        for (var i = 1; i < editor.Path.Count; i++)
        {
            var level = i;
            Crumbs.Children.Add(new TextBlock { Text = "/", VerticalAlignment = VerticalAlignment.Center });
            var link = new Button { Content = editor.Path[i].Title };
            link.Click += (_, _) => editor.GoTo(level);
            Crumbs.Children.Add(link);
        }
    }

    private void Back(object sender, RoutedEventArgs e) => ViewModel.Editor.GoTo(ViewModel.Editor.Path.Count - 2);
    private void Home(object sender, RoutedEventArgs e) => ViewModel.Editor.GoTo(0);
    private async void Save(object sender, RoutedEventArgs e) => await ViewModel.Editor.SaveAsync();
    private async void Reload(object sender, RoutedEventArgs e) => await ViewModel.Editor.ReloadAsync();

    private async void Restore(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot, Title = "Restore default assignments?",
            Content = (ViewModel.Editor.Civil ? "CIV · " : "MIL · ") + ViewModel.ActiveProfileLabel, PrimaryButtonText = "Restore", CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary) await ViewModel.Editor.RestoreAsync();
    }
}
