# NdsBench

Tools-only harness for C# `NonDominatedSort.Sort` goldens and timings.

U-NSGA-III is Seada & Deb's published method. Non-dominated sorting is Deb's
NSGA-II fast non-dominated sort. This tool measures the Unsga3 C# implementation
of that published sort. It is not packed and is not a runtime dependency of the
Unsga3 NuGet package.

Fixture format: nds-fixture v1 from
[AppSprout-dev/unsga3-blood](https://github.com/AppSprout-dev/unsga3-blood)
`fixtures/README.md` at commit `9609f93`. The same files are also in
AppSprout-dev/unsga3-bench-kit tag `bench-kit-v1.1` under `nds/v1/cases` and
`nds/v1/bench`.

Goldens and timings are run by hand. They are not a CI job.

`goldens` checks `--unsga3-sha` against the `SourceRevisionId` embedded at build
time, and checks `--blood-sha` against the cases-directory fixture manifest hash
for blood `9609f93`. A missing git SHA, an unknown blood SHA, or a mismatch is
an error and the command exits nonzero.

`verify` reloads each fixture, runs `NonDominatedSort.Sort`, and compares the
fronts exactly with the golden JSON.

`bench` refuses to run unless this binary is an optimized Release build. It also
refuses a missing embedded git SHA, a wrong `--unsga3-sha`, and an unknown or
wrong `--blood-sha`. Reports record the actual build configuration. Outputs use
file names only.

## Why this harness warms until tier-1

A previous reference run used 3 warmup calls and 12 timed calls. That is 15
calls to `NonDominatedSort.Sort`, below the .NET tiered-compilation call-count
threshold of 30, and it does not cover the call-counting delay or the background
tier-1 compile. Those timings could have been tier-0 or OSR code.

This tool uses its own Stopwatch harness rather than BenchmarkDotNet. The timed
region is only `NonDominatedSort.Sort` after the fixture is loaded, which is the
kit protocol. BenchmarkDotNet's pilot, warmup, and overhead phases would also
reach a steady state, and a tool-only dependency would be acceptable, but this
protocol still has to prove the JIT tier in the result files. A count-and-time
warmup does that without changing what is timed:

1. Start an in-process `EventListener` on `Microsoft-Windows-DotNETRuntime`
   with the JIT keyword, before the first `Sort` call.
2. Warm with at least 50 untimed `Sort` calls and at least 1 second.
3. Run 20 further stable warmup calls, then wait briefly for the background
   tier-1 compile.
4. Read `MethodLoadVerbose` and decode `OptimizationTier` from the event, or
   from `MethodFlags` bits 7-9 when the payload omits the named field.
5. Start the timed iterations only if `NonDominatedSort.Sort` and its hot
   callees (`SortCore`, `CompareConstraintDominated`, `ComparePareto`) are at
   `OptimizedTier1`, `OptimizedTier1Instrumented`, or `Optimized` (FullOpts).
   `QuickJitted`, `QuickJittedInstrumented`, `MinOptJitted`, and
   `OptimizedTier1OSR` are not steady-state tier-1. If tier detection is
   unavailable, the result records `tier: unverified` and the process exits
   nonzero.

Default timed iterations are 40, 24, and 16 for N=100, N=1000, and N=5000.
`--iters` may override that count and must be at least 12.

The NdsBench JSON and markdown record the runtime, effective TieredCompilation,
TieredPGO, TC_QuickJitForLoops, ReadyToRun, any `DOTNET_*` JIT overrides, warmup
calls and duration, timed iterations, and the tier observed before timing. The
kit-format file records the same facts as toolchain strings so it still
validates against `schema/results.schema.json` at tag `bench-kit-v1.1`.

```bash
dotnet run -c Release --project tools/NdsBench -f net10.0 -- goldens \
  --cases /path/to/unsga3-blood/fixtures/cases \
  --out /tmp/golden_csharp \
  --zip /tmp/golden_csharp.zip \
  --manifest /tmp/nds-manifest/golden_csharp_manifest.json \
  --unsga3-sha "$(git rev-parse HEAD)" \
  --blood-sha 9609f93faa6afc3f1ae404401979c4b7201ce131

dotnet run -c Release --project tools/NdsBench -f net10.0 -- verify \
  --cases /path/to/unsga3-blood/fixtures/cases \
  --goldens /tmp/golden_csharp
```

Manual timing benchmark. Repeat with `-f net8.0` for the net8.0 row:

```bash
dotnet run -c Release --project tools/NdsBench -f net10.0 -- bench \
  --bench-dir /path/to/unsga3-blood/fixtures/bench \
  --unsga3-sha "$(git rev-parse HEAD)" \
  --blood-sha 9609f93faa6afc3f1ae404401979c4b7201ce131 \
  --out-json /tmp/bench-net10.0.json \
  --out-md /tmp/bench-net10.0.md \
  --out-kit /tmp/bench-net10.0.kit.json
```

The bench harness is a Stopwatch loop: load once, warm until tier-1, then time
only `NonDominatedSort.Sort`. I/O and parsing stay outside the timed region.
Cloud or laptop runs of this command are sanity checks, not reference timings.
