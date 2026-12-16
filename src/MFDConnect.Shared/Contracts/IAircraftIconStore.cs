using MFDConnect.Shared.Models.Configuration;

namespace MFDConnect.Shared.Contracts;

public readonly record struct IconScope(string Configuration, string Profile, string Instance)
{
    public static IconScope For(LauncherConfiguration config, MfdInstanceConfiguration mfd) =>
        new(config.Id.Value, (mfd.UxProfileOverrideId ?? config.ActiveUxProfileId).Value, mfd.Id.Value);
}

public sealed record AircraftIcons(string? OverrideId = null, int Ownship = 100, int Traffic = 100);

public interface IAircraftIconStore
{
    event Action? Changed;
    string? Error { get; }
    AircraftIcons Read(IconScope scope, string? title);
    void Save(IconScope scope, string? title, AircraftIcons preferences);
}
