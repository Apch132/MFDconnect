using MFDConnect.Shared.Models.Telemetry;
using SimConnect.NET;

namespace MFDConnect.SimConnect;

/// <summary>
/// Named SimVar one-shots. Rewrites SimConnect.NET's generic
/// <c>Request 'Double' timed out</c> into a business SimVar label.
/// Optional failures never abort the surrounding sample.
/// Serialized via <see cref="SimConnectRequestGate"/> (010.2A).
/// No direct handle polling outside the wrapper dispatcher.
/// </summary>
internal static class SimConnectSimVarReader
{


    public static async Task<(bool Ok, T? Value, string? Fault)> TryGetAsync<T>(
        SimConnectClient client,
        string simVarName,
        string unit,
        CancellationToken cancellationToken,
        SimConnectPacketCorrelationRegistry? correlation = null,
        string? catalogId = null,
        string? group = null,
        string? cadence = null,
        string operation = "SimVar.GetAsync")
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(simVarName);

        await SimConnectRequestGate.Mutex.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!client.IsConnected || client.Handle == IntPtr.Zero)
            {
                return (false, default, TelemetryFaultFormatter.Truncate(
                    $"step=SimVar · NotConnected: SimVar '{simVarName}' skipped"));
            }


            if (correlation is not null)
            {
                correlation.BeginInFlight(
                    operation, simVarName, unit, catalogId, group, cadence);
            }

            try
            {
                var value = await client.SimVars
                    .GetAsync<T>(simVarName, unit, cancellationToken: cancellationToken)
                    .ConfigureAwait(false);


                return (true, value, null);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                return (false, default, FormatFault(ex, simVarName, unit));
            }
            finally
            {
                correlation?.EndInFlight();
            }
        }
        finally
        {
            SimConnectRequestGate.Mutex.Release();
        }
    }

    public static string FormatFault(Exception exception, string simVarName, string? unit = null)
    {
        ArgumentNullException.ThrowIfNull(exception);
        ArgumentException.ThrowIfNullOrWhiteSpace(simVarName);

        var label = string.IsNullOrWhiteSpace(unit)
            ? simVarName.Trim()
            : $"{simVarName.Trim()} ({unit.Trim()})";

        if (exception is TimeoutException
            || exception.Message.Contains("timed out", StringComparison.OrdinalIgnoreCase))
        {
            var hr = exception.HResult != 0 ? $" · hr=0x{exception.HResult:X8}" : string.Empty;
            return TelemetryFaultFormatter.Truncate(
                $"step=SimVar · TimeoutException: SimVar '{label}' timed out{hr}");
        }

        return TelemetryFaultFormatter.FormatException(exception, $"SimVar:{label}");
    }

}
