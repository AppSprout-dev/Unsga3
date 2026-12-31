# NdsBench

Tools-only harness for C# `NonDominatedSort.Sort` goldens and timings.

U-NSGA-III is Seada & Deb's published method. Non-dominated sorting is Deb's
NSGA-II fast non-dominated sort. This tool measures the Unsga3 C# implementation
of that published sort. It is not packed and is not a runtime dependency of the
Unsga3 NuGet package.

Fixture format: nds-fixture v1 from
[AppSprout-dev/unsga3-blood](https://github.com/AppSprout-dev/unsga3-blood)
`fixtures/README.md` at commit `9609f93`.

```bash
dotnet run --project tools/NdsBench -c Release -f net10.0 -- goldens \
  --cases /path/to/unsga3-blood/fixtures/cases \
  --out /tmp/golden_csharp \
  --zip /tmp/golden_csharp.zip \
  --manifest /tmp/nds-manifest/golden_csharp_manifest.json \
  --unsga3-sha 383392d18d19e70d94eefd887abb104217595782 \
  --blood-sha 9609f93faa6afc3f1ae404401979c4b7201ce131

dotnet run --project tools/NdsBench -c Release -f net8.0 -- bench \
  --bench-dir /path/to/unsga3-blood/fixtures/bench \
  --out-json /tmp/bench-net8.0.json \
  --out-md /tmp/bench-net8.0.md
```

The bench harness is a Release Stopwatch loop: load once, warmup 3, then at
least 12 timed `Sort` calls. I/O and parsing stay outside the timed region.

The workflow still reads fixtures from unsga3-blood at `9609f93`. When
AppSprout-dev/unsga3-bench-kit is reachable, CI compares sha256 of those files
with `nds/v1/cases` and `nds/v1/bench` at tag `bench-kit-v1`. Kit-format
results files follow `schema/results.schema.json` at that tag. Those files
name the machine without a hostname or runner name.
