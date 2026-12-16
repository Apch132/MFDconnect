using Bench;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;

internal static class Comparison
{
    private sealed record Result(int Exit, Dictionary<string, double> Rates);
    private sealed record Stage(string Scenario, int Seconds, int Warmup, int Repeats);

    private static Stage[] Plan(string mode) => mode switch
    {
        "decision" => [new("all", 10, 2, 1), new("catalogue", 20, 3, 2)],
        "quick" => [new("altitude", 10, 2, 1), new("trio", 10, 2, 1)],
        "core" => Core.Select(s => new Stage(s, 60, 10, 3)).ToArray(),
        "families" => Families.Select(s => new Stage(s, 60, 10, 3)).ToArray(),
        "full" => Core[..^1].Concat(Families).Append("all").Select(s => new Stage(s, 60, 10, 3)).ToArray(),
        _ => []
    };
    private static readonly string[] Core = ["altitude", "rt", "fast", "env", "trio", "all"];
    private static readonly string[] Families = Block.All.Skip(4).Select(b => b.Name).ToArray();

    private static string? Sdk()
    {
        var configured = Environment.GetEnvironmentVariable("MFD_MANAGED_DLL");
        if (!string.IsNullOrWhiteSpace(configured)) return Path.GetFullPath(configured);
        foreach (var root in new[] { Environment.GetEnvironmentVariable("MSFS2024_SDK"), @"C:\MSFS 2024 SDK", @"C:\MSFS2024 SDK" })
        {
            if (string.IsNullOrWhiteSpace(root)) continue;
            var lib = Path.Combine(root, "SimConnect SDK", "lib");
            if (!Directory.Exists(lib)) continue;
            var found = Directory.GetFiles(lib, "Microsoft.FlightSimulator.SimConnect.dll", SearchOption.AllDirectories);
            if (found.Length == 1) return found[0];
        }
        return null;
    }

    private static string RateVerdict(double before, double after, double rate, bool slow)
    {
        if (!double.IsFinite(before) || !double.IsFinite(after) || Math.Min(before, after) < (slow ? .9 : 30)
            || Math.Max(before, after) > 1.10 * Math.Min(before, after)) return "INCOMPARABLE";
        return double.IsFinite(rate) && rate >= .95 * ((before + after) / 2) ? "PASS" : "FAIL";
    }

    internal static void Verify()
    {
        var plan = Plan("decision");
        if (plan.Sum(s => 4 * (s.Seconds + s.Warmup) * s.Repeats) != 232
            || plan.Sum(s => 2 * s.Repeats * Block.Select(s.Scenario).Length) != 112
            || plan[^1].Repeats != 2 || Plan("invalid").Length != 0)
            throw new InvalidDataException("Short series duration or coverage changed.");
        if (RateVerdict(70, 70, 66.5, false) != "PASS" || RateVerdict(70, 70, 66.49, false) != "FAIL"
            || RateVerdict(70, 55, 70, false) != "INCOMPARABLE" || RateVerdict(0, 0, 0, true) != "INCOMPARABLE"
            || RateVerdict(1, 1, 1, true) != "PASS" || RateVerdict(30, 30, double.NaN, false) != "FAIL")
            throw new InvalidDataException("Invalid relative rate verdict.");
    }

    public static async Task<int> Execute(string[] args)
    {
        if (args.Length != 3 || Plan(args[1]).Length == 0 ||
            string.IsNullOrWhiteSpace(args[2]))
        {
            Console.Error.WriteLine("compare decision|quick|core|families|full \"MSFS build / SDK / aircraft / location / weather / view / FPS\"");
            return 2;
        }
        if (!OperatingSystem.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.X64)
        {
            Console.Error.WriteLine("Windows x64 and a running MSFS 2024 flight are required.");
            return 2;
        }
        var quick = args[1] == "quick";
        var decision = args[1] == "decision";
        var timer = Stopwatch.StartNew();
        var sdk = Sdk();
        if (!File.Exists(sdk))
        {
            Console.Error.WriteLine("Set MFD_MANAGED_DLL to the full path of the official x64 Microsoft.FlightSimulator.SimConnect.dll.");
            return 2;
        }
        var native = Environment.GetEnvironmentVariable("MFD_NATIVE_DLL") ??
            Path.Combine(Path.GetDirectoryName(sdk)!, "..", "SimConnect.dll");
        native = Path.GetFullPath(native);
        if (!File.Exists(native))
        {
            Console.Error.WriteLine("Set MFD_NATIVE_DLL to the full path of SimConnect.dll from the same x64 SDK.");
            return 2;
        }
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MFDConnect", "Comparisons", $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        Console.WriteLine(root);
        var plan = Plan(args[1]);
        var assembly = Assembly.GetExecutingAssembly();
        File.WriteAllText(Path.Combine(root, "context.json"), JsonSerializer.Serialize(new
        {
            StartedUtc = DateTimeOffset.UtcNow, Mode = args[1], Conditions = args[2], Sdk = sdk, Native = native,
            Runtime = RuntimeInformation.FrameworkDescription, System = RuntimeInformation.OSDescription,
            Build = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
            AssemblySha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(assembly.Location))),
            plan, scenarios = plan.Select(s => s.Scenario), seconds = decision ? (int?)null : plan[0].Seconds,
            warmup = decision ? (int?)null : plan[0].Warmup, repeats = decision ? (int?)null : plan[0].Repeats, compactTrace = decision
        }));
        using var report = new StreamWriter(Path.Combine(root, "comparison.csv")) { AutoFlush = true };
        report.WriteLine("trial,scenario,group,transport,before_hz,after_hz,observed_hz,exit,verdict");
        using var streams = new StreamWriter(Path.Combine(root, "streams.csv")) { AutoFlush = true };
        streams.WriteLine("run,exit,transport,group,seconds,count,hz,first_ms,gap_p50_ms,gap_p95_ms,gap_p99_ms,max_gap_ms,tail_ms,errors,lost,pass,stream_timing_ok");
        int step = 0;
        async Task<Result> Child(string transport, string scenario, int duration, int heat)
        {
            var remaining = TimeSpan.FromMinutes(5) - timer.Elapsed;
            if (decision && remaining < TimeSpan.FromSeconds(duration + heat))
            {
                Console.Error.WriteLine("Insufficient time left for a complete measurement.");
                return new(124, new());
            }
            var tag = $"{++step:D3}-{transport}-{scenario}";
            var dir = Directory.CreateDirectory(Path.Combine(root, tag)).FullName;
            Console.WriteLine($"{DateTime.Now:T} {tag}");
            var start = new ProcessStartInfo("dotnet")
            {
                RedirectStandardOutput = true, RedirectStandardError = true,
                UseShellExecute = false, WorkingDirectory = dir
            };
            start.Environment["MFD_MANAGED_DLL"] = sdk;
            start.Environment["MFD_NATIVE_DLL"] = native;
            start.Environment["MFD_BENCH_COMPACT"] = decision ? "1" : "0";
            foreach (var arg in new[] { assembly.Location, "probe", transport, scenario, duration.ToString(), heat.ToString() })
                start.ArgumentList.Add(arg);
            using var child = Process.Start(start)!;
            var stdout = child.StandardOutput.ReadToEndAsync();
            var stderr = child.StandardError.ReadToEndAsync();
            var timeout = TimeSpan.FromSeconds(duration + heat + (decision ? 12 : 35));
            using var limit = new CancellationTokenSource(decision && remaining < timeout ? remaining : timeout);
            try { await child.WaitForExitAsync(limit.Token); }
            catch (OperationCanceledException)
            {
                if (!child.HasExited) child.Kill(entireProcessTree: true);
                await child.WaitForExitAsync();
            }
            var output = await stdout;
            File.WriteAllText(Path.Combine(dir, "rates.csv"), output);
            File.WriteAllText(Path.Combine(dir, "diagnostics.txt"), await stderr);
            int exit = limit.IsCancellationRequested ? 124 : child.ExitCode;
            File.WriteAllText(Path.Combine(dir, "exit.txt"), exit.ToString());
            var rates = new Dictionary<string, double>();
            foreach (var line in output.Split('\n'))
            {
                var fields = line.Trim().Split(',');
                if (fields.Length == 15 && fields[0] == transport &&
                    double.TryParse(fields[4], CultureInfo.InvariantCulture, out double rate))
                {
                    rates[fields[1]] = rate;
                    streams.WriteLine($"{tag},{exit},{line.Trim()}");
                }
            }
            return new(exit, rates);
        }

        // Negative control is independent of candidate scoring.
        bool? reproduced = null;
        if (!decision)
        {
            var historical = await Child("wrapper", "internal", 5, 0);
            reproduced = historical.Exit == 1 &&
                File.ReadAllText(Path.Combine(root, "001-wrapper-internal", "diagnostics.txt")).Contains("OffsetBytes");
            Console.WriteLine($"Historical OffsetBytes reproduced: {reproduced}");
        }
        bool failed = false, incomplete = reproduced == false;
        foreach (var (scenario, seconds, warmup, repeats) in plan)
        for (int trial = 1; trial <= repeats; trial++)
        {
            var before = await Child("native", scenario, seconds, warmup);
            var results = new Dictionary<string, Result>();
            if (scenario == "altitude") results["scalar"] = await Child("scalar", scenario, seconds, warmup);
            foreach (var mode in trial % 2 == 1 ? new[] { "wrapper", "managed" } : new[] { "managed", "wrapper" })
                results[mode] = await Child(mode, scenario, seconds, warmup);
            var after = await Child("native", scenario, seconds, warmup);
            foreach (var b in Block.Select(scenario))
            foreach (var (transport, result) in results)
            {
                double a = before.Rates.GetValueOrDefault(b.Name), z = after.Rates.GetValueOrDefault(b.Name);
                double rate = result.Rates.GetValueOrDefault(b.Name);
                var verdict = RateVerdict(a, z, rate, b.Slow);
                if (before.Exit != 0 || after.Exit != 0 || result.Exit is 2 or 124) verdict = "INCOMPARABLE";
                else if (result.Exit != 0 && verdict != "INCOMPARABLE") verdict = "FAIL";
                failed |= verdict == "FAIL";
                incomplete |= verdict == "INCOMPARABLE";
                report.WriteLine($"{trial},{scenario},{b.Name},{transport},{a},{z},{rate},{result.Exit},{verdict}");
            }
        }
        report.Flush();
        var status = incomplete ? "INCOMPLETE" : failed ? "FAIL" : quick ? "SMOKE_ONLY" : "REVIEW_REQUIRED";
        File.WriteAllText(Path.Combine(root, "status.txt"), $"{status}\nOffsetBytes={reproduced?.ToString() ?? "NOT_RETESTED"}\n");
        streams.Dispose();
        report.Dispose();
        System.IO.Compression.ZipFile.CreateFromDirectory(root, root + ".zip");
        Console.WriteLine($"{status} {root}.zip");
        return incomplete ? 2 : failed ? 1 : 0;
    }
}
