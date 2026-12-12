namespace Unsga3.Results;

/// <summary>
/// Per-generation progress snapshot emitted during <see cref="Algorithm.Unsga3Algorithm"/> runs.
/// </summary>
/// <param name="Generation">Zero-based generation index (0 immediately after initial evaluation).</param>
/// <param name="Evaluations">Cumulative objective evaluations completed so far.</param>
/// <param name="NonDominatedCount">Size of the current non-dominated front (feasible front-0 when any feasible solution exists).</param>
/// <param name="FeasibleCount">Number of feasible members in the current population.</param>
/// <param name="Elapsed">Wall-clock time elapsed since the run started.</param>
public sealed record GenerationReport(
    int Generation,
    int Evaluations,
    int NonDominatedCount,
    int FeasibleCount,
    TimeSpan Elapsed);
