using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.UI.ViewModels.Mfd;

/// <summary>
/// HOME — navigation root (016.4). No telemetry, no dashboard, no widgets.
/// Page entry labels come from Builder OSB chrome; openers exist for tests / API.
/// </summary>
public partial class MfdHomePageViewModel : ObservableObject
{
    private readonly IMfdNavigationService _navigation;

    public MfdHomePageViewModel(IMfdNavigationService navigation)
    {
        _navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
    }

    public string PageTitle { get; } = "HOME";

    /// <summary>Test / programmatic opener — not bound to on-screen widgets.</summary>
    [RelayCommand]
    private void OpenPage(MfdPageKey page) => _navigation.Navigate(page);

    [RelayCommand]
    private void OpenHud() => _navigation.Navigate(MfdPageKey.Hud);

    [RelayCommand]
    private void OpenEngine() => _navigation.Navigate(MfdPageKey.Engine);

    [RelayCommand]
    private void OpenInfo() => _navigation.Navigate(MfdPageKey.Info);

    [RelayCommand]
    private void OpenFuel() => _navigation.Navigate(MfdPageKey.Fuel);

    [RelayCommand]
    private void OpenElectrical() => _navigation.Navigate(MfdPageKey.Electrical);

    [RelayCommand]
    private void OpenHydraulics() => _navigation.Navigate(MfdPageKey.Hydraulics);

    [RelayCommand]
    private void OpenGear() => _navigation.Navigate(MfdPageKey.Gear);

    [RelayCommand]
    private void OpenRadios() => _navigation.Navigate(MfdPageKey.Radios);

    [RelayCommand]
    private void OpenAutopilot() => _navigation.Navigate(MfdPageKey.Autopilot);

    [RelayCommand]
    private void OpenHsi() => _navigation.Navigate(MfdPageKey.Hsi);

    [RelayCommand]
    private void OpenEnvironment() => _navigation.Navigate(MfdPageKey.Environment);

    [RelayCommand]
    private void OpenChecklist() => _navigation.Navigate(MfdPageKey.Checklist);

    [RelayCommand]
    private void OpenMap() => _navigation.Navigate(MfdPageKey.Map);

    [RelayCommand]
    private void OpenSettings() => _navigation.Navigate(MfdPageKey.Settings);

    [RelayCommand]
    private void OpenHardware() => _navigation.Navigate(MfdPageKey.Hardware);
}
