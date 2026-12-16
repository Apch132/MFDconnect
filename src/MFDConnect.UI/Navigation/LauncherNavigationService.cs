using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models;
using MFDConnect.UI.Views.Launcher.Pages;

namespace MFDConnect.UI.Navigation;

/// <summary>
/// Single-Frame Launcher navigation with persistent page instances.
/// </summary>
public sealed class LauncherNavigationService : ILauncherNavigationService
{
    private readonly IServiceProvider _services;
    private readonly Dictionary<LauncherPageKey, FrameworkElement> _pageCache = new();
    private Frame? _frame;

    public LauncherNavigationService(IServiceProvider services)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
    }

    public LauncherPageKey CurrentPage { get; private set; } = LauncherPageKey.Home;

    public event EventHandler? Navigated;

    public void AttachWorkspace(object workspaceHost)
    {
        ArgumentNullException.ThrowIfNull(workspaceHost);

        if (workspaceHost is not Frame frame)
        {
            throw new ArgumentException("Workspace host must be a WinUI Frame.", nameof(workspaceHost));
        }

        _frame = frame;
        Navigate(CurrentPage);
    }

    public void Navigate(LauncherPageKey page)
    {
        if (!Enum.IsDefined(page))
        {
            throw new ArgumentOutOfRangeException(nameof(page), page, "Unknown launcher page.");
        }

        if (_frame is null)
        {
            CurrentPage = page;
            return;
        }

        if (!_pageCache.TryGetValue(page, out var element))
        {
            element = CreatePage(page);
            _pageCache[page] = element;
        }

        _frame.Content = element;
        CurrentPage = page;
        Navigated?.Invoke(this, EventArgs.Empty);
    }

    private FrameworkElement CreatePage(LauncherPageKey page) => page switch
    {
        LauncherPageKey.Home => _services.GetRequiredService<HomePage>(),
        LauncherPageKey.Displays => _services.GetRequiredService<DisplaysPage>(),
        LauncherPageKey.Hardware => _services.GetRequiredService<HardwarePage>(),
        LauncherPageKey.Settings => _services.GetRequiredService<LauncherSettingsPage>(),
        LauncherPageKey.MfdLayout => _services.GetRequiredService<MfdLayoutPage>(),
        LauncherPageKey.Diagnostics => _services.GetRequiredService<DiagnosticsPage>(),
        LauncherPageKey.About => _services.GetRequiredService<AboutPage>(),
        _ => throw new ArgumentOutOfRangeException(nameof(page), page, "Unknown launcher page."),
    };
}
