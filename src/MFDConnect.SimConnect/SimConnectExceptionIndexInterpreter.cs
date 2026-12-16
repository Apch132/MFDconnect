namespace MFDConnect.SimConnect;

/// <summary>
/// Interprets SimConnect <c>SIMCONNECT_RECV_EXCEPTION.dwIndex</c> for the native call
/// used by SimConnect.NET scalar Gets (010.2C).
/// </summary>
/// <remarks>
/// SimConnect documents <c>dwIndex</c> as a 1-based parameter index into the failing API call.
/// Scalar <c>GetAsync</c> ends in <c>SimConnect_RequestDataOnSimObject</c>:
/// <list type="number">
/// <item><description>1 — RequestID</description></item>
/// <item><description>2 — DefineID</description></item>
/// <item><description>3 — ObjectID</description></item>
/// <item><description>4 — Period</description></item>
/// <item><description>5 — Flags</description></item>
/// </list>
/// Observed field symptom <c>Index=2</c> therefore means the DefineID argument was rejected
/// (UnrecognizedId), not RequestID / ObjectID.
/// </remarks>
internal static class SimConnectExceptionIndexInterpreter
{
    public const string RequestDataOnSimObject = "RequestDataOnSimObject";

    public static string Describe(int? index, string? operation = null)
    {
        if (index is null)
        {
            return "—";
        }

        // SimConnect.NET GetAsync path always bottoms out in RequestDataOnSimObject for scalars.
        var api = ResolveApi(operation);
        if (string.Equals(api, RequestDataOnSimObject, StringComparison.OrdinalIgnoreCase))
        {
            return index.Value switch
            {
                1 => "RequestID (RequestDataOnSimObject arg 1)",
                2 => "DefineID (RequestDataOnSimObject arg 2)",
                3 => "ObjectID (RequestDataOnSimObject arg 3)",
                4 => "Period (RequestDataOnSimObject arg 4)",
                5 => "Flags (RequestDataOnSimObject arg 5)",
                _ => $"RequestDataOnSimObject arg Index={index.Value}",
            };
        }

        if (string.Equals(api, "AddToDataDefinition", StringComparison.OrdinalIgnoreCase))
        {
            return index.Value switch
            {
                1 => "DefineID (AddToDataDefinition arg 1)",
                2 => "DatumName (AddToDataDefinition arg 2)",
                3 => "UnitsName (AddToDataDefinition arg 3)",
                _ => $"AddToDataDefinition arg Index={index.Value}",
            };
        }

        return $"arg Index={index.Value} · api={api}";
    }

    private static string ResolveApi(string? operation)
    {
        if (string.IsNullOrWhiteSpace(operation))
        {
            return RequestDataOnSimObject;
        }

        if (operation.Contains("AddToDataDefinition", StringComparison.OrdinalIgnoreCase))
        {
            return "AddToDataDefinition";
        }

        if (operation.Contains("ClearDataDefinition", StringComparison.OrdinalIgnoreCase))
        {
            return "ClearDataDefinition";
        }

        // SimVar.GetAsync / Foundation.GetAsync / RequestDataOnSimObject
        return RequestDataOnSimObject;
    }
}
