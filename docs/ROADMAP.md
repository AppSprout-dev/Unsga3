# Roadmap

Living plan for Unsga3. Issues track concrete work; this page is the narrative.

## Done (0.1.x)

- [x] Core U-NSGA-III (Seada & Deb): refs, SBX/PM, tournament, NSGA-III survival  
- [x] ZDT / DTLZ / SO problem suite + IGD / HV metrics  
- [x] pymoo oracle path + mean IGD alignment  
- [x] Hyperplane normalization parity (ASF extremes, persistent ideal)  
- [x] Duplicate elimination  
- [x] Multi-seed Mann–Whitney / Wilcoxon harness  
- [x] GitHub Packages publish on `v*` tags + CI  

## Near term (0.2)

- [x] Multi-seed Wilcoxon results checked in / refreshed on release  
- [x] `net8.0` (+ `net10.0`) multi-target for broader NuGet consumers  
- [ ] nuget.org publish (in addition to GitHub Packages) — workflow & metadata ready; add `NUGET_API_KEY` secret before next tag  
- [x] GD+ indicator (IGD+ has a hand-case test; GD and IGD were already implemented)
- [x] Constrained demos (OSY, TNK, C1-DTLZ1) with formulation and survival self-tests  
- [x] Constrained IGD / Wilcoxon vs pymoo — [NEW-SURFACES-RESULTS.md](NEW-SURFACES-RESULTS.md). Those tables do not replace the ZDT/DTLZ Wilcoxon file.  
- [x] API docs site (DocFX or similar)  

## Medium term (0.3+)

- [x] WFG1–9 suite  
- [x] Parallel evaluation hook (`IProblem` batch / `Parallel.For`)  
- [x] Checkpoint / resume + progress callbacks  
- [ ] Optional PlatEMO / jMetal front-file comparison  
- [ ] Performance pass (allocations in hot survival loop)  

## Non-goals (for now)

- GPU / CUDA kernels  
- Auto-ML / hyperparameter tuning frameworks  
- Full multi-algorithm toolbox (NSGA-II, MOEA/D, …) — may live as sibling packages later  

## Feedback

Open an [issue](https://github.com/AppSprout-dev/Unsga3/issues) with the `enhancement` label, or discuss in a PR. Real-world multi-objective use cases (engineering design, scheduling, finance) are especially welcome — they drive the API.
