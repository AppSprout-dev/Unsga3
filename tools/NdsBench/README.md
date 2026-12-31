# NdsBench

Tools-only harness for C# `NonDominatedSort.Sort` goldens and timings.

U-NSGA-III is Seada & Deb's published method. Non-dominated sorting is Deb's
NSGA-II fast non-dominated sort. This tool measures the Unsga3 C# implementation
of that published sort. It is not packed and is not a runtime dependency of the
Unsga3 NuGet package.

Fixture format: nds-fixture v1 from
[AppSprout-dev/unsga3-blood](https://github.com/AppSprout-dev/unsga3-blood)
`fixtures/README.md` at commit `9609f93`. The same files are also in
AppSprout-dev/unsga3-bench-kit tag `bench-kit-v1` under `nds/v1/cases` and
`nds/v1/bench`.

Goldens and timings are run by hand. They are not a CI job.

`goldens` checks `--unsga3-sha` against the `SourceRevisionId` embedded at build
time, and checks `--blood-sha` against the cases-directory fixture manifest hash
for blood `9609f93`. A mismatch is an error. If a value cannot be verified, the
output says `unverified` and does not echo the flag as confirmed.

`verify` reloads each fixture, runs `NonDominatedSort.Sort`, and compares the
fronts exactly with the golden JSON.

`bench` refuses to run unless this binary is an optimized Release build. Reports
record the actual build configuration. Outputs use file names only.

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

Manual timing benchmark (Release, warmup 3, at least 12 timed `Sort` calls).
Repeat with `-f net8.0` for the net8.0 row:

```bash
dotnet run -c Release --project tools/NdsBench -f net10.0 -- bench \
  --bench-dir /path/to/unsga3-blood/fixtures/bench \
  --blood-sha 9609f93faa6afc3f1ae404401979c4b7201ce131 \
  --out-json /tmp/bench-net10.0.json \
  --out-md /tmp/bench-net10.0.md \
  --warmup 3 --iters 12
```

The bench harness is a Stopwatch loop: load once, then time only
`NonDominatedSort.Sort`. I/O and parsing stay outside the timed region.
