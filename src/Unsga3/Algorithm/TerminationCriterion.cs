namespace Unsga3.Algorithm;

/// <summary>When to stop the evolutionary loop.</summary>
public abstract class TerminationCriterion
{
    public abstract bool ShouldStop(int generation, int evaluations, Population population);

    public static TerminationCriterion MaxGenerations(int generations) =>
        new MaxGenerationsTermination(generations);

    public static TerminationCriterion MaxEvaluations(int evaluations) =>
        new MaxEvaluationsTermination(evaluations);

    /// <summary>Stop cleanly before the next generation when <paramref name="token"/> is canceled.</summary>
    public static TerminationCriterion FromCancellationToken(CancellationToken token) =>
        new CancellationTokenTermination(token);

    /// <summary>Stop as soon as any constituent <paramref name="criteria"/> requests stopping.</summary>
    public static TerminationCriterion Any(params TerminationCriterion[] criteria)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        if (criteria.Length == 0)
            throw new ArgumentException("Provide at least one termination criterion.", nameof(criteria));
        var copy = new TerminationCriterion[criteria.Length];
        for (int i = 0; i < criteria.Length; i++)
            copy[i] = criteria[i] ?? throw new ArgumentNullException(nameof(criteria), $"Criterion at index {i} is null.");
        return new CompositeAnyTermination(copy);
    }
}

file sealed class MaxGenerationsTermination(int maxGenerations) : TerminationCriterion
{
    public override bool ShouldStop(int generation, int evaluations, Population population) =>
        generation >= maxGenerations;
}

file sealed class MaxEvaluationsTermination(int maxEvaluations) : TerminationCriterion
{
    public override bool ShouldStop(int generation, int evaluations, Population population) =>
        evaluations >= maxEvaluations;
}

file sealed class CancellationTokenTermination(CancellationToken token) : TerminationCriterion
{
    public override bool ShouldStop(int generation, int evaluations, Population population) =>
        token.IsCancellationRequested;
}

file sealed class CompositeAnyTermination(TerminationCriterion[] criteria) : TerminationCriterion
{
    public override bool ShouldStop(int generation, int evaluations, Population population)
    {
        for (int i = 0; i < criteria.Length; i++)
        {
            if (criteria[i].ShouldStop(generation, evaluations, population))
                return true;
        }
        return false;
    }
}
