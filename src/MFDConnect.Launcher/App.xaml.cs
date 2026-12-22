using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using MFDConnect.Launcher.Hosting;
using MFDConnect.Core.Keymap;
using MFDConnect.Shared.Contracts;
using MFDConnect.UI.Views.Launcher;
using MFDConnect.UI.Views.Mfd;
using MFDConnect.UI.Views.Runtime;

namespace MFDConnect.Launcher;

public partial class App : Application
{
    private Window? _window;
    private ServiceProvider? _services;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _services = ServiceRegistration.BuildServiceProvider(DispatcherQueue.GetForCurrentThread());

        // 009.1 — activate OSB navigation bridge (subscribes to IHardwareInputBus).
        _ = _services.GetRequiredService<IMfdOsbNavigationBridge>();

        // 017.1 — the Launcher replaces Core diagnostics, so Layout must be initialized
        // explicitly at boot. Otherwise a legacy persisted Keymap can remain active until
        // the Layout editor is opened for the first time.
        var layout = _services.GetRequiredService<IMfdLayoutService>();
        var catalog = _services.GetRequiredService<IKeymapRuntimeCatalog>();
        var controls = MfdDisplayControlBindings.Create(layout.Current.PhysicalInputs);
        var bound = controls.Count(c => catalog.Bindings.Any(b => b.IsEnabled && b.PhysicalInputId.Equals(c.PhysicalInputId)
            && b.FunctionId == c.FunctionId));
        _services.GetRequiredService<IRuntimeDiagnosticLog>().Append("MFD Controls", bound == controls.Count ? "Info" : "Warning",
            $"Startup: layout projection={layout.Diagnostics.ProjectionStatus}; dedicated defaults={bound}/{controls.Count}; profile={catalog.ActiveProfileId}.");

        // 009.2 — start continuous CarrierAce HID readers (publish → bus → OSB bridge).
        var inputHost = _services.GetRequiredService<IHardwareInputReaderHost>();
        _ = inputHost.StartAsync();

        // 009.0/009.1 — fill MFD runtime content slot; bind instance id for OSB routing.
        MfdRuntimeHostView.ConfigureWorkspaceFactory(instanceId =>
        {
            var workspace = _services.GetRequiredService<MfdWorkspaceView>();
            if (!string.IsNullOrWhiteSpace(instanceId))
            {
                workspace.BindInstance(instanceId);
            }

            return workspace;
        });

        _ = _services.GetRequiredService<SimConnect.Efb.EfbHost>();
        var launcherView = _services.GetRequiredService<LauncherView>();

        _window = new MainWindow(launcherView);
        var updateHost = _services.GetRequiredService<MFDConnect.Integrations.Updates.LauncherUpdateHost>();
        updateHost.Dispatch = action => _window.DispatcherQueue.TryEnqueue(() => action());
        updateHost.Exit = () => _window.Close();
        _window.Closed += OnMainWindowClosed;
        _window.Activate();
    }

    private async void OnMainWindowClosed(object sender, WindowEventArgs args)
    {
        if (_window is not null)
        {
            _window.Closed -= OnMainWindowClosed;
        }

        if (_services is not null)
        {
            try
            {
                var orchestrator = _services.GetService<ILauncherSessionOrchestrator>();
                if (orchestrator is not null)
                {
                    await orchestrator.StopAsync().ConfigureAwait(true);
                }
            }
            catch
            {
                // Best-effort stop on close — never block disposal.
            }

            try
            {
                var inputHost = _services.GetService<IHardwareInputReaderHost>();
                if (inputHost is not null)
                {
                    await inputHost.StopAsync().ConfigureAwait(true);
                    await inputHost.DisposeAsync().ConfigureAwait(true);
                }
            }
            catch
            {
                // Best-effort HID reader shutdown.
            }

            await _services.GetRequiredService<SimConnect.Efb.EfbHost>().StopAsync();
            // Some singletons are only IAsyncDisposable; a synchronous Dispose throws and ends the process.
            await _services.DisposeAsync();
            _services = null;
        }
    }
}
