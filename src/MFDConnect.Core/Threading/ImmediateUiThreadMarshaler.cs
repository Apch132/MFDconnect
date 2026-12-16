using MFDConnect.Shared.Contracts;

namespace MFDConnect.Core.Threading;

/// <summary>Test / headless marshaler — executes inline on the calling thread.</summary>
public sealed class ImmediateUiThreadMarshaler : IUiThreadMarshaler
{
    public static ImmediateUiThreadMarshaler Instance { get; } = new();

    public bool CheckAccess() => true;

    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        action();
    }
}
