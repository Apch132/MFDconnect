namespace MFDConnect.Shared.Contracts;

/// <summary>
/// Marshals callbacks onto the UI thread. Core/tests use an immediate implementation;
/// the Launcher registers a DispatcherQueue-backed marshaler (008.6F).
/// </summary>
public interface IUiThreadMarshaler
{
    /// <summary>True when the caller is already on the UI thread.</summary>
    bool CheckAccess();

    /// <summary>
    /// Runs <paramref name="action"/> on the UI thread (inline when already there).
    /// Never throws for subscriber failures — callers should catch inside the action if needed.
    /// </summary>
    void Post(Action action);
}
