using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Tests;

/// <summary>
/// V2 keeps four civil presentation keys on <see cref="MfdPageKey"/>. They are routed by
/// <c>MfdOsbRoutes</c> / <c>MfdPageFactory</c>, not by the default MIL Builder catalogue.
/// Adding them to the Builder would change CIV Key Bindings: <c>OsbEditor</c> currently
/// returns only civil choices when the Builder has no page for the runtime key.
/// </summary>
internal static class BuilderRuntimePageKeys
{
    public static readonly MfdPageKey[] CivilOnly =
    [
        MfdPageKey.FlightPlan,
        MfdPageKey.Waypoints,
        MfdPageKey.Systems,
        MfdPageKey.Performance,
    ];

    public static MfdPageKey[] OwnedByDefaultBuilder() =>
        Enum.GetValues<MfdPageKey>().Except(CivilOnly).ToArray();
}
