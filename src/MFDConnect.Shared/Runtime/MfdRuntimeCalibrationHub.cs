using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Shared.Runtime;

/// <summary>
/// Live bridge between Launcher calibration UI and open MFD runtime windows (008.6D).
/// No UI dependency — pure pub/sub.
/// </summary>
public static class MfdRuntimeCalibrationHub
{
    public static event Action<MfdInstanceId, D1CalibrationConfiguration, bool>? Changed;

    public static void Publish(MfdInstanceId instanceId, D1CalibrationConfiguration calibration, bool showMire) =>
        Changed?.Invoke(instanceId, calibration, showMire);
}
