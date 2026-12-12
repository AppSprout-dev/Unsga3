using Unsga3.Results;

namespace Unsga3.Algorithm;

/// <summary>
/// Optional execution settings for <see cref="Unsga3Algorithm.Run(Core.IProblem, int, RunOptions?)"/>
/// and <see cref="Unsga3Algorithm.RunFromCheckpoint"/>: parallel evaluation, progress updates,
/// cancellation, and periodic checkpointing.
/// </summary>
public sealed class RunOptions
{
    private readonly int? _maxDegreeOfParallelism;
    private readonly int _checkpointInterval;

    /// <summary>
    /// Evaluate non-batch <see cref="Core.IProblem"/> instances in parallel via <c>Parallel.For</c>.
    /// Problem <see cref="Core.IProblem.Evaluate"/> implementations must be thread-safe when enabled.
    /// Ignored when the problem implements <see cref="Core.IBatchProblem"/> (batch evaluation is used).
    /// Default is <c>false</c>.
    /// </summary>
    public bool EnableParallelEvaluation { get; init; }

    /// <summary>Optional cap on parallel worker count when <see cref="EnableParallelEvaluation"/> is <c>true</c>.</summary>
    public int? MaxDegreeOfParallelism
    {
        get => _maxDegreeOfParallelism;
        init
        {
            if (value is int d && d < 1)
                throw new ArgumentOutOfRangeException(nameof(MaxDegreeOfParallelism), "Must be at least 1 when specified.");
            _maxDegreeOfParallelism = value;
        }
    }

    /// <summary>Optional progress receiver called at generation 0 (after init) and after each generation.</summary>
    public IProgress<GenerationReport>? Progress { get; init; }

    /// <summary>Optional cancellation token checked before evaluations and at each generation boundary.</summary>
    public CancellationToken CancellationToken { get; init; }

    /// <summary>
    /// Optional callback invoked every <see cref="CheckpointInterval"/> completed generations
    /// (requires <see cref="CheckpointInterval"/> &gt; 0).
    /// </summary>
    public Action<OptimizationCheckpoint>? OnCheckpoint { get; init; }

    /// <summary>
    /// Generation cadence for <see cref="OnCheckpoint"/> (0 disables automatic checkpoint callbacks).
    /// </summary>
    public int CheckpointInterval
    {
        get => _checkpointInterval;
        init
        {
            if (value < 0)
                throw new ArgumentOutOfRangeException(nameof(CheckpointInterval), "Checkpoint interval cannot be negative.");
            _checkpointInterval = value;
        }
    }
}
