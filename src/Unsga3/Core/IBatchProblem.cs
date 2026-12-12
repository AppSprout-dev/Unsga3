using Unsga3.Algorithm;

namespace Unsga3.Core;

/// <summary>
/// Optional problem capability that evaluates a whole batch of candidate solutions
/// in a single call (e.g., vectorized evaluators, external solvers, or batch offload).
/// </summary>
public interface IBatchProblem : IProblem
{
    /// <summary>
    /// Evaluate every candidate in <paramref name="individuals"/> and populate their
    /// objective and constraint arrays.
    /// </summary>
    void EvaluateBatch(IReadOnlyList<Individual> individuals);
}
