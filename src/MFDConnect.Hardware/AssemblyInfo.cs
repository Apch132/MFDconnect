using MFDConnect.Shared;

namespace MFDConnect.Hardware;

/// <summary>
/// Assembly anchor for the Hardware adapter project (005.1 — real HID discovery).
/// </summary>
public static class AssemblyMarker
{
    public static string ProductName => ProductInfo.Name;

    public static string HidLibrary => $"{HidHardwareProvider.ProviderName} {HidHardwareProvider.HidSharpPackageVersion}";
}
