using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using MFDConnect.UI.Views.Launcher;
using WinRT.Interop;

namespace MFDConnect.Launcher;

public sealed partial class MainWindow : Window
{
    private const int SwpNoMove = 0x0002;
    private const int SwpNoZOrder = 0x0004;
    private const int SwpNoActivate = 0x0010;

    public MainWindow(LauncherView launcherView)
    {
        ArgumentNullException.ThrowIfNull(launcherView);

        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppTitleBar.Title = "MFDConnect";
        Title = "MFDConnect";

        var iconPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
        if (System.IO.File.Exists(iconPath))
        {
            AppWindow.SetIcon(iconPath);
        }

        ShellHost.Content = launcherView;

        Activated += OnActivatedOnce;
    }

    private void OnActivatedOnce(object sender, WindowActivatedEventArgs args)
    {
        Activated -= OnActivatedOnce;
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, ApplyConfiguratorWindowSize);
    }

    private void ApplyConfiguratorWindowSize()
    {
        var hwnd = WindowNative.GetWindowHandle(this);
        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 1280, 840, SwpNoMove | SwpNoZOrder | SwpNoActivate);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(
        IntPtr hWnd,
        IntPtr hWndInsertAfter,
        int x,
        int y,
        int cx,
        int cy,
        uint uFlags);
}
