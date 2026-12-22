using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Updates;

namespace MFDConnect.UI.Views.Launcher;

public sealed class UpdatePanelView : UserControl
{
    private readonly ISoftwareUpdateService _updates;
    private readonly TextBlock _body = new() { TextWrapping = TextWrapping.Wrap, Foreground = Ink(0xFFD5DDD8) };
    private readonly TextBlock _notes = new() { TextWrapping = TextWrapping.Wrap, Foreground = Ink(0xFFC5D0CB), FontSize = 12 };
    private readonly ProgressBar _progress = new() { Minimum = 0, Maximum = 100, Height = 8 };
    private readonly TextBlock _progressLabel = new() { Foreground = Ink(0xFFD5DDD8), FontSize = 12 };
    private readonly StackPanel _actions = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
    private readonly ToggleSwitch _automatic = new() { Header = "Install automatically after download", OffContent = "Manual", OnContent = "Automatic" };

    public UpdatePanelView(ISoftwareUpdateService updates)
    {
        _updates = updates;
        var close = Action("CLOSE", () => _updates.ClosePanel());
        var root = new Border
        {
            Background = Ink(0xF2101614),
            BorderBrush = Ink(0xFF8A6230),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(18),
            MaxWidth = 640,
            MaxHeight = 520,
            Child = new ScrollViewer
            {
                Content = new StackPanel
                {
                    Spacing = 10,
                    Children =
                    {
                        new TextBlock { Text = "SOFTWARE UPDATE", FontFamily = new FontFamily("Consolas"), CharacterSpacing = 120, Foreground = Ink(0xFFE2A33C) },
                        _body,
                        _notes,
                        _progress,
                        _progressLabel,
                        _automatic,
                        _actions,
                        close,
                    },
                },
            },
        };
        Content = root;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        Refresh();
    }

    public void Refresh()
    {
        var snap = _updates.Snapshot;
        var release = snap.Release;
        _body.Text =
            $"Installed version: {snap.InstalledVersion}\n" +
            $"Available version: {release?.VersionText ?? "—"}\n" +
            $"Published: {(release?.PublishedAt is { } when ? when.UtcDateTime.ToString("yyyy-MM-dd") : "—")}\n" +
            $"Installer size: {FormatSize(release?.Installer.Size ?? 0)}\n" +
            $"Integrity: {(snap.IntegrityVerified ? "SHA-256 verified" : string.IsNullOrWhiteSpace(snap.IntegrityDetail) ? "Not verified" : snap.IntegrityDetail)}\n" +
            $"Status: {snap.Detail}\n" +
            "SHA-256 confirms the published file digest. It is not a digital signature. The installer is unsigned.";
        _notes.Text = string.IsNullOrWhiteSpace(release?.Notes) ? "No patch notes." : release.Notes;
        _progress.Value = snap.Progress * 100;
        _progressLabel.Text = snap.Phase == UpdatePhase.Downloading || snap.BytesReceived > 0
            ? $"{FormatSize(snap.BytesReceived)} / {FormatSize(snap.BytesTotal)}   {snap.Progress * 100:0}%"
            : "";
        _progress.Visibility = snap.Phase is UpdatePhase.Downloading or UpdatePhase.Verifying or UpdatePhase.Verified
            ? Visibility.Visible : Visibility.Collapsed;

        _actions.Children.Clear();
        if (snap.Phase is UpdatePhase.Ready or UpdatePhase.Failed)
            _actions.Children.Add(Action("DOWNLOAD UPDATE", () => _ = _updates.DownloadAsync()));
        if (snap.Phase == UpdatePhase.Downloading)
            _actions.Children.Add(Action("CANCEL DOWNLOAD", _updates.CancelDownload));
        if (snap.Phase == UpdatePhase.Verified)
        {
            _actions.Children.Add(Action("INSTALL UPDATE", () => _ = _updates.InstallAsync(_automatic.IsOn)));
            _actions.Children.Add(Action("OPEN DOWNLOAD FOLDER", _updates.OpenDownloadFolder));
        }
        if (snap.Phase is UpdatePhase.Ready or UpdatePhase.Failed)
            _actions.Children.Add(Action("DOWNLOAD & INSTALL", () => _ = _updates.DownloadAndInstallAsync(_automatic.IsOn)));
        if (_updates.ReleaseNotesUri is not null)
            _actions.Children.Add(Action("RELEASE NOTES", OpenNotes));
    }

    private void OpenNotes()
    {
        if (_updates.ReleaseNotesUri is { } uri)
            _ = Windows.System.Launcher.LaunchUriAsync(uri);
    }

    private static Button Action(string label, Action click)
    {
        var button = new Button
        {
            Content = label,
            FontFamily = new FontFamily("Consolas"),
            Padding = new Thickness(10, 6, 10, 6),
        };
        button.Click += (_, _) => click();
        return button;
    }

    private static string FormatSize(long bytes) =>
        bytes <= 0 ? "—" : bytes >= 1024 * 1024 ? $"{bytes / (1024d * 1024d):0.0} MB" : $"{bytes / 1024d:0} KB";

    private static SolidColorBrush Ink(uint argb) => new(Windows.UI.Color.FromArgb(
        (byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb));
}
