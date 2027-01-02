using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Unsga3.Algorithm;
using Unsga3.Core;
using Unsga3.Tools.NdsBench;

return args.Length == 0 ? Usage() : args[0] switch
{
    "goldens" => RunGoldens(args.AsSpan(1)),
    "bench" => RunBench(args.AsSpan(1)),
    "tier-probe" => RunTierProbe(args.AsSpan(1)),
    "verify" => RunVerify(args.AsSpan(1)),
    _ => Usage(),
};

static int Usage()
{
    Console.Error.WriteLine(
        """
        NdsBench — C# NonDominatedSort.Sort goldens and timings.

        U-NSGA-III is Seada & Deb's published method. Non-dominated sorting is
        Deb's NSGA-II fast NDS. This tool measures the Unsga3 C# implementation.

          goldens --cases DIR --out DIR --manifest FILE --zip FILE --unsga3-sha SHA --blood-sha SHA
          bench   --bench-dir DIR --out-json FILE --out-md FILE --out-kit FILE --unsga3-sha SHA --blood-sha SHA [--warmup 50] [--iters N]
          tier-probe [--warmup 50]
          verify  --cases DIR --goldens DIR
        """);
    return 1;
}

static int RunGoldens(ReadOnlySpan<string> args)
{
    string? casesDir = null, outDir = null, manifestPath = null, zipPath = null;
    string? unsga3Sha = null, bloodSha = null;
    for (int i = 0; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--cases": casesDir = args[++i]; break;
            case "--out": outDir = args[++i]; break;
            case "--manifest": manifestPath = args[++i]; break;
            case "--zip": zipPath = args[++i]; break;
            case "--unsga3-sha": unsga3Sha = args[++i]; break;
            case "--blood-sha": bloodSha = args[++i]; break;
            default:
                Console.Error.WriteLine($"Unknown argument: {args[i]}");
                return 1;
        }
    }

    if (casesDir is null || outDir is null || manifestPath is null || zipPath is null
        || unsga3Sha is null || bloodSha is null)
    {
        Console.Error.WriteLine("goldens requires --cases --out --manifest --zip --unsga3-sha --blood-sha");
        return 1;
    }

    ProvenanceResult unsga3 = Provenance.CheckUnsga3Sha(unsga3Sha);
    if (!unsga3.Ok)
    {
        Console.Error.WriteLine(unsga3.Detail);
        return 1;
    }

    ProvenanceResult blood = Provenance.CheckBloodCases(bloodSha, casesDir);
    if (!blood.Ok)
    {
        Console.Error.WriteLine(blood.Detail);
        return 1;
    }

    Directory.CreateDirectory(outDir);
    string[] files = Directory.GetFiles(casesDir, "*.nds");
    Array.Sort(files, StringComparer.Ordinal);
    if (files.Length != 148)
    {
        Console.Error.WriteLine($"Expected 148 fixture files, found {files.Length}.");
        return 1;
    }

    var hashes = new SortedDictionary<string, string>(StringComparer.Ordinal);
    foreach (string fixturePath in files)
    {
        NdsFixture fixture = NdsFixture.Load(fixturePath);
        var population = fixture.BuildPopulation();
        List<List<int>> fronts = NonDominatedSort.Sort(population);
        string jsonName = fixture.Stem + ".json";
        string jsonPath = Path.Combine(outDir, jsonName);
        WriteFrontsJson(jsonPath, fronts);
        hashes[jsonName] = FixtureManifest.Sha256File(jsonPath);
        Console.WriteLine($"{fixture.Stem}: n={fixture.N} m={fixture.M} fronts={fronts.Count}");
    }

    string[] written = Directory.GetFiles(outDir, "*.json");
    if (written.Length != 148)
    {
        Console.Error.WriteLine($"Expected 148 golden JSON files, found {written.Length}.");
        return 1;
    }

    foreach (string jsonPath in written)
        GoldenVerifier.ParseFrontsJson(jsonPath);

    if (File.Exists(zipPath))
        File.Delete(zipPath);
    using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
    {
        foreach (string jsonPath in written.OrderBy(p => p, StringComparer.Ordinal))
            zip.CreateEntryFromFile(jsonPath, Path.GetFileName(jsonPath), CompressionLevel.SmallestSize);
    }

    var manifest = new Dictionary<string, object?>
    {
        ["unsga3_sha"] = unsga3.VerifiedValue,
        ["unsga3_sha_status"] = unsga3.Status,
        ["unsga3_sha_detail"] = unsga3.Detail,
        ["blood_fixtures_sha"] = blood.VerifiedValue,
        ["blood_fixtures_sha_status"] = blood.Status,
        ["blood_fixtures_sha_detail"] = blood.Detail,
        ["blood_cases_manifest_sha256"] = FixtureManifest.HashDirectory(casesDir),
        ["golden_count"] = 148,
        ["sha256"] = hashes,
    };
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(manifestPath))!);
    File.WriteAllText(
        manifestPath,
        JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }) + "\n");

    Console.WriteLine($"unsga3 SHA: {unsga3.Status} ({unsga3.Detail})");
    Console.WriteLine($"blood fixtures: {blood.Status} ({blood.Detail})");
    Console.WriteLine($"wrote {written.Length} goldens, zip={PublicName.Of(zipPath)}, manifest={PublicName.Of(manifestPath)}");
    return 0;
}

static int RunVerify(ReadOnlySpan<string> args)
{
    string? casesDir = null, goldensDir = null;
    for (int i = 0; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--cases": casesDir = args[++i]; break;
            case "--goldens": goldensDir = args[++i]; break;
            default:
                Console.Error.WriteLine($"Unknown argument: {args[i]}");
                return 1;
        }
    }

    if (casesDir is null || goldensDir is null)
    {
        Console.Error.WriteLine("verify requires --cases --goldens");
        return 1;
    }

    return GoldenVerifier.VerifyDirectory(casesDir, goldensDir, requiredCount: 148, Console.Error, Console.Out);
}

static int RunTierProbe(ReadOnlySpan<string> args)
{
    string? refuse = BuildInfo.RefuseBenchUnlessOptimizedRelease();
    if (refuse is not null)
    {
        Console.Error.WriteLine(refuse);
        return 1;
    }

    int warmup = TierWarmup.MinCalls;
    for (int i = 0; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--warmup": warmup = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
            default:
                Console.Error.WriteLine($"Unknown argument: {args[i]}");
                return 1;
        }
    }

    using var listener = new JitTierListener();
    var population = SyntheticPopulation();
    WarmupResult warmed = TierWarmup.Warm(listener, population, warmup);
    Console.WriteLine($"warmup_calls={warmed.Calls} warmup_ms={JitConfig.FormatMilliseconds(warmed.Milliseconds)}");
    Console.WriteLine($"tier_status={warmed.Tier.Status}");
    Console.WriteLine(warmed.Tier.Detail);
    string? tierRefuse = TierWarmup.RefuseUnlessSteadyTier1(warmed.Tier);
    if (tierRefuse is not null)
    {
        Console.Error.WriteLine(tierRefuse);
        return 1;
    }

    return 0;
}

static int RunBench(ReadOnlySpan<string> args)
{
    using var listener = new JitTierListener();

    string? refuse = BuildInfo.RefuseBenchUnlessOptimizedRelease();
    if (refuse is not null)
    {
        Console.Error.WriteLine(refuse);
        return 1;
    }

    string? benchDir = null, outJson = null, outMd = null, outKit = null;
    string? bloodSha = null, unsga3Sha = null;
    int warmup = TierWarmup.MinCalls;
    int? itersOverride = null;
    for (int i = 0; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--bench-dir": benchDir = args[++i]; break;
            case "--out-json": outJson = args[++i]; break;
            case "--out-md": outMd = args[++i]; break;
            case "--out-kit": outKit = args[++i]; break;
            case "--blood-sha": bloodSha = args[++i]; break;
            case "--unsga3-sha": unsga3Sha = args[++i]; break;
            case "--warmup": warmup = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
            case "--iters": itersOverride = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
            default:
                Console.Error.WriteLine($"Unknown argument: {args[i]}");
                return 1;
        }
    }

    if (benchDir is null || outJson is null || outMd is null || outKit is null
        || bloodSha is null || unsga3Sha is null)
    {
        Console.Error.WriteLine("bench requires --bench-dir --out-json --out-md --out-kit --unsga3-sha --blood-sha");
        return 1;
    }

    if (warmup < TierWarmup.MinCalls)
    {
        Console.Error.WriteLine($"--warmup must be at least {TierWarmup.MinCalls}");
        return 1;
    }

    if (itersOverride is < 12)
    {
        Console.Error.WriteLine("--iters must be at least 12");
        return 1;
    }

    ProvenanceResult unsga3 = Provenance.CheckUnsga3Sha(unsga3Sha);
    if (!unsga3.Ok)
    {
        Console.Error.WriteLine(unsga3.Detail);
        return 1;
    }

    ProvenanceResult blood = Provenance.CheckBloodBench(bloodSha, benchDir);
    if (!blood.Ok)
    {
        Console.Error.WriteLine(blood.Detail);
        return 1;
    }

    string[] names = ["bench_m3_n100.nds", "bench_m3_n1000.nds", "bench_m3_n5000.nds"];
    string tfm = $"net{Environment.Version.Major}.0";
#if NET8_0
    tfm = "net8.0";
#elif NET10_0
    tfm = "net10.0";
#endif

    JitConfiguration jit = JitConfig.Capture();
    MachineRecord machine = MachineInfo.Capture();
    var cells = new List<Dictionary<string, object?>>();
    var kitCells = new List<Dictionary<string, object?>>();
    int totalWarmupCalls = 0;
    double totalWarmupMs = 0;
    TierSnapshot? lastTier = null;

    foreach (string name in names)
    {
        string path = Path.Combine(benchDir, name);
        if (!File.Exists(path))
        {
            Console.Error.WriteLine($"missing {name}");
            return 1;
        }

        NdsFixture fixture = NdsFixture.Load(path);
        var population = fixture.BuildPopulation();
        int iters = itersOverride ?? DefaultIters(fixture.N);

        WarmupResult warmed = TierWarmup.Warm(listener, population, warmup);
        totalWarmupCalls += warmed.Calls;
        totalWarmupMs += warmed.Milliseconds;
        lastTier = warmed.Tier;
        string? tierRefuse = TierWarmup.RefuseUnlessSteadyTier1(warmed.Tier);
        if (tierRefuse is not null)
        {
            Console.Error.WriteLine(tierRefuse);
            return 1;
        }

        var samplesNs = new double[iters];
        int sink = 0;
        for (int i = 0; i < iters; i++)
        {
            long t0 = Stopwatch.GetTimestamp();
            List<List<int>> fronts = TierWarmup.CallSort(population);
            long t1 = Stopwatch.GetTimestamp();
            samplesNs[i] = (t1 - t0) * (1_000_000_000.0 / Stopwatch.Frequency);
            sink ^= fronts.Count;
            if (fronts.Count > 0)
                sink ^= fronts[0].Count;
        }

        GC.KeepAlive(sink);
        double[] ordered = samplesNs.OrderBy(x => x).ToArray();
        double q1 = Stats.Percentile(ordered, 0.25);
        double q3 = Stats.Percentile(ordered, 0.75);
        double median = Stats.Median(ordered);
        string caseName = Path.GetFileNameWithoutExtension(name);
        var cell = new Dictionary<string, object?>
        {
            ["case"] = caseName,
            ["tfm"] = tfm,
            ["n"] = fixture.N,
            ["m"] = fixture.M,
            ["warmup_calls"] = warmed.Calls,
            ["warmup_ms"] = warmed.Milliseconds,
            ["iters"] = iters,
            ["tier_before_timing"] = warmed.Tier.Detail,
            ["median_ns"] = median,
            ["min_ns"] = ordered[0],
            ["max_ns"] = ordered[^1],
            ["q1_ns"] = q1,
            ["q3_ns"] = q3,
            ["iqr_ns"] = q3 - q1,
            ["samples_ns"] = samplesNs,
        };
        cells.Add(cell);
        kitCells.Add(new Dictionary<string, object?>
        {
            ["fixture"] = caseName,
            ["runs"] = iters,
            ["median_ns"] = median,
            ["min_ns"] = ordered[0],
            ["max_ns"] = ordered[^1],
            ["p25_ns"] = q1,
            ["p75_ns"] = q3,
            ["limiter"] = "steady-state tier-1 NonDominatedSort.Sort",
        });
        Console.WriteLine(
            $"{tfm} {caseName}: median={median / 1e6:F3} ms " +
            $"min={ordered[0] / 1e6:F3} max={ordered[^1] / 1e6:F3} iqr={(q3 - q1) / 1e6:F3} " +
            $"warmup_calls={warmed.Calls} warmup_ms={JitConfig.FormatMilliseconds(warmed.Milliseconds)}");
        Console.WriteLine($"tier before timing: {warmed.Tier.Detail}");
    }

    string configuration = BuildInfo.Configuration;
    string tierDetail = lastTier?.Detail ?? "tier: unverified";
    var report = new Dictionary<string, object?>
    {
        ["harness"] = "Stopwatch",
        ["harness_justification"] =
            "A Stopwatch loop times only NonDominatedSort.Sort after the fixture is loaded. " +
            "Warmup is count-and-time based: at least 50 untimed calls and at least 1 s, then 20 further stable calls, " +
            "then a settle wait for the background tier-1 compile. Timing starts only after an in-process JIT event listener " +
            "reports NonDominatedSort.Sort and its hot callees at OptimizedTier1 or FullOpts. " +
            "BenchmarkDotNet would also reach steady state, but this fixed protocol needs the tier proof in the result files " +
            "and does not need a separate benchmark dependency.",
        ["tfm"] = tfm,
        ["runtime"] = jit.RuntimeVersion,
        ["framework"] = jit.FrameworkDescription,
        ["configuration"] = configuration,
        ["tiered_compilation"] = jit.TieredCompilation,
        ["tiered_pgo"] = jit.TieredPgo,
        ["tc_quick_jit_for_loops"] = jit.QuickJitForLoops,
        ["ready_to_run"] = jit.ReadyToRun,
        ["dotnet_jit_overrides"] = jit.DotnetOverrides,
        ["tier_status"] = lastTier?.Status ?? "unverified",
        ["tier_before_timing"] = tierDetail,
        ["unsga3_sha"] = unsga3.VerifiedValue,
        ["unsga3_sha_status"] = unsga3.Status,
        ["blood_fixtures_sha"] = blood.VerifiedValue,
        ["blood_fixtures_sha_status"] = blood.Status,
        ["blood_fixtures_sha_detail"] = blood.Detail,
        ["warmup_calls"] = totalWarmupCalls,
        ["warmup_ms"] = totalWarmupMs,
        ["iters"] = itersOverride is int forcedIters ? forcedIters : "per-fixture default",
        ["os"] = machine.Os,
        ["cells"] = cells,
    };

    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outJson))!);
    File.WriteAllText(outJson, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }) + "\n");

    var md = new StringBuilder();
    md.AppendLine($"# NonDominatedSort.Sort timings ({tfm}, {configuration})");
    md.AppendLine();
    md.AppendLine("U-NSGA-III is Seada & Deb's published method. Non-dominated sorting is Deb's NSGA-II fast NDS.");
    md.AppendLine();
    md.AppendLine("- Harness: Stopwatch around `NonDominatedSort.Sort` only");
    md.AppendLine($"- Warmup calls: {totalWarmupCalls}; warmup duration: {JitConfig.FormatMilliseconds(totalWarmupMs)} ms");
    md.AppendLine($"- Timed iterations: {(itersOverride is int n ? n.ToString(CultureInfo.InvariantCulture) : "40 / 24 / 16 for N=100 / 1000 / 5000")}");
    md.AppendLine($"- TFM: `{tfm}`");
    md.AppendLine($"- Runtime: `{jit.FrameworkDescription}` (`{jit.RuntimeVersion}`)");
    md.AppendLine($"- Configuration: `{configuration}`");
    md.AppendLine($"- TieredCompilation: `{jit.TieredCompilation}`");
    md.AppendLine($"- TieredPGO: `{jit.TieredPgo}`");
    md.AppendLine($"- TC_QuickJitForLoops: `{jit.QuickJitForLoops}`");
    md.AppendLine($"- ReadyToRun: `{jit.ReadyToRun}`");
    md.AppendLine($"- DOTNET JIT overrides: `{jit.DotnetOverrides}`");
    md.AppendLine($"- Tier before timing: `{tierDetail}`");
    md.AppendLine($"- Unsga3 SHA: `{report["unsga3_sha"]}` ({report["unsga3_sha_status"]})");
    md.AppendLine($"- Blood fixtures: `{report["blood_fixtures_sha"]}` ({blood.Status}; {blood.Detail})");
    md.AppendLine();
    md.AppendLine("| case | TFM | median | min | max | IQR | warmup calls | warmup ms |");
    md.AppendLine("|---|---|---|---|---|---|---|---|");
    foreach (var cell in cells)
    {
        md.AppendLine(
            $"| {cell["case"]} | {tfm} | {Ms(cell["median_ns"])} | {Ms(cell["min_ns"])} | {Ms(cell["max_ns"])} | {Ms(cell["iqr_ns"])} | {cell["warmup_calls"]} | {JitConfig.FormatMilliseconds(Convert.ToDouble(cell["warmup_ms"], CultureInfo.InvariantCulture))} |");
    }

    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outMd))!);
    File.WriteAllText(outMd, md.ToString());

    var toolchain = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["runtime"] = jit.FrameworkDescription,
        ["runtime_version"] = jit.RuntimeVersion,
        ["tfm"] = tfm,
        ["configuration"] = configuration,
        ["tiered_compilation"] = jit.TieredCompilation,
        ["tiered_pgo"] = jit.TieredPgo,
        ["tc_quick_jit_for_loops"] = jit.QuickJitForLoops,
        ["ready_to_run"] = jit.ReadyToRun,
        ["dotnet_jit_overrides"] = jit.DotnetOverrides,
        ["warmup_calls"] = totalWarmupCalls.ToString(CultureInfo.InvariantCulture),
        ["warmup_ms"] = JitConfig.FormatMilliseconds(totalWarmupMs),
        ["timed_iterations"] = itersOverride is int forced
            ? forced.ToString(CultureInfo.InvariantCulture)
            : "n100=40,n1000=24,n5000=16",
        ["tier_before_timing"] = tierDetail,
        ["blood_fixtures_sha"] = blood.VerifiedValue ?? "",
        ["harness"] = "NdsBench Stopwatch tier-1 warmup",
    };
    KitResults.Write(outKit, $"Unsga3-csharp-{tfm}", unsga3.VerifiedValue!, machine, toolchain, kitCells);

    Console.WriteLine($"runtime: {jit.FrameworkDescription}");
    Console.WriteLine(
        $"jit: TieredCompilation={jit.TieredCompilation} TieredPGO={jit.TieredPgo} " +
        $"TC_QuickJitForLoops={jit.QuickJitForLoops} ReadyToRun={jit.ReadyToRun} overrides={jit.DotnetOverrides}");
    Console.WriteLine($"tier before timing: {tierDetail}");
    Console.WriteLine($"blood fixtures: {blood.Status} ({blood.Detail})");
    Console.WriteLine($"wrote {PublicName.Of(outJson)}, {PublicName.Of(outMd)}, and {PublicName.Of(outKit)}");
    return 0;
}

static int DefaultIters(int n) => n <= 100 ? 40 : n <= 1000 ? 24 : 16;

static List<Individual> SyntheticPopulation()
{
    var population = new List<Individual>(64);
    for (int i = 0; i < 64; i++)
    {
        var individual = new Individual(1, 2, 1);
        individual.Objectives[0] = i % 17;
        individual.Objectives[1] = i % 13;
        population.Add(individual);
    }

    return population;
}

static void WriteFrontsJson(string path, List<List<int>> fronts)
{
    using var stream = File.Create(path);
    using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = false });
    writer.WriteStartArray();
    foreach (List<int> front in fronts)
    {
        writer.WriteStartArray();
        foreach (int idx in front)
            writer.WriteNumberValue(idx);
        writer.WriteEndArray();
    }
    writer.WriteEndArray();
    writer.Flush();
    stream.WriteByte((byte)'\n');
}

static string Ms(object? ns) =>
    string.Create(CultureInfo.InvariantCulture, $"{Convert.ToDouble(ns, CultureInfo.InvariantCulture) / 1e6:F3} ms");
