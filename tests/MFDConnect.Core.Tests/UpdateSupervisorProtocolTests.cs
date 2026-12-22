using System.Diagnostics;
using System.Text.Json;
using MFDConnect.Integrations.Updates;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Session;
using MFDConnect.Shared.Updates;

namespace MFDConnect.Core.Tests;

/// <summary>
/// Runs the shipped supervisor script in real Windows PowerShell processes. The Launcher is a
/// throwaway process that the test ends, and setup is a small compiled executable. These tests
/// expect that no real MFDConnect Launcher is running on the machine.
/// </summary>
public sealed class UpdateSupervisorProtocolTests : IClassFixture<UpdateSupervisorProtocolTests.FakeBinaries>
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(90);
    private readonly FakeBinaries _binaries;

    public UpdateSupervisorProtocolTests(FakeBinaries binaries) => _binaries = binaries;

    [Fact]
    public async Task TwoSupervisorsStartedTogether_OnlyOneOwnsTheLock()
    {
        using var rig = new Rig(_binaries);
        var first = rig.StartSupervisor();
        var second = rig.StartSupervisor();

        await Until(() => (first.Process.HasExited || second.Process.HasExited)
            && (File.Exists(first.Ready) || File.Exists(second.Ready)));

        var loser = first.Process.HasExited ? first : second;
        var winner = ReferenceEquals(loser, first) ? second : first;
        Assert.Equal(6, loser.Process.ExitCode);
        Assert.False(winner.Process.HasExited);
        Assert.False(File.Exists(loser.Ready));
        Assert.Equal(winner.Id, rig.Result("AttemptId"));
        Assert.Equal("Pending", rig.Result("Status"));

        File.WriteAllText(winner.Cancel, "");
        Assert.Equal(7, await winner.ExitCodeAsync());
    }

    [Fact]
    public async Task KilledSupervisor_LeavesNoStaleLock()
    {
        using var rig = new Rig(_binaries);
        var interrupted = rig.StartSupervisor();
        await Until(() => File.Exists(interrupted.Ready));

        interrupted.Process.Kill();
        await interrupted.ExitCodeAsync();

        var next = rig.StartSupervisor();
        await Until(() => File.Exists(next.Ready) || next.Process.HasExited);
        Assert.False(next.Process.HasExited);
        Assert.False(File.Exists(interrupted.Ready));
        File.WriteAllText(next.Cancel, "");
        Assert.Equal(7, await next.ExitCodeAsync());
    }

    [Fact]
    public async Task CancelledSupervisor_NeverInstalls_EvenWhenTheLauncherClosesLater()
    {
        using var rig = new Rig(_binaries);
        var supervisor = rig.StartSupervisor();
        await Until(() => File.Exists(supervisor.Ready));

        File.WriteAllText(supervisor.Cancel, "");
        Assert.Equal(7, await supervisor.ExitCodeAsync());
        rig.CloseLauncher();

        Assert.False(File.Exists(rig.SetupMarker));
        Assert.Equal("Cancelled", rig.Result("Status"));
        Assert.False(File.Exists(rig.BlockPath));
        Assert.False(File.Exists(supervisor.Ready));
    }

    [Fact]
    public async Task LauncherDisappearing_IsNotAuthorization()
    {
        using var rig = new Rig(_binaries);
        var supervisor = rig.StartSupervisor();
        await Until(() => File.Exists(supervisor.Ready));

        rig.CloseLauncher();

        Assert.Equal(7, await supervisor.ExitCodeAsync());
        Assert.False(File.Exists(rig.SetupMarker));
        Assert.Equal("Cancelled", rig.Result("Status"));
    }

    [Theory]
    [InlineData(true, -60)]
    [InlineData(false, 600)]
    public async Task ExpiredOrForeignAuthorization_IsRejected(bool sameAttempt, int lifetimeSeconds)
    {
        using var rig = new Rig(_binaries);
        var supervisor = rig.StartSupervisor();
        await Until(() => File.Exists(supervisor.Ready));

        supervisor.Authorize(sameAttempt ? supervisor.Id : Guid.NewGuid().ToString("N"), lifetimeSeconds);
        rig.CloseLauncher();

        Assert.Equal(7, await supervisor.ExitCodeAsync());
        Assert.False(File.Exists(rig.SetupMarker));
    }

    [Fact]
    public async Task AuthorizedInstall_RunsSetupOnce_RecordsSuccess_AndRelaunches()
    {
        using var rig = new Rig(_binaries);
        InstallResultStore.WriteBlock(rig.BlockPath, "2.1.0", "InstallerFailed");
        var supervisor = rig.StartSupervisor();
        await Until(() => File.Exists(supervisor.Ready));

        // The verified installer is held open: it cannot be swapped while the supervisor waits.
        Assert.Throws<IOException>(() => File.WriteAllText(rig.Installer, "replaced"));

        supervisor.Authorize(supervisor.Id, 600);
        rig.CloseLauncher();

        Assert.Equal(0, await supervisor.ExitCodeAsync());
        Assert.Equal("/S", File.ReadAllText(rig.SetupMarker));
        Assert.Equal("Succeeded", rig.Result("Status"));
        Assert.Equal("2.1.0", rig.Result("ExpectedVersion"));
        Assert.False(File.Exists(rig.BlockPath));
        await Until(() => File.Exists(rig.RelaunchMarker));
        Assert.Empty(Directory.GetFiles(rig.Attempts));
    }

    [Theory]
    [InlineData(1, "2.1.0", 1, "InstallerFailed")]
    [InlineData(3010, "2.1.0", 3010, "RestartRequired")]
    [InlineData(0, "2.2.0", 4, "VersionMismatch")]
    public async Task FailedSetup_IsRecordedAndBlocksAutomaticRetry(int setupExit, string expectedVersion, int exit, string status)
    {
        using var rig = new Rig(_binaries, setupExit, expectedVersion);
        var supervisor = rig.StartSupervisor();
        await Until(() => File.Exists(supervisor.Ready));

        supervisor.Authorize(supervisor.Id, 600);
        rig.CloseLauncher();

        Assert.Equal(exit, await supervisor.ExitCodeAsync());
        Assert.Equal(status, rig.Result("Status"));
        Assert.Equal(expectedVersion, InstallResultStore.ReadBlockedVersion(rig.BlockPath));
    }

    [Fact]
    public async Task LauncherThatStaysOpen_TimesOutWithoutSetup()
    {
        using var rig = new Rig(_binaries);
        var supervisor = rig.StartSupervisor(closeTimeoutSeconds: 1);
        await Until(() => File.Exists(supervisor.Ready) || supervisor.Process.HasExited);

        Assert.Equal(2, await supervisor.ExitCodeAsync());
        Assert.Equal("CloseFailed", rig.Result("Status"));
        Assert.False(File.Exists(rig.SetupMarker));
    }

    [Fact]
    public async Task RunningNsisSetup_PreventsASecondSetup()
    {
        using var rig = new Rig(_binaries);
        var supervisor = rig.StartSupervisor();
        await Until(() => File.Exists(supervisor.Ready));

        using var setupMutex = new Mutex(false, UpdateFiles.SetupMutex);
        supervisor.Authorize(supervisor.Id, 600);
        rig.CloseLauncher();

        Assert.Equal(8, await supervisor.ExitCodeAsync());
        Assert.Equal("NeedsUser", rig.Result("Status"));
        Assert.False(File.Exists(rig.SetupMarker));
    }

    [Fact]
    public async Task MissingPrerequisites_StopBeforeSilentSetup()
    {
        using var rig = new Rig(_binaries);
        File.WriteAllText(Path.Combine(rig.Scripts, "Prerequisites.ps1"), "param([string]$Mode) exit 10");
        var supervisor = rig.StartSupervisor();
        await Until(() => File.Exists(supervisor.Ready));

        supervisor.Authorize(supervisor.Id, 600);
        rig.CloseLauncher();

        Assert.Equal(10, await supervisor.ExitCodeAsync());
        Assert.Equal("NeedsUser", rig.Result("Status"));
        Assert.False(File.Exists(rig.SetupMarker));
    }

    [Fact]
    public async Task Launcher_AuthorizesOnlyWhenItCloses_ThenSetupRuns()
    {
        using var rig = new Rig(_binaries);
        var host = new HostDouble(rig, Close.Accept);
        var installer = rig.Installer_(host);

        var prepared = await installer.PrepareAsync(rig.Release, rig.Installer, rig.Hash, true, () => true, CancellationToken.None);

        Assert.True(prepared.Started, prepared.Detail);
        await WaitForExit(installer.SupervisorProcess!);
        Assert.Equal(0, installer.SupervisorProcess!.ExitCode);
        Assert.Equal("Succeeded", rig.Result("Status"));
    }

    [Fact]
    public async Task SessionStartingAfterPreparation_CancelsTheSupervisor()
    {
        using var rig = new Rig(_binaries);
        var host = new HostDouble(rig, Close.StayOpen);
        var installer = rig.Installer_(host);
        var prepared = await installer.PrepareAsync(rig.Release, rig.Installer, rig.Hash, true, () => true, CancellationToken.None);
        Assert.True(prepared.Started, prepared.Detail);

        host.StartSession();

        Assert.Contains("cancelled", await prepared.Ended!.WaitAsync(Patience), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(7, installer.SupervisorProcess!.ExitCode);
        rig.CloseLauncher();
        Assert.False(File.Exists(rig.SetupMarker));
    }

    [Fact]
    public async Task SessionStartingBeforeTheCloseRequest_RefusesAuthorization()
    {
        using var rig = new Rig(_binaries);
        var host = new HostDouble(rig, Close.SessionStartsFirst);
        var installer = rig.Installer_(host);

        var prepared = await installer.PrepareAsync(rig.Release, rig.Installer, rig.Hash, true, () => true, CancellationToken.None);

        Assert.False(prepared.Started);
        Assert.Contains("session", prepared.Detail, StringComparison.OrdinalIgnoreCase);
        await WaitForExit(installer.SupervisorProcess!);
        rig.CloseLauncher();
        Assert.False(File.Exists(rig.SetupMarker));
    }

    [Fact]
    public async Task RefusedClose_CancelsTheSupervisor_AndALaterAttemptStillWorks()
    {
        using var rig = new Rig(_binaries);
        var host = new HostDouble(rig, Close.Refuse);
        var installer = rig.Installer_(host);

        var refused = await installer.PrepareAsync(rig.Release, rig.Installer, rig.Hash, true, () => true, CancellationToken.None);
        Assert.False(refused.Started);
        await WaitForExit(installer.SupervisorProcess!);
        Assert.Equal(7, installer.SupervisorProcess!.ExitCode);
        Assert.False(File.Exists(rig.SetupMarker));

        host.Behaviour = Close.Accept;
        var retried = await installer.PrepareAsync(rig.Release, rig.Installer, rig.Hash, true, () => true, CancellationToken.None);
        Assert.True(retried.Started, retried.Detail);
        await WaitForExit(installer.SupervisorProcess!);
        Assert.Equal("Succeeded", rig.Result("Status"));
    }

    [Fact]
    public async Task WithdrawnConsent_RefusesAuthorization()
    {
        using var rig = new Rig(_binaries);
        var host = new HostDouble(rig, Close.Accept);
        var installer = rig.Installer_(host);
        var consent = true;
        host.BeforeCommit = () => consent = false;

        var prepared = await installer.PrepareAsync(rig.Release, rig.Installer, rig.Hash, true, () => consent, CancellationToken.None);

        Assert.False(prepared.Started);
        await WaitForExit(installer.SupervisorProcess!);
        Assert.False(File.Exists(rig.SetupMarker));
    }

    [Fact]
    public async Task RestartedLauncher_RevokesTheEarlierAuthorization()
    {
        using var rig = new Rig(_binaries);
        var host = new HostDouble(rig, Close.StayOpen);
        var earlier = rig.Installer_(host);
        var prepared = await earlier.PrepareAsync(rig.Release, rig.Installer, rig.Hash, true, () => true, CancellationToken.None);
        Assert.True(prepared.Started, prepared.Detail);

        rig.Installer_(new HostDouble(rig, Close.Refuse)).Revoke();

        await WaitForExit(earlier.SupervisorProcess!);
        Assert.Equal(7, earlier.SupervisorProcess!.ExitCode);
        rig.CloseLauncher();
        Assert.False(File.Exists(rig.SetupMarker));
    }

    [Fact]
    public async Task RunningSupervisor_RefusesASecondOneWithoutClosingTheLauncher()
    {
        using var rig = new Rig(_binaries);
        var other = rig.StartSupervisor();
        await Until(() => File.Exists(other.Ready));
        var host = new HostDouble(rig, Close.Accept);

        var prepared = await rig.Installer_(host).PrepareAsync(rig.Release, rig.Installer, rig.Hash, true, () => true, CancellationToken.None);

        Assert.False(prepared.Started);
        Assert.Contains("already running", prepared.Detail, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, host.CloseRequests);
        Assert.Equal(other.Id, rig.Result("AttemptId"));
        File.WriteAllText(other.Cancel, "");
        await other.ExitCodeAsync();
    }

    [Fact]
    public async Task LauncherUpdateHost_ClosesOnlyOnTheWindowThreadAndOnlyWhenCommitted()
    {
        var session = new SessionDouble();
        Action? queued = null;
        var closed = 0;
        var host = new LauncherUpdateHost(session) { Dispatch = action => { queued = action; return true; }, Exit = () => closed++ };
        var committed = 0;

        var exit = host.RequestExitAsync(() => { committed++; return true; });
        Assert.False(exit.IsCompleted);
        Assert.Equal(0, committed);
        session.Set(SessionState.Starting);
        queued!();
        Assert.False(await exit);
        Assert.Equal((0, 0), (committed, closed));

        session.Set(SessionState.Idle);
        exit = host.RequestExitAsync(() => false);
        queued!();
        Assert.False(await exit);
        Assert.Equal(0, closed);

        exit = host.RequestExitAsync(() => true);
        queued!();
        Assert.True(await exit);
        Assert.Equal(1, closed);

        host.Exit = () => throw new InvalidOperationException("window refused");
        exit = host.RequestExitAsync(() => true);
        queued!();
        Assert.False(await exit);

        host.Dispatch = _ => false;
        Assert.False(await host.RequestExitAsync(() => true));
    }

    [Fact]
    public async Task ProcessKilledBetweenWriteAndReplace_LeavesThePreviousResult()
    {
        using var rig = new Rig(_binaries);
        var target = Path.Combine(rig.Work, "last-install.json");
        File.WriteAllText(target, "{\"Status\":\"Succeeded\"}");
        var script = Path.Combine(rig.Root, "interrupt.ps1");
        File.WriteAllText(script,
            $". '{Path.Combine(rig.Scripts, "Update-SupervisorLib.ps1")}'\n" +
            "Set-PSBreakpoint -Command Complete-MfdAtomicWrite -Action { Stop-Process -Id $PID -Force } | Out-Null\n" +
            $"Write-MfdAtomicText '{target}' '{{\"Status\":\"InstallerFailed\"}}'\n" +
            "exit 0\n");

        using var process = Process.Start(PowerShell($"-File \"{script}\""))!;
        await WaitForExit(process);

        Assert.NotEqual(0, process.ExitCode);
        Assert.Equal(InstallOutcomeKind.Succeeded, InstallResultStore.TryRead(target)!.Kind);
        Assert.Single(Directory.GetFiles(rig.Work, "last-install.json.*.tmp"));
    }

    private static ProcessStartInfo PowerShell(string arguments) => new()
    {
        FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe"),
        Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass " + arguments,
        UseShellExecute = false,
        CreateNoWindow = true,
    };

    private static async Task Until(Func<bool> condition)
    {
        var waited = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(waited.Elapsed < Patience, "Timed out waiting for the supervisor.");
            await Task.Delay(25);
        }
    }

    private static async Task WaitForExit(Process process) => await process.WaitForExitAsync().WaitAsync(Patience);

    private sealed class Supervisor(Process process, string id, string attempts)
    {
        public Process Process => process;
        public string Id => id;
        public string Ready => Path.Combine(attempts, id + ".ready");
        public string Cancel => Path.Combine(attempts, id + ".cancel");

        public void Authorize(string attemptId, int lifetimeSeconds) =>
            AtomicFile.WriteAllText(Path.Combine(attempts, id + ".authorize"), JsonSerializer.Serialize(new
            {
                AttemptId = attemptId,
                ExpiresUtc = DateTimeOffset.UtcNow.AddSeconds(lifetimeSeconds).ToString("o"),
            }));

        public async Task<int> ExitCodeAsync()
        {
            await WaitForExit(process);
            return process.ExitCode;
        }
    }

    private sealed class Rig : IDisposable
    {
        private readonly List<Process> _processes = [];
        private readonly string _expectedVersion;

        public Rig(FakeBinaries binaries, int setupExit = 0, string expectedVersion = "2.1.0")
        {
            _expectedVersion = expectedVersion;
            Root = Directory.CreateTempSubdirectory("mfd-supervisor-").FullName;
            Scripts = Directory.CreateDirectory(Path.Combine(Root, "scripts")).FullName;
            Work = Directory.CreateDirectory(Path.Combine(Root, "work")).FullName;
            Attempts = Directory.CreateDirectory(Path.Combine(Work, UpdateFiles.AttemptsFolder)).FullName;
            InstallRoot = Path.Combine(Root, "installed");
            var repository = FindRepoRoot();
            foreach (var name in new[] { "Update-Supervisor.ps1", "Update-SupervisorLib.ps1" })
                File.Copy(Path.Combine(repository, "tools", "Installer", name), Path.Combine(Scripts, name));

            Installer = Path.Combine(Root, "MFDConnect-2.1.0-x64-Setup.exe");
            File.Copy(binaries.Setup, Installer);
            SetupMarker = Path.Combine(Root, "setup-ran.txt");
            File.WriteAllLines(Installer + ".cfg", [setupExit.ToString(), InstallRoot, binaries.Launcher, SetupMarker]);
            Hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(Installer)));
            Launcher = StartSleeper();
        }

        public string Root { get; }
        public string Scripts { get; }
        public string Work { get; }
        public string Attempts { get; }
        public string InstallRoot { get; }
        public string Installer { get; }
        public string Hash { get; }
        public string SetupMarker { get; }
        public string RelaunchMarker => Path.Combine(InstallRoot, "relaunched.txt");
        public string BlockPath => Path.Combine(Work, InstallResultStore.AutoBlockFileName);
        public Process Launcher { get; private set; }

        public OfficialRelease Release => new(
            "v2.1.0", new Version(2, 1, 0, 0), _expectedVersion, DateTimeOffset.UtcNow, "notes", UpdateEndpoints.ReleasesPage,
            new ReleaseAsset("MFDConnect-2.1.0-x64-Setup.exe", new FileInfo(Installer).Length,
                new Uri(UpdateEndpoints.OfficialAssetUrl("v2.1.0", "MFDConnect-2.1.0-x64-Setup.exe")), null),
            new ReleaseAsset("SHA256SUMS.txt", 0, new Uri(UpdateEndpoints.OfficialAssetUrl("v2.1.0", "SHA256SUMS.txt")), null));

        public NsisInstallSupervisor Installer_(IUpdateHost host) => new(
            new Sha256Verifier(), host, Path.Combine(Scripts, "Update-Supervisor.ps1"), Work, InstallRoot, Patience);

        public Process StartSleeper()
        {
            var process = Process.Start(new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, "ping.exe"),
                Arguments = "-n 600 127.0.0.1",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
            })!;
            _processes.Add(process);
            return Launcher = process;
        }

        public void CloseLauncher()
        {
            if (!Launcher.HasExited) Launcher.Kill();
            Launcher.WaitForExit();
        }

        public Supervisor StartSupervisor(int closeTimeoutSeconds = 180)
        {
            var id = Guid.NewGuid().ToString("N");
            var process = Process.Start(PowerShell(
                $"-File \"{Path.Combine(Scripts, "Update-Supervisor.ps1")}\" -LauncherPid {Launcher.Id} " +
                $"-Installer \"{Installer}\" -ExpectedSha256 {Hash} -ExpectedVersion {_expectedVersion} " +
                $"-LauncherPath \"{Path.Combine(Root, "none.exe")}\" -ResultPath \"{Path.Combine(Work, InstallResultStore.ResultFileName)}\" " +
                $"-AttemptId {id} -InstallRoot \"{InstallRoot}\" -CloseTimeoutSeconds {closeTimeoutSeconds} -Silent"))!;
            _processes.Add(process);
            return new Supervisor(process, id, Attempts);
        }

        public string Result(string property)
        {
            using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(Work, InstallResultStore.ResultFileName)));
            return document.RootElement.GetProperty(property).ToString();
        }

        public void Dispose()
        {
            foreach (var process in _processes)
            {
                try
                {
                    if (!process.HasExited) process.Kill(entireProcessTree: true);
                    process.WaitForExit(10000);
                }
                catch (InvalidOperationException) { }
                process.Dispose();
            }

            for (var attempt = 0; attempt < 20; attempt++)
            {
                try
                {
                    Directory.Delete(Root, true);
                    return;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Thread.Sleep(250);
                }
            }
        }
    }

    private enum Close
    {
        Accept,
        Refuse,
        StayOpen,
        SessionStartsFirst,
    }

    private sealed class HostDouble : IUpdateHost
    {
        private readonly Rig _rig;

        public HostDouble(Rig rig, Close behaviour)
        {
            _rig = rig;
            Behaviour = behaviour;
        }

        public Close Behaviour { get; set; }
        public Action? BeforeCommit { get; set; }
        public int CloseRequests { get; private set; }
        public event EventHandler? SessionChanged;
        public bool SessionActive { get; private set; }
        public int LauncherInstanceCount => 1;
        public int LauncherProcessId => _rig.Launcher.HasExited ? _rig.StartSleeper().Id : _rig.Launcher.Id;
        public string LauncherPath => Path.Combine(_rig.Root, "none.exe");

        public void StartSession()
        {
            SessionActive = true;
            SessionChanged?.Invoke(this, EventArgs.Empty);
        }

        public Task<bool> RequestExitAsync(Func<bool> commit)
        {
            CloseRequests++;
            BeforeCommit?.Invoke();
            if (Behaviour == Close.Refuse) return Task.FromResult(false);
            if (Behaviour == Close.SessionStartsFirst) SessionActive = true;
            if (!commit()) return Task.FromResult(false);
            if (Behaviour == Close.Accept) _rig.CloseLauncher();
            return Task.FromResult(true);
        }
    }

    private sealed class SessionDouble : ILauncherSessionOrchestrator
    {
        public SessionState State { get; private set; } = SessionState.Idle;
        public string StatusLabel => State.ToString();
        public SessionSnapshot? CurrentSession => null;
        public SessionStartResult? LastStartResult => null;
        public SessionStopResult? LastStopResult => null;
        public bool CanStart => true;
        public bool CanStop => false;
        public event EventHandler? StateChanged;

        public void Set(SessionState state)
        {
            State = state;
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public Task<SessionStartResult> StartAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<SessionStopResult> StopAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    /// <summary>A silent setup stand-in and an "installed Launcher" carrying product version 2.1.0.</summary>
    public sealed class FakeBinaries : IDisposable
    {
        private readonly string _root = Directory.CreateTempSubdirectory("mfd-fake-bin-").FullName;

        public FakeBinaries()
        {
            Setup = Compile("setup", """
                using System.IO;
                class Program {
                  static int Main(string[] args) {
                    var cfg = File.ReadAllLines(System.Reflection.Assembly.GetExecutingAssembly().Location + ".cfg");
                    File.WriteAllText(cfg[3], string.Join(" ", args));
                    Directory.CreateDirectory(cfg[1]);
                    File.Copy(cfg[2], Path.Combine(cfg[1], "MFDConnect.Launcher.exe"), true);
                    return int.Parse(cfg[0]);
                  }
                }
                """);
            Launcher = Compile("launcher", """
                using System.IO;
                [assembly: System.Reflection.AssemblyInformationalVersion("2.1.0")]
                class Program {
                  static void Main() {
                    var folder = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
                    File.WriteAllText(Path.Combine(folder, "relaunched.txt"), "yes");
                  }
                }
                """);
        }

        public string Setup { get; }
        public string Launcher { get; }

        private string Compile(string name, string source)
        {
            var compiler = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                "Microsoft.NET", "Framework64", "v4.0.30319", "csc.exe");
            var code = Path.Combine(_root, name + ".cs");
            var output = Path.Combine(_root, name + ".exe");
            File.WriteAllText(code, source);
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = compiler,
                Arguments = $"/nologo /target:winexe /platform:x64 /out:\"{output}\" \"{code}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
            })!;
            var log = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, log);
            return output;
        }

        public void Dispose()
        {
            try { Directory.Delete(_root, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "MFDConnect.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException();
    }
}
