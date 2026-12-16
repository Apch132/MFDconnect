using MFDConnect.UI.ViewModels.Launcher;
using Microsoft.Extensions.DependencyInjection;
using MFDConnect.Core.DependencyInjection;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Configuration;
using MFDConnect.UI.DependencyInjection;

namespace MFDConnect.UI.Tests;

public sealed class DisplaysCalibration0086DTests
{
    [Fact]
    public void DisplaysPage_ExposesNominalCalibration_AndCanRestore()
    {
        using var provider = BuildProvider();
        var displays = provider.GetRequiredService<DisplaysPageViewModel>();
        var configuration = provider.GetRequiredService<ILauncherConfigurationService>();

        Assert.Equal(0, displays.CalibrationOffsetX);
        Assert.Equal(256, displays.CalibrationOffsetY);
        Assert.Equal(768, displays.CalibrationWidth);
        Assert.Equal(768, displays.CalibrationHeight);

        displays.NudgeCalibrationCommand.Execute("Y:8");
        Assert.Equal(264, displays.CalibrationOffsetY);
        Assert.Equal(nameof(CalibrationState.Custom), displays.CalibrationStateLabel);

        displays.RestoreNominalCalibrationCommand.Execute(null);
        Assert.Equal(256, displays.CalibrationOffsetY);
        Assert.Equal(nameof(CalibrationState.Nominal), displays.CalibrationStateLabel);

        displays.NudgeCalibrationCommand.Execute("X:2");
        displays.SaveCalibrationCommand.Execute(null);
        Assert.Equal(2, configuration.Current.Instances.Single().Calibration.OffsetX);
        Assert.Equal(CalibrationState.Custom, configuration.Current.Instances.Single().Calibration.State);
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddMfdCore();
        services.AddMfdUi();
        return services.BuildServiceProvider();
    }
}
