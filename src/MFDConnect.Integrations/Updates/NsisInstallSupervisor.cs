using System.Diagnostics;
using System.Text.Json;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Updates;

namespace MFDConnect.Integrations.Updates;

/// <summary>
/// Launcher side of the install protocol. The supervisor process may run NSIS only after this
/// class writes a single-use authorization for its attempt, at the moment the window closes.
/// </summary>
public sealed class NsisInstallSupervisor : IInstallSupervisor
{
    private static readonly TimeSpan DefaultReadyTimeout = TimeSpan.FromSeconds(90);
    private static readonly TimeSpan ExitRequestTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan AuthorizationLifetime = TimeSpan.FromMinutes(10);

    private readonly IIntegrityVerifier _integrity;
    private readonly IUpdateHost _host;
    private readonly string _scriptSource;
    private readonly string _workDirectory;
    private readonly string _installRoot;
    private readonly TimeSpan _readyTimeout;
    private readonly object _sync = new();
    private Attempt? _current;

    public NsisInstallSupervisor(IIntegrityVerifier integrity, IUpdateHost host, string scriptSource, string workDirectory)
        : this(integrity, host, scriptSource, workDirectory,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "MFDConnect"),
            DefaultReadyTimeout)
    {
    }

    internal NsisInstallSupervisor(
        IIntegrityVerifier integrity, IUpdateHost host, string scriptSource, string workDirectory,
        string installRoot, TimeSpan readyTimeout)
    {
        _integrity = integrity;
        _host = host;
        _scriptSource = scriptSource;
        _workDirectory = workDirectory;
        _installRoot = installRoot;
        _readyTimeout = readyTimeout;
        _host.SessionChanged += (_, _) =>
        {
            if (_host.SessionActive) Revoke();
        };
    }

    /// <summary>Supervisor process of the latest attempt, for diagnostics and tests.</summary>
    internal Process? SupervisorProcess { get; private set; }

    private string AttemptsDirectory => Path.Combine(_workDirectory, UpdateFiles.AttemptsFolder);

    public async Task<InstallPreparation> PrepareAsync(
        OfficialRelease release,
        string installerPath,
        string expectedSha256,
        bool silent,
        Func<bool> stillAuthorized,
        CancellationToken cancellationToken)
    {
        Attempt attempt;
        lock (_sync)
        {
            if (_current is { Running: true })
                return Refused("An update supervisor is already running.");
            attempt = _current = new Attempt(Guid.NewGuid().ToString("N"));
        }

        var started = false;
        try
        {
            if (BlockingReason(attempt, stillAuthorized) is { } early)
                return Refused(early);
            if (!File.Exists(installerPath))
                return Refused("The verified installer is missing.");
            if (!Path.GetFileName(installerPath).Equals(release.Installer.Name, StringComparison.OrdinalIgnoreCase))
                return Refused("Installer name does not match the official release.");
            if (!UpdateEndpoints.TryNormalizeSha256(expectedSha256, out var hash))
                return Refused("SHA-256 digest is unavailable.");
            if (!File.Exists(_scriptSource))
                return Refused("The update supervisor is missing.");
            if (ExclusiveFileLock.IsHeld(Path.Combine(_workDirectory, UpdateFiles.SupervisorLock)))
                return Refused("An update supervisor is already running.");
            if (SetupRunning())
                return Refused("Another MFDConnect setup is running.");

            var check = await _integrity.VerifyAsync(installerPath, hash, cancellationToken).ConfigureAwait(false);
            if (!check.Verified)
                return Refused(check.Detail);
            if (BlockingReason(attempt, stillAuthorized) is { } afterHash)
                return Refused(afterHash);

            var script = CopyScripts();
            Directory.CreateDirectory(AttemptsDirectory);
            var process = Process.Start(StartInfo(script, attempt.Id, release, installerPath, hash, silent));
            if (process is null)
                return Refused("The update supervisor could not start.");
            attempt.Process = SupervisorProcess = process;

            if (await WaitUntilReadyAsync(attempt, process, cancellationToken).ConfigureAwait(false) is { } notReady)
                return Refused(notReady);

            var exit = _host.RequestExitAsync(() => Authorize(attempt, process, stillAuthorized));
            if (!await exit.WaitAsync(ExitRequestTimeout, cancellationToken).ConfigureAwait(false))
            {
                return Refused(BlockingReason(attempt, stillAuthorized)
                    ?? "MFDConnect could not be closed. Setup was not authorized.");
            }

            started = true;
            return new(true, "Waiting for MFDConnect to close, then running the NSIS installer.", false, DescribeEndAsync(process));
        }
        catch (OperationCanceledException)
        {
            return Refused("Installation was cancelled.");
        }
        catch (TimeoutException)
        {
            return Refused("MFDConnect could not be closed. Setup was not authorized.");
        }
        catch (Exception ex)
        {
            return Refused("The update supervisor could not start. " + ex.Message);
        }
        finally
        {
            if (!started) Abandon(attempt);
        }
    }

    public void Revoke()
    {
        lock (_sync)
        {
            if (_current is not null)
            {
                _current.Revoked = true;
                Cancel(_current.Id);
            }

            // Also covers a supervisor left by an earlier Launcher process.
            foreach (var ready in FilesMatching("*.ready"))
                Cancel(Path.GetFileNameWithoutExtension(ready));
            foreach (var authorization in FilesMatching("*.authorize"))
                TryDelete(authorization);
        }
    }

    private static InstallPreparation Refused(string detail) => new(false, detail, true);

    private void Abandon(Attempt attempt)
    {
        lock (_sync)
        {
            attempt.Revoked = true;
            Cancel(attempt.Id);
            if (ReferenceEquals(_current, attempt)) _current = null;
        }
    }

    private void Cancel(string attemptId)
    {
        TryDelete(Path.Combine(AttemptsDirectory, attemptId + ".authorize"));
        if (!Directory.Exists(AttemptsDirectory)) return;
        try { File.WriteAllText(Path.Combine(AttemptsDirectory, attemptId + ".cancel"), ""); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private bool Authorize(Attempt attempt, Process process, Func<bool> stillAuthorized)
    {
        lock (_sync)
        {
            if (BlockingReason(attempt, stillAuthorized) is not null || process.HasExited) return false;
            AtomicFile.WriteAllText(
                Path.Combine(AttemptsDirectory, attempt.Id + ".authorize"),
                JsonSerializer.Serialize(new Dictionary<string, string>
                {
                    ["AttemptId"] = attempt.Id,
                    ["ExpiresUtc"] = DateTimeOffset.UtcNow.Add(AuthorizationLifetime).ToString("o"),
                }));
            return true;
        }
    }

    private string? BlockingReason(Attempt attempt, Func<bool> stillAuthorized)
    {
        if (_host.SessionActive)
            return "An MFD session is active. Installation waits until the session is stopped.";
        if (_host.LauncherInstanceCount > 1)
            return "Close the other MFDConnect windows before installation.";
        if (attempt.Revoked || !stillAuthorized())
            return "Installation was cancelled before MFDConnect closed.";
        return null;
    }

    private async Task<string?> WaitUntilReadyAsync(Attempt attempt, Process process, CancellationToken cancellationToken)
    {
        var ready = Path.Combine(AttemptsDirectory, attempt.Id + ".ready");
        var waited = Stopwatch.StartNew();
        while (!File.Exists(ready))
        {
            if (process.HasExited) return DescribeExit(process.ExitCode);
            if (attempt.Revoked) return "Installation was cancelled before MFDConnect closed.";
            if (waited.Elapsed > _readyTimeout) return "The update supervisor did not become ready. Setup was not authorized.";
            await Task.Delay(50, cancellationToken).ConfigureAwait(false);
        }

        return null;
    }

    private async Task<string> DescribeEndAsync(Process process)
    {
        await process.WaitForExitAsync().ConfigureAwait(false);
        return DescribeExit(process.ExitCode);
    }

    private string DescribeExit(int exitCode)
    {
        if (exitCode == 6) return "An update supervisor is already running.";
        var result = InstallResultStore.TryRead(Path.Combine(_workDirectory, InstallResultStore.ResultFileName));
        return result is { Detail.Length: > 0 }
            ? result.Detail
            : "The update supervisor stopped with exit code " + exitCode + ".";
    }

    private string CopyScripts()
    {
        Directory.CreateDirectory(_workDirectory);
        var source = Path.GetDirectoryName(_scriptSource) ?? "";
        var script = Path.Combine(_workDirectory, "Update-Supervisor.ps1");
        File.Copy(_scriptSource, script, true);
        foreach (var name in new[] { "Update-SupervisorLib.ps1", "Prerequisites.ps1" })
        {
            var companion = Path.Combine(source, name);
            if (File.Exists(companion)) File.Copy(companion, Path.Combine(_workDirectory, name), true);
        }

        return script;
    }

    private ProcessStartInfo StartInfo(
        string script, string attemptId, OfficialRelease release, string installerPath, string hash, bool silent)
    {
        var args = string.Join(" ",
            "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", Quote(script),
            "-LauncherPid", _host.LauncherProcessId.ToString(),
            "-Installer", Quote(installerPath),
            "-ExpectedSha256", Quote(hash),
            "-ExpectedVersion", Quote(release.VersionText),
            "-LauncherPath", Quote(_host.LauncherPath),
            "-ResultPath", Quote(Path.Combine(_workDirectory, InstallResultStore.ResultFileName)),
            "-AttemptId", attemptId,
            "-InstallRoot", Quote(_installRoot),
            silent ? "-Silent" : "");

        return new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe"),
            Arguments = args.Trim(),
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = _workDirectory,
        };
    }

    private static bool SetupRunning()
    {
        try
        {
            if (!Mutex.TryOpenExisting(UpdateFiles.SetupMutex, out var mutex)) return false;
            mutex.Dispose();
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
    }

    private IEnumerable<string> FilesMatching(string pattern)
    {
        try
        {
            return Directory.Exists(AttemptsDirectory) ? Directory.GetFiles(AttemptsDirectory, pattern) : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static string Quote(string value)
    {
        var trimmed = value.TrimEnd('\\');
        return "\"" + trimmed.Replace("\"", "") + "\"";
    }

    private sealed class Attempt(string id)
    {
        public string Id { get; } = id;
        public volatile bool Revoked;
        public Process? Process { get; set; }

        // Until the process exists the attempt is still being prepared.
        public bool Running => Process is null ? !Revoked : !Process.HasExited;
    }
}
