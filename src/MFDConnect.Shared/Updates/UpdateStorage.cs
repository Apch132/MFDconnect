using System.Text;

namespace MFDConnect.Shared.Updates;

/// <summary>Names shared between the Launcher and <c>Update-Supervisor.ps1</c>.</summary>
public static class UpdateFiles
{
    public const string SupervisorLock = "supervisor.lock";
    public const string DownloadLock = "download.lock";
    public const string AttemptsFolder = "attempts";
    public const string SetupMutex = @"Local\MFDConnectSetup-2C9BC33F";
}

/// <summary>
/// Cross-process lock held through an exclusive file handle. Windows releases the handle when
/// the owner exits or is killed, so an interrupted process never leaves a stale lock. The lock
/// file itself is never deleted.
/// </summary>
public static class ExclusiveFileLock
{
    public static FileStream? TryAcquire(string path)
    {
        try
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static bool IsHeld(string path)
    {
        if (!File.Exists(path)) return false;
        using var probe = TryAcquire(path);
        return probe is null;
    }
}

/// <summary>
/// Writes a complete temporary file beside the destination, then renames it over the destination.
/// An interruption leaves the previous content untouched.
/// </summary>
public static class AtomicFile
{
    private const int ReplaceAttempts = 20;

    public static void WriteAllText(string path, string content) =>
        Write(path, stream => stream.Write(new UTF8Encoding(false).GetBytes(content)));

    public static void Write(string path, Action<Stream> produce)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                produce(stream);
                stream.Flush(flushToDisk: true);
            }

            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    File.Move(temporary, path, overwrite: true);
                    return;
                }
                // A reader or scanner can hold the destination for a moment.
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < ReplaceAttempts)
                {
                    Thread.Sleep(50);
                }
            }
        }
        finally
        {
            try { if (File.Exists(temporary)) File.Delete(temporary); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
