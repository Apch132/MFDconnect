using MFDConnect.Shared.Models.SimConnectCatalog;
using MFDConnect.Shared.Models.Telemetry.Raw;
using SimConnect.NET;

namespace MFDConnect.SimConnect;

/// <summary>
/// Reads engine SimVars (NUMBER OF ENGINES,
/// ENGINE TYPE, RPM / N1 / combustion / throttle).
/// Wire names come from the global <see cref="SimVarCatalog"/> (009.4).
/// </summary>
internal static class SimConnectEngineTelemetry
{
    /// <summary>MSFS ENGINE TYPE: 0 piston · 1 jet · 5 turboprop (others treated as jet-like for N1 preference).</summary>
    public const int EngineTypePiston = 0;
    public const int EngineTypeJet = 1;
    public const int EngineTypeTurboprop = 5;

    public const int MaxEnginesRead = 4;

    public const double PistonRpmReference = 2700.0;
    public const double TurbopropRpmReference = 1800.0;
    public const double JetRpmReference = 10000.0;

    private static readonly SimVarCatalog Catalog = SimVarCatalog.Default;

    public static async Task<EngineReadResult> ReadAsync(
        SimConnectClient client,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);

        string? lastFault = null;
        void Remember(string? fault)
        {
            if (!string.IsNullOrWhiteSpace(fault))
            {
                lastFault = fault;
            }
        }

        var countDef = Require(SimVarIds.NumberOfEngines);
        var typeDef = Require(SimVarIds.EngineType);
        var rpmDef = Require(SimVarIds.GeneralEngRpm);
        var n1Def = Require(SimVarIds.TurbEngN1);
        var thrDef = Require(SimVarIds.GeneralEngThrottle);
        var combDef = Require(SimVarIds.GeneralEngCombustion);

        var (countOk, countRaw, countFault) = await SimConnectSimVarReader
            .TryGetAsync<double>(client, countDef.ResolveSimVarName(), countDef.Unit, cancellationToken)
            .ConfigureAwait(false);
        Remember(countFault);

        var (typeOk, typeRaw, typeFault) = await SimConnectSimVarReader
            .TryGetAsync<double>(client, typeDef.ResolveSimVarName(), typeDef.Unit, cancellationToken)
            .ConfigureAwait(false);
        Remember(typeFault);

        int? engineCount = null;
        if (countOk && double.IsFinite(countRaw))
        {
            engineCount = (int)Math.Clamp(
                Math.Round(countRaw),
                TelemetryUnitConventions.MinEngineCount,
                TelemetryUnitConventions.MaxEngineCount);
        }

        int? engineType = null;
        if (typeOk && double.IsFinite(typeRaw))
        {
            engineType = (int)Math.Round(typeRaw);
        }

        var groupLabel = ResolveGroupLabel(engineType);
        var toRead = Math.Clamp(engineCount ?? 1, 0, MaxEnginesRead);
        if (toRead == 0 && engineCount is 0)
        {
            return new EngineReadResult(
                EngineCount: 0,
                EngineType: engineType,
                GroupLabel: groupLabel,
                Engines: Array.Empty<SimConnectEngineSample>(),
                PrimaryThrottleNormalized: double.NaN,
                LastFault: lastFault);
        }

        if (toRead == 0)
        {
            toRead = 1;
        }

        var engines = new SimConnectEngineSample[toRead];
        for (var i = 1; i <= toRead; i++)
        {
            var (rpmOk, rpm, rpmFault) = await SimConnectSimVarReader
                .TryGetAsync<double>(client, rpmDef.ResolveSimVarName(i), rpmDef.Unit, cancellationToken)
                .ConfigureAwait(false);
            Remember(rpmFault);

            var (n1Ok, n1, n1Fault) = await SimConnectSimVarReader
                .TryGetAsync<double>(client, n1Def.ResolveSimVarName(i), n1Def.Unit, cancellationToken)
                .ConfigureAwait(false);
            Remember(n1Fault);

            var (thrOk, thrPercent, thrFault) = await SimConnectSimVarReader
                .TryGetAsync<double>(
                    client,
                    thrDef.ResolveSimVarName(i),
                    thrDef.Unit,
                    cancellationToken)
                .ConfigureAwait(false);
            Remember(thrFault);

            var (combOk, comb, combFault) = await SimConnectSimVarReader
                .TryGetAsync<double>(client, combDef.ResolveSimVarName(i), combDef.Unit, cancellationToken)
                .ConfigureAwait(false);
            Remember(combFault);

            var power = ResolvePowerNormalized(
                engineType,
                rpmOk && double.IsFinite(rpm) ? rpm : double.NaN,
                n1Ok && double.IsFinite(n1) ? n1 : double.NaN);

            var throttle = thrOk && double.IsFinite(thrPercent)
                ? thrPercent / 100.0
                : double.NaN;

            double? combustion = null;
            if (combOk && double.IsFinite(comb))
            {
                combustion = comb >= 0.5 ? 1.0 : 0.0;
            }

            engines[i - 1] = new SimConnectEngineSample(power, throttle, combustion);
        }

        var primaryThrottle = engines.Length > 0 ? engines[0].ThrottleNormalized : double.NaN;

        return new EngineReadResult(
            EngineCount: engineCount,
            EngineType: engineType,
            GroupLabel: groupLabel,
            Engines: engines,
            PrimaryThrottleNormalized: primaryThrottle,
            LastFault: lastFault);
    }

    public static double ResolvePowerNormalized(int? engineType, double rpm, double n1Percent)
    {
        // Prefer N1 when it is meaningfully present (turbine / turboprop). Do not treat
        // ENGINE TYPE alone as a reason to force a near-zero N1 over a live RPM.
        if (double.IsFinite(n1Percent) && n1Percent > 0.5)
        {
            return Math.Clamp(n1Percent / 100.0, 0.0, 1.0);
        }

        if (double.IsFinite(rpm) && rpm > 0)
        {
            var reference = engineType switch
            {
                EngineTypePiston => PistonRpmReference,
                EngineTypeTurboprop => TurbopropRpmReference,
                EngineTypeJet => JetRpmReference,
                _ => PistonRpmReference,
            };
            return Math.Clamp(rpm / reference, 0.0, 1.0);
        }

        if (double.IsFinite(n1Percent) && n1Percent >= 0)
        {
            return Math.Clamp(n1Percent / 100.0, 0.0, 1.0);
        }

        return double.NaN;
    }

    public static string ResolveGroupLabel(int? engineType) =>
        engineType switch
        {
            EngineTypePiston => "engine-kernel:piston",
            EngineTypeJet => "engine-kernel:turbine",
            EngineTypeTurboprop => "engine-kernel:turboprop",
            3 => "engine-kernel:rotor",
            2 => "engine-kernel:none",
            null => "engine-kernel:unknown",
            _ => $"engine-kernel:type-{engineType.Value}",
        };

    private static SimVarDefinition Require(string id) =>
        Catalog.TryGet(id, out var definition)
            ? definition
            : throw new InvalidOperationException($"SimVar catalogue missing '{id}'.");

    internal sealed record EngineReadResult(
        int? EngineCount,
        int? EngineType,
        string GroupLabel,
        IReadOnlyList<SimConnectEngineSample> Engines,
        double PrimaryThrottleNormalized,
        string? LastFault);
}
