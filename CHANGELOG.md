# Changelog

All notable changes to this project are documented here.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added

- Tools-only `tools/NdsBench` harness for C# `NonDominatedSort.Sort` golden fronts and Release timings on the nds-fixture v1 cases. Goldens and the timing benchmark are run by hand; they are not a CI job. U-NSGA-III remains Seada & Deb's published method (NDS from Deb's NSGA-II). The Unsga3 package is unchanged and still has zero runtime NuGet dependencies.

### Fixed

- `tools/NdsBench` `bench` warms `NonDominatedSort.Sort` with at least 50 untimed calls and at least 1 second, then a further stable warmup, and starts timing only after an in-process JIT `EventListener` reports `Sort` and its hot callees at tier-1 or FullOpts. The NdsBench JSON, markdown, and bench-kit-v1.1 results record the runtime, TieredCompilation, TieredPGO, TC_QuickJitForLoops, ReadyToRun, warmup, timed iterations, and the tier observed before timing. A missing git SHA, an unknown or wrong `--unsga3-sha`, and an unknown or wrong `--blood-sha` are hard errors.
- `tools/NdsBench` reports the actual build configuration and refuses `bench` unless the binary is an optimized Release build. Goldens and bench outputs no longer write absolute paths, hostnames, or usernames. `--unsga3-sha` is checked against the `SourceRevisionId` embedded at build time, and `--blood-sha` is checked against the fixture manifest hash for blood `9609f93`. `verify` recomputes `NonDominatedSort.Sort` and compares fronts exactly. `Unsga3.slnx` now builds NdsBench so CI `build-test` compiles it under `TreatWarningsAsErrors`.

## [0.2.2] — 2026-11-29

NaN and constraint hardening, selection niche-count fixes, and an optional TypeSafe pass whose API key stays on `api.typesafe.ai`. **Defaults stay unconstrained `RankNicheDistance`, independent mating, and single-layer `DasDennis`.** GitHub Packages is still the only publish target. No new IGD or Wilcoxon table.

### Added

- Optional **TypeSafe / Jev System One** pass (`tools/typesafe-pareto`) for Score + Choice judgments over a small Pareto candidate sample. Additive semantic layer — does not replace NSGA-III / U-NSGA-III objectives. Live calls only when `TYPESAFE_API_KEY` is set; CI uses mocks. Metrics append to `metrics/typesafe-runs.jsonl`.
- TypeSafe API key host pin (#16, #17). Live calls accept only `api.typesafe.ai`. Other base URLs are rejected. The scheme must be HTTPS, the port must be omitted or 443, and a trailing-dot host is rejected. Redirects that leave that allowlist are refused, so `Authorization` is not forwarded. The SDK client is constructed with `httpx2.Client(follow_redirects=False)`.
- `OptimizationResult.FeasibleNonDominatedSolutions`: the strictly feasible non-dominated set, empty when the final population has no feasible member. `Individual.Evaluated` is public.
- `tests/Unsga3.Tests/Unit/OperatorAndHardeningTests.cs` with 16 `[Fact]` methods.

### Changed

- Docs and XML comments describe `initialPopulation` and hybrid loops in generic terms (domain-adapter warm-start / grid-seed). No product-repo names.
- `NonDominatedSort` compares pairs in an upper-triangular loop. `SortReadOnly` returns fronts without writing `Individual.Rank`. `OptimizationResult` uses it, so constructing a result does not mutate ranks in `FinalPopulation`.
- Splitting-front survival pre-buckets candidates by reference index. `ReferencePointManager.Associate` compares squared perpendicular distance.
- CI builds with `-p:TreatWarningsAsErrors=true` and smokes `samples/BasicUsage`. The publish workflow's test step passes the same warning flag, and it rejects a `v*` tag whose version is not `Directory.Build.props` `<Version>`. The package includes `.snupkg` symbols.
- Oracle scripts: `analyze_dtlz2_gap.py` reads the current `{tournament}_{mating}_F.csv` names, `compare_results.py` prints `n/a` when IGD is null, and `run_multiseed_wilcoxon.py` prefers full-precision IGD from `_meta.json`.
- Removed `tests/Unsga3.Tests/Equivalence/EquivalencePlaceholderTests.cs`.

### Fixed

- NaN objective coordinates are ordered strictly worse than finite and ±Inf values in Pareto comparison.
- `RefreshConstraintViolation` maps a NaN constraint to `+Inf` violation. `EvaluateAll` always refreshes constraint violation and sets `Evaluated`.
- SBX and polynomial mutation reject non-finite probabilities and distribution indices. Probability ≤ 0 returns before the RNG draw, so a zero probability cannot fire when `NextDouble()` is 0.
- On a mixed feasible/infeasible pool, `PrepareForSelection` counts niches from feasible members only and leaves constraint-violation fillers unassociated. All-NaN objectives stay unassociated (`-1`, perpendicular distance `+Inf`).
- ZDT requires `nVariables` ≥ 2, Sphere and Ackley require `nVariables` ≥ 1, and Rosenbrock requires `nVariables` ≥ 2, checked before bounds allocation. DTLZ and C1-DTLZ1 check `nObjectives` ≥ 2 and `k` ≥ 1 before bounds allocation; DTLZ4 also rejects a non-finite or non-positive `alpha`. `ReferenceDirections.Count` and `PartitionsForMinimumDirections` reject non-positive inputs, and the partition search no longer stops at a silent `p < 100` cap. `RandomProvider.NextDouble(min, max)` requires finite bounds and uses an overflow-safe interpolation when the span is infinite. `NextExcept` rejects `n` ≤ 0 and draws normally when `exclude` is out of range. `Hypervolume2D` rejects a null objective vector and any vector whose length is not 2.

## [0.2.1] — 2026-10-01

`net8.0`+`net10.0`, GD+, DocFX, and the matched DTLZ2 Wilcoxon table (`n_var=12` on C# and pymoo). **Defaults stay unconstrained `RankNicheDistance`, independent mating, and single-layer `DasDennis`.** GitHub Packages is still the only publish target. No new ZDT2 Wilcoxon numbers.

### Added

- `PerformanceIndicators.GenerationalDistancePlus` (Ishibuchi GD+): mean modified distance from each obtained point to the nearest reference point. Hand-case unit tests. No new benchmark IGD table.
- API reference via DocFX. From a clean checkout: `dotnet tool restore && dotnet docfx docfx.json`. CI job `api-docs` builds `_site/`.
- Measured 15-seed tables for OSY, TNK, and C1-DTLZ1 (feasible non-dominated IGD vs pymoo `UNSGA3`) and for mating opt-ins (`TwoShuffledPasses`, `Algorithm2`, and both) in `docs/NEW-SURFACES-RESULTS.md`. Protocol is in `docs/EQUIVALENCE.md`. Package defaults are unchanged.

### Changed

- The library, tests, and BasicUsage sample multi-target `net8.0` and `net10.0`. `tools/OracleCompare` stays `net10.0`. GitHub Packages is still the only publish target.
- `docs/WILCOXON-RESULTS.md` is the matched DTLZ2 re-run (`n_var=12` on C# and pymoo). ZDT2 stays out of that table (quality bar is gens=250 + `PymooCompatible`). No invented ZDT2 Wilcoxon numbers.

## [0.2.0] — 2026-09-30

Mating and constraints plus two-layer references. **Defaults stay unconstrained `RankNicheDistance`, independent mating, and single-layer `DasDennis`.** No new IGD or Wilcoxon table.

### Added

- `ReferenceDirections.TwoLayerDasDennis`: outer Das–Dennis layer plus an inside layer scaled toward the centroid (Deb & Jain, NSGA-III Part I; default scale 0.5). Duplicates are removed. Single-layer `DasDennis` / `WithDasDennis` stays the default. M≤3 oracles do not need the second layer.
- Constrained problems `OsyProblem`, `TnkProblem`, and `C1Dtlz1Problem`, with formulation and survival self-tests. No IGD table.
- Opt-in `MatingPoolMode.TwoShuffledPasses`: two shuffled passes of consecutive tournaments (Seada & Deb Algorithm 1 and pymoo 0.6.2 `TournamentSelection`, pressure 2). When N parents are drawn from N members, each member is a contestant twice. The default pool stays N independent tournaments with replacement, which is the published ZDT1 Wilcoxon protocol.
- Opt-in `TournamentMode.Algorithm2`: a same-niche perpendicular-distance tie keeps the second parent. `PymooCompatible` still coin-flips. `RankNicheDistance` is unchanged.

### Changed

- Environmental selection follows pymoo `Survival.filter_infeasible` (Jain & Deb, NSGA-III Part II). Feasible members are niched. If fewer than N are feasible, the rest are filled by ascending constraint violation and are not assigned a niche. When any member is feasible, ideal, worst, and ASF extremes come from feasible objectives. An all-infeasible generation does not move the hyperplane. This replaces the locked whole-pool ideal fixture.

### Fixed

- `CompareConstraintDominated` no longer falls through to Pareto when two infeasible individuals share a constraint violation. Deb's constraint-domination leaves them mutually non-dominated. Tournament comparators are unchanged.
- Odd population sizes no longer skip `parents[N-1]` in SBX. The leftover parent is paired with parent 0. Even-N pair order is unchanged (ZDT1 pop 52, DTLZ2 pop 92).

## [0.1.5] — 2026-09-22

Forensic-audit wave (G1–G10): document known gaps against pymoo and Seada & Deb, and lock them with tests. The published 15-seed table is not rewritten. **Default tournament stays `RankNicheDistance`.**

### Added

- `ReferenceDirectionThinning.OnePerDirection` as a cardinality aid when comparing a full non-dominated front to a one-per-direction set. It is not a claim that the thinned set matches pymoo `res.F`.

### Fixed

- Duplicate elimination no longer spins when mutation cannot change the decision vector. The key is `G12` significant digits, not 12 decimal places. After the attempt cap, remaining offspring slots may be duplicates.
- Euclidean distance rejects a shorter vector instead of ignoring the extra coordinates. `ParetoFronts.Zdt1(1)` (and the other single-point samplers) throw. IGD+ has a hand-case test. ZDT6's 0.280775 floor and ZDT3's 0.1822287280 endpoint are documented and locked.
- Das–Dennis `Count` uses a checked 64-bit combination and throws when the value does not fit in `int`.

### Changed

- DTLZ2 pymoo oracle passes `n_var=12` (k=10) to match `Dtlz2Problem`. The published 15-seed table used pymoo’s default `n_var=10` and is not rewritten. Seed 1 was remeasured at n_var=12.
- Documented that ZDT IGD compares the C# full non-dominated front with pymoo `res.F`.
- Documented the collapsed-nadir fallback (nadir = ideal + 1 when the span stays ≤ 1e-6). pymoo 0.6.2 stops at the worst point in the population. Behavior is unchanged and covered by a unit test.
- Documented that default `RankNicheDistance` is not Seada and Deb Algorithm 2. `PymooCompatible` matches the paper's same-niche split; p_c stays 1.0 (paper experiments use 0.9). The default tournament is unchanged.
- Locked the infeasible-point hyperplane rule with a fixture: feasible (1, 1) beside infeasible (0, 0) sets ideal to (0, 0). The rule is unchanged.
- Documented that mating calls `PrepareForSelection`, which re-associates survivors. pymoo keeps the niche ids from survival. A fixture locks the current ids on a five-point pool.
- Documented that `WithDasDennis(1, 1)` throws because N must be at least 2. Single-objective runs pass an explicit population size. N = 1 is not accepted.
- Equivalence docs no longer say the published Wilcoxon table is within 1–2% of pymoo. The DTLZ2 seed-1 guard is 2× the published mismatched scalar 0.00350, so a regression to about 2.9× fails. Two-layer reference directions remain absent.

## [0.1.4] — 2026-09-19

### Changed

- **ZDT2 oracle/smoke protocol:** quality bar is **gens=250** + `PymooCompatible` (docs and harness defaults). gens=100 is an early-stress snapshot (collapse on Bend, C#, and pymoo), not the quality bar. `RankNicheDistance` stays an optional unpublished Wilcoxon ZDT2 mating mode. ZDT1 (100) and DTLZ2 (150) unchanged. **No algorithm or public API change.** Matches [unsga3-bend](https://github.com/AppSprout-dev/unsga3-bend) A/B honesty.

## [0.1.3] — 2026-08-10

### Added

- Optional **`initialPopulation`** on `Unsga3Algorithm.Run` (grid-seed / warm-start for domain adapters)
- Multi-seed Wilcoxon / Mann–Whitney oracle harness (`tools/oracle/run_multiseed_wilcoxon.py`)
- Community files: CONTRIBUTING, SECURITY, CODE_OF_CONDUCT, ROADMAP, CITATION.cff, issue templates

## [0.1.2] — 2026-08-10

### Fixed

- **NSGA-III hyperplane normalization**: ASF weights were inverted (extremes landed on mid-edges, not axes), distorting niche association on many-objective problems (DTLZ2 IGD ~5× worse than pymoo)
- Persistent ideal / worst points and ND-only extreme points (pymoo `HyperplaneNormalization` parity)

### Added

- Default **duplicate elimination** on decision vectors (`eliminateDuplicates: true`)
- `NormalizationTests` (axis extremes + persistent ideal)
- DTLZ2 oracle CI bar; diagnostic script `tools/oracle/analyze_dtlz2_gap.py`

### Changed

- Shared `Normalization` instance across survival + tournament for one run
- Oracle docs updated: DTLZ2 ~1.15× pymoo (seed=1, pymoo-mode)

## [0.1.1] — 2026-08-10

### Fixed

- IGD formula: mean nearest distance (pymoo-compatible), not √(Σd²)/n

### Added

- `TournamentMode.PymooCompatible` for fairer mating comparison
- Oracle harness (`tools/OracleCompare`, `tools/oracle/run_pymoo_oracle.py`)

## [0.1.0] — 2026-08-10

### Added

- Initial U-NSGA-III library: Das–Dennis refs, SBX, PM, niching tournament, NSGA-III survival
- Benchmarks: ZDT1–4/6, DTLZ1–4/7, Sphere / Ackley / Rosenbrock
- Metrics: IGD, GD, 2-D HV; self-tests + GitHub Packages publish workflow

[Unreleased]: https://github.com/AppSprout-dev/Unsga3/compare/v0.2.2...HEAD
[0.2.2]: https://github.com/AppSprout-dev/Unsga3/compare/v0.2.1...v0.2.2
[0.2.1]: https://github.com/AppSprout-dev/Unsga3/compare/v0.2.0...v0.2.1
[0.2.0]: https://github.com/AppSprout-dev/Unsga3/compare/v0.1.5...v0.2.0
[0.1.5]: https://github.com/AppSprout-dev/Unsga3/compare/v0.1.4...v0.1.5
[0.1.4]: https://github.com/AppSprout-dev/Unsga3/compare/v0.1.3...v0.1.4
[0.1.3]: https://github.com/AppSprout-dev/Unsga3/compare/v0.1.2...v0.1.3
[0.1.2]: https://github.com/AppSprout-dev/Unsga3/compare/v0.1.1...v0.1.2
[0.1.1]: https://github.com/AppSprout-dev/Unsga3/compare/v0.1.0...v0.1.1
[0.1.0]: https://github.com/AppSprout-dev/Unsga3/releases/tag/v0.1.0
