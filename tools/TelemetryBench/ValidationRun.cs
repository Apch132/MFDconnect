using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

internal static class ValidationRun
{
    // One isolated process per measure. No environment changes in the calling shell.
    internal static async Task<int> Execute(string[] args)
    {
        bool smoke = args is ["validate", "smoke"];
        bool quick = args is ["validate", "short"];
        int seconds = args.ElementAtOrDefault(1) switch
        {
            "short" => 60, "30m" => 1800, "2h" => 7200, "8h" => 28800, "smoke" => 6, _ => 0
        };
        if (seconds == 0 || !smoke && !quick && args is not ["validate", "30m" or "2h" or "8h", "1" or "3"])
        {
            Console.Error.WriteLine("validate short | validate 30m|2h|8h 1|3 | validate smoke");
            return 2;
        }
        if (!smoke && (!OperatingSystem.IsWindows() || !Environment.Is64BitProcess))
        {
            Console.Error.WriteLine("Windows x64 and a running MSFS flight are required.");
            return 2;
        }
        string? profile = smoke ? null : Environment.GetEnvironmentVariable("MFD_REQUIRED");
        string? reference = Environment.GetEnvironmentVariable("MFD_REFERENCE_HZ");
        if (profile != null && !File.Exists(profile)) throw new FileNotFoundException("Missing profile", profile);
        if (!smoke && !quick && (profile == null || !double.TryParse(reference, CultureInfo.InvariantCulture,
            out double hz) || !double.IsFinite(hz) || hz < 30))
        {
            Console.Error.WriteLine("Set MFD_REQUIRED and a comparable MFD_REFERENCE_HZ before endurance.");
            return 2;
        }
        string parent = smoke ? Path.GetTempPath() :
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "MFDConnect-Tests");
        string root = Directory.CreateDirectory(Path.Combine(parent,
            $"P0-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}")).FullName;
        Console.WriteLine(root);
        if (profile != null)
        {
            File.Copy(profile, Path.Combine(root, "required.txt"));
            profile = Path.Combine(root, "required.txt");
        }
        var assembly = Assembly.GetExecutingAssembly();
        File.WriteAllText(Path.Combine(root, "conditions.json"), JsonSerializer.Serialize(new
        {
            Start = DateTimeOffset.Now, Stage = args[1], Runtime = Environment.Version.ToString(),
            OS = Environment.OSVersion.VersionString,
            Build = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
            BenchSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(assembly.Location))),
            Aircraft = Environment.GetEnvironmentVariable("MFD_AIRCRAFT"),
            Flight = Environment.GetEnvironmentVariable("MFD_CONDITIONS"),
            ReferenceHz = reference, ProfileSupplied = profile != null
        }));
        (string Mode, int Count)[] runs = smoke ? [("slow", 3), ("silence", 3)]
            : quick ? [("live", 1), ("live", 3)] : [("live", int.Parse(args[2]))];
        bool failed = false;
        double? baseline = null;
        foreach (var (mode, count) in runs)
        {
            var dir = Directory.CreateDirectory(Path.Combine(root, $"{mode}-{count}")).FullName;
            Console.WriteLine($"{mode} {seconds}s x{count}");
            var start = new ProcessStartInfo("dotnet")
            {
                UseShellExecute = false, WorkingDirectory = dir,
                RedirectStandardOutput = true, RedirectStandardError = true,
                ArgumentList = { assembly.Location, mode, seconds.ToString(), count.ToString() }
            };
            start.Environment["MFD_VALIDATION_CHILD"] = "1";
            if (profile != null) start.Environment["MFD_REQUIRED"] = profile;
            if (smoke) start.Environment["MFD_SMOKE_TRACE"] = "1";
            using var child = Process.Start(start) ?? throw new IOException("Cannot start TelemetryBench");
            using (var csv = File.Create(Path.Combine(dir,"console.csv")))
            using (var errors = File.Create(Path.Combine(dir,"stderr.txt")))
                await Task.WhenAll(child.StandardOutput.BaseStream.CopyToAsync(csv),
                    child.StandardError.BaseStream.CopyToAsync(errors), child.WaitForExitAsync());
            File.WriteAllText(Path.Combine(dir,"exit.txt"), child.ExitCode.ToString());
            failed |= child.ExitCode != 0;
            Console.WriteLine($"exit={child.ExitCode}");
            var file = Path.Combine(dir, "distribution.json");
            if (smoke)
            {
                string gzip = Directory.GetFiles(dir, "*.jsonl.gz").Single();
                using var input = new System.IO.Compression.GZipStream(File.OpenRead(gzip),
                    System.IO.Compression.CompressionMode.Decompress);
                using var lines = new StreamReader(input);
                int seen = 0;
                while (await lines.ReadLineAsync() is { } line)
                {
                    using var entry = JsonDocument.Parse(line);
                    if (entry.RootElement.GetProperty("Kind").GetString() == "motion") seen++;
                }
                failed |= seen == 0;
            }
            if (!File.Exists(file)) { failed = true; continue; }
            var rates = JsonSerializer.Deserialize<double[]>(File.ReadAllText(file))!;
            if (count == 1) baseline = rates.Single();
            if (quick && count == 3 && (baseline is not > 0 || rates.Any(r => r < .95 * baseline.Value)))
            {
                File.WriteAllText(Path.Combine(root, "delivery-failure.txt"), "Below 95% of single-consumer throughput");
                failed = true;
            }
        }
        File.WriteAllText(Path.Combine(root, "result.txt"), failed ? "FAIL OR INCOMPLETE" : "AUTOMATED CHECKS PASS");
        Console.WriteLine(failed ? "FAIL OR INCOMPLETE" : "AUTOMATED CHECKS PASS");
        return failed ? 1 : 0;
    }
}
