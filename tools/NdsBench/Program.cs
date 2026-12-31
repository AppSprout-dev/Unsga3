using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Unsga3.Core;
using Unsga3.Tools.NdsBench;

return args.Length == 0 ? Usage() : args[0] switch
{
    "goldens" => RunGoldens(args.AsSpan(1)),
    "bench" => RunBench(args.AsSpan(1)),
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
          bench   --bench-dir DIR --out-json FILE --out-md FILE [--blood-sha SHA] [--warmup 3] [--iters 12]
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
        ["unsga3_sha"] = unsga3.VerifiedValue ?? "unverified",
        ["unsga3_sha_status"] = unsga3.Status,
        ["unsga3_sha_detail"] = unsga3.Detail,
        ["blood_fixtures_sha"] = blood.VerifiedValue ?? "unverified",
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

static int RunBench(ReadOnlySpan<string> args)
{
    string? refuse = BuildInfo.RefuseBenchUnlessOptimizedRelease();
    if (refuse is not null)
    {
        Console.Error.WriteLine(refuse);
        return 1;
    }

    string? benchDir = null, outJson = null, outMd = null, bloodSha = null;
    int warmup = 3;
    int iters = 12;
    for (int i = 0; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--bench-dir": benchDir = args[++i]; break;
            case "--out-json": outJson = args[++i]; break;
            case "--out-md": outMd = args[++i]; break;
            case "--blood-sha": bloodSha = args[++i]; break;
            case "--warmup": warmup = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
            case "--iters": iters = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
            default:
                Console.Error.WriteLine($"Unknown argument: {args[i]}");
                return 1;
        }
    }

    if (benchDir is null || outJson is null || outMd is null)
    {
        Console.Error.WriteLine("bench requires --bench-dir --out-json --out-md");
        return 1;
    }

    if (warmup < 3)
    {
        Console.Error.WriteLine("--warmup must be at least 3");
        return 1;
    }

    if (iters < 12)
    {
        Console.Error.WriteLine("--iters must be at least 12");
        return 1;
    }

    ProvenanceResult blood;
    if (bloodSha is null)
    {
        string computed = FixtureManifest.HashDirectory(benchDir);
        blood = new ProvenanceResult(
            true,
            "unverified",
            null,
            $"--blood-sha was not supplied; computed bench manifest hash is {computed}");
    }
    else
    {
        blood = Provenance.CheckBloodBench(bloodSha, benchDir);
        if (!blood.Ok)
        {
            Console.Error.WriteLine(blood.Detail);
            return 1;
        }
    }

    string[] names = ["bench_m3_n100.nds", "bench_m3_n1000.nds", "bench_m3_n5000.nds"];
    string tfm = $"net{Environment.Version.Major}.0";
#if NET8_0
    tfm = "net8.0";
#elif NET10_0
    tfm = "net10.0";
#endif

    var cells = new List<Dictionary<string, object?>>();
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

        for (int w = 0; w < warmup; w++)
            _ = NonDominatedSort.Sort(population);

        var samplesNs = new double[iters];
        int sink = 0;
        for (int i = 0; i < iters; i++)
        {
            long t0 = Stopwatch.GetTimestamp();
            List<List<int>> fronts = NonDominatedSort.Sort(population);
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
        var cell = new Dictionary<string, object?>
        {
            ["case"] = Path.GetFileNameWithoutExtension(name),
            ["tfm"] = tfm,
            ["n"] = fixture.N,
            ["m"] = fixture.M,
            ["warmup"] = warmup,
            ["iters"] = iters,
            ["median_ns"] = Stats.Median(ordered),
            ["min_ns"] = ordered[0],
            ["max_ns"] = ordered[^1],
            ["q1_ns"] = q1,
            ["q3_ns"] = q3,
            ["iqr_ns"] = q3 - q1,
            ["samples_ns"] = samplesNs,
        };
        cells.Add(cell);
        Console.WriteLine(
            $"{tfm} {cell["case"]}: median={Stats.Median(ordered) / 1e6:F3} ms " +
            $"min={ordered[0] / 1e6:F3} max={ordered[^1] / 1e6:F3} iqr={(q3 - q1) / 1e6:F3}");
    }

    string configuration = BuildInfo.Configuration;
    var report = new Dictionary<string, object?>
    {
        ["harness"] = "Stopwatch",
        ["harness_justification"] =
            "A tight Stopwatch loop times only NonDominatedSort.Sort after the fixture is loaded. " +
            "Warmup is 3 and timed iterations are at least 12, matching the Blood bench protocol. " +
            "BenchmarkDotNet is unnecessary for this fixed protocol and would add a NuGet dependency to the tool.",
        ["tfm"] = tfm,
        ["runtime"] = Environment.Version.ToString(),
        ["configuration"] = configuration,
        ["unsga3_sha"] = Provenance.IsFullSha(BuildInfo.SourceRevisionId) ? BuildInfo.SourceRevisionId : "unverified",
        ["unsga3_sha_status"] = Provenance.IsFullSha(BuildInfo.SourceRevisionId) ? "verified" : "unverified",
        ["blood_fixtures_sha"] = blood.VerifiedValue ?? "unverified",
        ["blood_fixtures_sha_status"] = blood.Status,
        ["blood_fixtures_sha_detail"] = blood.Detail,
        ["warmup"] = warmup,
        ["iters"] = iters,
        ["os"] = Environment.OSVersion.Platform.ToString(),
        ["cells"] = cells,
    };

    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outJson))!);
    File.WriteAllText(outJson, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }) + "\n");

    var md = new StringBuilder();
    md.AppendLine($"# NonDominatedSort.Sort timings ({tfm}, {configuration})");
    md.AppendLine();
    md.AppendLine("U-NSGA-III is Seada & Deb's published method. Non-dominated sorting is Deb's NSGA-II fast NDS.");
    md.AppendLine();
    md.AppendLine($"- Harness: Stopwatch around `NonDominatedSort.Sort` only");
    md.AppendLine($"- Warmup: {warmup}; timed iterations: {iters}");
    md.AppendLine($"- TFM: `{tfm}`");
    md.AppendLine($"- Runtime: `{Environment.Version}`");
    md.AppendLine($"- Configuration: `{configuration}`");
    md.AppendLine($"- Unsga3 SHA: `{report["unsga3_sha"]}` ({report["unsga3_sha_status"]})");
    md.AppendLine($"- Blood fixtures: `{report["blood_fixtures_sha"]}` ({blood.Status}; {blood.Detail})");
    md.AppendLine();
    md.AppendLine("| case | TFM | median | min | max | IQR |");
    md.AppendLine("|---|---|---|---|---|---|");
    foreach (var cell in cells)
    {
        md.AppendLine(
            $"| {cell["case"]} | {tfm} | {Ms(cell["median_ns"])} | {Ms(cell["min_ns"])} | {Ms(cell["max_ns"])} | {Ms(cell["iqr_ns"])} |");
    }

    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outMd))!);
    File.WriteAllText(outMd, md.ToString());
    Console.WriteLine($"blood fixtures: {blood.Status} ({blood.Detail})");
    Console.WriteLine($"wrote {PublicName.Of(outJson)} and {PublicName.Of(outMd)}");
    return 0;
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
