using System.Text.Json;
using Unsga3.Algorithm;
using Unsga3.Core;
using Unsga3.Problems;
using Unsga3.Results;
using Unsga3.Utilities;

namespace Unsga3.Tests.Unit;

/// <summary>
/// Unit tests for batch/parallel evaluation, cancellation, progress reporting, and JSON checkpoints.
/// </summary>
public class ErgonomicsTests
{
    private sealed class RecordingProgress : IProgress<GenerationReport>
    {
        public List<GenerationReport> Reports { get; } = new();
        public void Report(GenerationReport value) => Reports.Add(value);
    }

    private sealed class BatchZdt1Problem : IBatchProblem
    {
        private readonly Zdt1Problem _inner = new();
        public int BatchCallCount { get; private set; }
        public List<int> BatchSizes { get; } = new();

        public int NumberOfVariables => _inner.NumberOfVariables;
        public int NumberOfObjectives => _inner.NumberOfObjectives;
        public int NumberOfConstraints => _inner.NumberOfConstraints;
        public (double Lower, double Upper)[] Bounds => _inner.Bounds;

        public void Evaluate(Individual individual) => _inner.Evaluate(individual);

        public void EvaluateBatch(IReadOnlyList<Individual> individuals)
        {
            BatchCallCount++;
            BatchSizes.Add(individuals.Count);
            foreach (var ind in individuals)
                _inner.Evaluate(ind);
        }
    }

    private sealed class CountingCancelProblem : IProblem
    {
        private readonly Zdt1Problem _inner = new();
        private readonly CancellationTokenSource _cts;
        private readonly int _cancelAfterEvals;
        private int _evals;

        public CountingCancelProblem(CancellationTokenSource cts, int cancelAfterEvals)
        {
            _cts = cts;
            _cancelAfterEvals = cancelAfterEvals;
        }

        public int NumberOfVariables => _inner.NumberOfVariables;
        public int NumberOfObjectives => _inner.NumberOfObjectives;
        public int NumberOfConstraints => _inner.NumberOfConstraints;
        public (double Lower, double Upper)[] Bounds => _inner.Bounds;

        public void Evaluate(Individual individual)
        {
            _inner.Evaluate(individual);
            if (Interlocked.Increment(ref _evals) >= _cancelAfterEvals)
                _cts.Cancel();
        }
    }

    private sealed class AlwaysInfeasibleProblem : IProblem
    {
        public int NumberOfVariables => 2;
        public int NumberOfObjectives => 2;
        public int NumberOfConstraints => 1;
        public (double Lower, double Upper)[] Bounds => new[] { (0.0, 1.0), (0.0, 1.0) };

        public void Evaluate(Individual individual)
        {
            individual.Objectives[0] = individual.Variables[0];
            individual.Objectives[1] = 1.0 - individual.Variables[1];
            individual.Constraints[0] = 2.5 + individual.Variables[0];
        }
    }

    [Fact]
    public void Parallel_evaluation_is_bit_identical_to_sequential_on_Zdt1_and_Dtlz2()
    {
        var dirs2 = ReferenceDirections.DasDennis(2, 12);
        var zdt1 = new Zdt1Problem();
        var seq1 = new Unsga3Algorithm(dirs2, populationSize: 40, seed: 42).Run(zdt1, 25);
        var par1 = new Unsga3Algorithm(dirs2, populationSize: 40, seed: 42).Run(
            zdt1,
            25,
            new RunOptions { EnableParallelEvaluation = true, MaxDegreeOfParallelism = 4 });
        AssertPopulationsBitIdentical(seq1, par1);

        var dirs3 = ReferenceDirections.DasDennis(3, 6);
        var dtlz2 = new Dtlz2Problem(nObjectives: 3, k: 10);
        var seq3 = new Unsga3Algorithm(dirs3, populationSize: 40, seed: 19).Run(dtlz2, 20);
        var par3 = new Unsga3Algorithm(dirs3, populationSize: 40, seed: 19).Run(
            dtlz2,
            20,
            new RunOptions { EnableParallelEvaluation = true, MaxDegreeOfParallelism = 4 });
        AssertPopulationsBitIdentical(seq3, par3);
    }

    [Fact]
    public void Batch_problem_is_called_once_per_generation_and_matches_scalar()
    {
        var dirs = ReferenceDirections.DasDennis(2, 12);
        int popSize = 36;
        int gens = 15;

        var scalar = new Unsga3Algorithm(dirs, populationSize: popSize, seed: 7)
            .Run(new Zdt1Problem(), gens);

        var batchProblem = new BatchZdt1Problem();
        var batch = new Unsga3Algorithm(dirs, populationSize: popSize, seed: 7)
            .Run(batchProblem, gens);

        Assert.Equal(gens + 1, batchProblem.BatchCallCount);
        Assert.All(batchProblem.BatchSizes, s => Assert.Equal(popSize, s));
        Assert.All(batch.FinalPopulation, ind => Assert.True(ind.Evaluated));
        AssertPopulationsBitIdentical(scalar, batch);
    }

    [Fact]
    public void Progress_and_checkpoint_callbacks_do_not_alter_baseline_trajectory()
    {
        var dirs = ReferenceDirections.DasDennis(3, 4);
        var problem = new C1Dtlz1Problem(nObjectives: 3, k: 5);
        int gens = 12;

        var baseline = new Unsga3Algorithm(dirs, populationSize: 20, seed: 11).Run(problem, gens);

        var progress = new RecordingProgress();
        var checkpoints = new List<OptimizationCheckpoint>();
        var withHooks = new Unsga3Algorithm(dirs, populationSize: 20, seed: 11).Run(
            problem,
            gens,
            new RunOptions
            {
                Progress = progress,
                CheckpointInterval = 4,
                OnCheckpoint = checkpoints.Add,
            });

        AssertPopulationsBitIdentical(baseline, withHooks);

        Assert.Equal(gens + 1, progress.Reports.Count);
        for (int g = 0; g <= gens; g++)
        {
            Assert.Equal(g, progress.Reports[g].Generation);
            Assert.Equal((g + 1) * 20, progress.Reports[g].Evaluations);
            Assert.True(progress.Reports[g].NonDominatedCount >= 1);
            if (g > 0)
                Assert.True(progress.Reports[g].Elapsed >= progress.Reports[g - 1].Elapsed);
        }

        // Emitted at generation 0, 4, 8, 12.
        Assert.Equal(new[] { 0, 4, 8, 12 }, checkpoints.Select(c => c.Generation).ToArray());
    }

    [Fact]
    public void Cancellation_throws_mid_run_and_termination_criterion_stops_gracefully()
    {
        var dirs = ReferenceDirections.DasDennis(2, 10);
        using var ctsThrow = new CancellationTokenSource();
        var problemThrow = new CountingCancelProblem(ctsThrow, cancelAfterEvals: 60);

        Assert.ThrowsAny<OperationCanceledException>(() =>
            new Unsga3Algorithm(dirs, populationSize: 20, seed: 3).Run(
                problemThrow,
                maxGenerations: 50,
                new RunOptions { CancellationToken = ctsThrow.Token }));

        using var ctsGraceful = new CancellationTokenSource();
        var problemGraceful = new CountingCancelProblem(ctsGraceful, cancelAfterEvals: 65);
        var stop = TerminationCriterion.Any(
            TerminationCriterion.MaxGenerations(50),
            TerminationCriterion.FromCancellationToken(ctsGraceful.Token));

        var partial = new Unsga3Algorithm(dirs, populationSize: 20, seed: 3).Run(problemGraceful, stop);
        Assert.InRange(partial.GenerationsExecuted, 3, 10);
        Assert.Equal(20, partial.FinalPopulation.Count);
    }

    [Fact]
    public void Checkpoint_json_roundtrip_handles_infinity_and_resumes_deterministically()
    {
        var dirs = ReferenceDirections.DasDennis(2, 6);

        // 1) All-infeasible problem: Initial IdealPoint holds +Infinity and WorstPoint holds -Infinity.
        OptimizationCheckpoint? infCkpt = null;
        new Unsga3Algorithm(dirs, populationSize: 12, seed: 5).Run(
            new AlwaysInfeasibleProblem(),
            maxGenerations: 2,
            new RunOptions { CheckpointInterval = 2, OnCheckpoint = c => infCkpt = c });

        Assert.NotNull(infCkpt);
        string infJson = infCkpt!.ToJson(writeIndented: true);
        var restoredInf = OptimizationCheckpoint.FromJson(infJson);
        Assert.True(double.IsPositiveInfinity(restoredInf.Normalization.IdealPoint[0]));
        Assert.True(double.IsNegativeInfinity(restoredInf.Normalization.WorstPoint[0]));
        Assert.False(restoredInf.Normalization.HasFeasibleHistory);

        // 2) Normal feasible problem: JSON serialize -> deserialize -> repeated RunFromCheckpoint must match identically.
        var problem = new Zdt1Problem();
        OptimizationCheckpoint? midCkpt = null;
        new Unsga3Algorithm(dirs, populationSize: 24, seed: 13).Run(
            problem,
            maxGenerations: 10,
            new RunOptions { CheckpointInterval = 10, OnCheckpoint = c => midCkpt = c });

        Assert.NotNull(midCkpt);
        string midJson = midCkpt!.ToJson();
        var ckptA = OptimizationCheckpoint.FromJson(midJson);
        var ckptB = OptimizationCheckpoint.FromJson(midJson);
        Assert.Equal(10, ckptA.Generation);
        Assert.Equal(11 * 24, ckptA.Evaluations);

        var resAProgress = new RecordingProgress();
        var resA = new Unsga3Algorithm(dirs, populationSize: 24, seed: 999).RunFromCheckpoint(
            problem,
            TerminationCriterion.MaxGenerations(25),
            ckptA,
            new RunOptions { Progress = resAProgress });

        var resB = new Unsga3Algorithm(dirs, populationSize: 24, seed: 123).RunFromCheckpoint(
            problem,
            TerminationCriterion.MaxGenerations(25),
            ckptB);

        Assert.Equal(25, resA.GenerationsExecuted);
        Assert.Equal(26 * 24, resA.Evaluations);
        Assert.Equal(Enumerable.Range(11, 15).ToArray(), resAProgress.Reports.Select(r => r.Generation).ToArray());
        AssertPopulationsBitIdentical(resA, resB);
    }

    [Fact]
    public void Options_and_checkpoint_validation_reject_invalid_inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RunOptions { MaxDegreeOfParallelism = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new RunOptions { CheckpointInterval = -1 });
        Assert.Throws<ArgumentException>(() => TerminationCriterion.Any());

        var dirs = ReferenceDirections.DasDennis(2, 6);
        OptimizationCheckpoint? ckpt = null;
        new Unsga3Algorithm(dirs, populationSize: 12, seed: 1).Run(
            new Zdt1Problem(),
            maxGenerations: 1,
            new RunOptions { CheckpointInterval = 1, OnCheckpoint = c => ckpt = c });

        Assert.NotNull(ckpt);
        var badSchema = ckpt! with { SchemaVersion = 99 };
        Assert.Throws<InvalidDataException>(() => OptimizationCheckpoint.FromJson(badSchema.ToJson()));

        // Wrong variable dimension on resume fails cleanly.
        Assert.Throws<ArgumentException>(() =>
            new Unsga3Algorithm(dirs, populationSize: 12, seed: 1).RunFromCheckpoint(
                new Zdt1Problem(nVariables: 10),
                TerminationCriterion.MaxGenerations(5),
                ckpt!));

        // Wrong population size on resume fails cleanly.
        Assert.Throws<ArgumentException>(() =>
            new Unsga3Algorithm(dirs, populationSize: 14, seed: 1).RunFromCheckpoint(
                new Zdt1Problem(),
                TerminationCriterion.MaxGenerations(5),
                ckpt!));
    }

    private static void AssertPopulationsBitIdentical(OptimizationResult expected, OptimizationResult actual)
    {
        Assert.Equal(expected.GenerationsExecuted, actual.GenerationsExecuted);
        Assert.Equal(expected.Evaluations, actual.Evaluations);
        Assert.Equal(expected.FinalPopulation.Count, actual.FinalPopulation.Count);
        for (int i = 0; i < expected.FinalPopulation.Count; i++)
        {
            Assert.Equal(expected.FinalPopulation[i].Variables, actual.FinalPopulation[i].Variables);
            Assert.Equal(expected.FinalPopulation[i].Objectives, actual.FinalPopulation[i].Objectives);
            Assert.Equal(expected.FinalPopulation[i].Constraints, actual.FinalPopulation[i].Constraints);
            Assert.Equal(expected.FinalPopulation[i].ConstraintViolation, actual.FinalPopulation[i].ConstraintViolation);
        }
    }
}
