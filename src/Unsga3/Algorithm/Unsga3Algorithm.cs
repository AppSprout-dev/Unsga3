using Unsga3.Core;
using Unsga3.Operators.Crossover;
using Unsga3.Operators.Mutation;
using Unsga3.Operators.Selection;
using Unsga3.Operators.Survival;
using Unsga3.Results;
using Unsga3.Utilities;

namespace Unsga3.Algorithm;

/// <summary>
/// U-NSGA-III (Seada &amp; Deb): unified evolutionary optimizer for single-, multi-, and many-objective problems.
/// </summary>
public sealed class Unsga3Algorithm
{
    private readonly double[][] _referenceDirections;
    private readonly int _populationSize;
    private readonly ICrossover _crossover;
    private readonly IMutation _mutation;
    private readonly double? _mutationProbability;
    private readonly int? _seed;
    private readonly TournamentMode _tournamentMode;
    private readonly MatingPoolMode _matingPool;
    private readonly bool _eliminateDuplicates;

    /// <param name="referenceDirections">Das–Dennis (or custom) directions; one weight vector per niche.</param>
    /// <param name="populationSize">Defaults to the number of reference directions.</param>
    /// <param name="crossover">Defaults to SBX η=30.</param>
    /// <param name="mutation">Defaults to polynomial mutation η=20.</param>
    /// <param name="crossoverProbability">
    /// Probability of applying SBX to a parent pair when <paramref name="crossover"/> is null.
    /// Default 1.0, matching pymoo <c>SBX(prob=1.0)</c>. Seada &amp; Deb section 4 uses 0.9.
    /// </param>
    /// <param name="mutationProbability">Per-variable mutation probability; default 1/nVars at run time.</param>
    /// <param name="seed">Optional RNG seed for reproducibility.</param>
    /// <param name="tournamentMode">
    /// Mating tournament policy. Default <see cref="TournamentMode.RankNicheDistance"/>.
    /// Use <see cref="TournamentMode.PymooCompatible"/> for oracle runs.
    /// <see cref="TournamentMode.Algorithm2"/> keeps the second parent on a same-niche distance tie.
    /// </param>
    /// <param name="eliminateDuplicates">
    /// Drop offspring whose decision vector matches an existing parent or earlier offspring
    /// (pymoo <c>eliminate_duplicates=True</c>). Default true. The key is <c>G12</c>
    /// (12 significant digits), not 12 digits after the decimal. If mutation cannot
    /// produce a new key, attempts are capped and the remaining slots may be duplicates
    /// so the loop cannot hang.
    /// </param>
    /// <param name="matingPool">
    /// How parents are drawn. Default <see cref="MatingPoolMode.IndependentWithReplacement"/>
    /// (published ZDT1 Wilcoxon). <see cref="MatingPoolMode.TwoShuffledPasses"/> is the
    /// Seada &amp; Deb Algorithm 1 / pymoo 0.6.2 permutation tournament and is opt-in.
    /// </param>
    public Unsga3Algorithm(
        double[][] referenceDirections,
        int? populationSize = null,
        ICrossover? crossover = null,
        IMutation? mutation = null,
        double crossoverProbability = 1.0,
        double? mutationProbability = null,
        int? seed = null,
        TournamentMode tournamentMode = TournamentMode.RankNicheDistance,
        bool eliminateDuplicates = true,
        MatingPoolMode matingPool = MatingPoolMode.IndependentWithReplacement)
    {
        ArgumentNullException.ThrowIfNull(referenceDirections);
        if (referenceDirections.Length < 1)
            throw new ArgumentException("Need at least one reference direction.", nameof(referenceDirections));
        if (referenceDirections[0] is null || referenceDirections[0].Length < 1)
            throw new ArgumentException("Reference directions must be non-empty.", nameof(referenceDirections));

        int dim = referenceDirections[0].Length;
        var dirsCopy = new double[referenceDirections.Length][];
        for (int i = 0; i < referenceDirections.Length; i++)
        {
            var row = referenceDirections[i];
            if (row is null || row.Length != dim)
                throw new ArgumentException("All reference directions must be non-null and have the same dimension.", nameof(referenceDirections));
            dirsCopy[i] = (double[])row.Clone();
        }

        if (!double.IsFinite(crossoverProbability) || crossoverProbability < 0.0 || crossoverProbability > 1.0)
            throw new ArgumentOutOfRangeException(nameof(crossoverProbability));
        if (mutationProbability is double mp && (!double.IsFinite(mp) || mp < 0.0 || mp > 1.0))
            throw new ArgumentOutOfRangeException(nameof(mutationProbability));

        _referenceDirections = dirsCopy;
        _populationSize = populationSize ?? dirsCopy.Length;
        if (_populationSize < 2)
            throw new ArgumentOutOfRangeException(nameof(populationSize), "Population size must be at least 2.");

        _crossover = crossover ?? new SimulatedBinaryCrossover(distributionIndex: 30.0, probability: crossoverProbability);
        _mutation = mutation ?? new PolynomialMutation(distributionIndex: 20.0);
        _mutationProbability = mutationProbability;
        _seed = seed;
        _tournamentMode = tournamentMode;
        _matingPool = matingPool;
        _eliminateDuplicates = eliminateDuplicates;
    }

    /// <summary>
    /// Convenience: build single-layer Das–Dennis directions then construct the algorithm.
    /// Two-layer directions are <see cref="ReferenceDirections.TwoLayerDasDennis"/>, passed
    /// to the constructor; M≤3 oracles stay on this single-layer factory.
    /// One objective produces a single direction, so the default population size is 1.
    /// The constructor requires N ≥ 2, and <c>WithDasDennis(1, 1)</c> throws.
    /// Single-objective runs must pass <paramref name="populationSize"/> ≥ 2
    /// (Seada &amp; Deb recommend a multiple of four, and at least |H|).
    /// </summary>
    public static Unsga3Algorithm WithDasDennis(
        int numberOfObjectives,
        int partitions,
        int? populationSize = null,
        int? seed = null,
        TournamentMode tournamentMode = TournamentMode.RankNicheDistance,
        MatingPoolMode matingPool = MatingPoolMode.IndependentWithReplacement)
    {
        var dirs = ReferenceDirections.DasDennis(numberOfObjectives, partitions);
        return new Unsga3Algorithm(
            dirs,
            populationSize,
            seed: seed,
            tournamentMode: tournamentMode,
            matingPool: matingPool);
    }

    public OptimizationResult Run(IProblem problem, int maxGenerations) =>
        Run(problem, TerminationCriterion.MaxGenerations(maxGenerations));

    /// <summary>
    /// Run U-NSGA-III for <paramref name="maxGenerations"/> generations with execution options.
    /// </summary>
    public OptimizationResult Run(IProblem problem, int maxGenerations, RunOptions? options) =>
        Run(problem, TerminationCriterion.MaxGenerations(maxGenerations), initialPopulation: null, options: options);

    /// <summary>
    /// Run U-NSGA-III for <paramref name="maxGenerations"/> generations, optionally warm-starting
    /// from <paramref name="initialPopulation"/>.
    /// </summary>
    /// <param name="problem">Optimization problem to minimize.</param>
    /// <param name="maxGenerations">Number of evolutionary generations to execute.</param>
    /// <param name="initialPopulation">
    /// Optional seed individuals (decision variables only; re-evaluated). Used to inject a known
    /// feasible set (e.g. a domain-adapter warm-start or grid seed). When null or empty, a uniform
    /// random init is used. Extra seeds beyond <see cref="_populationSize"/> are truncated; fewer
    /// are pad-filled randomly.
    /// </param>
    public OptimizationResult Run(
        IProblem problem,
        int maxGenerations,
        IReadOnlyList<Individual>? initialPopulation) =>
        Run(problem, TerminationCriterion.MaxGenerations(maxGenerations), initialPopulation, options: null);

    public OptimizationResult Run(
        IProblem problem,
        TerminationCriterion termination) =>
        Run(problem, termination, initialPopulation: null, options: null);

    public OptimizationResult Run(
        IProblem problem,
        TerminationCriterion termination,
        IReadOnlyList<Individual>? initialPopulation) =>
        Run(problem, termination, initialPopulation, options: null);

    /// <summary>
    /// Run U-NSGA-III until <paramref name="termination"/> stops, with optional warm-start
    /// population and <see cref="RunOptions"/> (batch/parallel evaluation, progress, cancellation,
    /// and periodic checkpointing).
    /// </summary>
    public OptimizationResult Run(
        IProblem problem,
        TerminationCriterion termination,
        IReadOnlyList<Individual>? initialPopulation,
        RunOptions? options)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(termination);

        if (_referenceDirections[0].Length != problem.NumberOfObjectives)
            throw new ArgumentException(
                $"Reference directions have {_referenceDirections[0].Length} objectives, problem has {problem.NumberOfObjectives}.");

        var sw = System.Diagnostics.Stopwatch.StartNew();
        options?.CancellationToken.ThrowIfCancellationRequested();

        var rng = new RandomProvider(_seed);
        var refs = new ReferencePointManager(_referenceDirections);
        // One Normalization instance for the whole run so ideal / extreme points persist
        // across generations (pymoo HyperplaneNormalization). Survival reuses the same
        // instance so tournament prep and environmental selection stay consistent.
        var normalization = new Normalization(problem.NumberOfObjectives);
        var tournament = new TournamentSelection(_tournamentMode, _matingPool);
        var survival = new NondominatedSortingSurvival(refs, normalization);
        double mutProb = _mutationProbability ?? (1.0 / problem.NumberOfVariables);

        // --- initialize ---
        var population = CreateInitialPopulation(problem, _populationSize, rng, initialPopulation);
        int evaluations = EvaluateAll(problem, population, options);

        // Prepare ranks/niches for first selection.
        TournamentSelection.PrepareForSelection(population.Members, refs, normalization);

        int generation = 0;
        ReportProgressIfRequested(options, generation, evaluations, population, sw.Elapsed);
        EmitCheckpointIfDue(options, problem, _seed, generation, evaluations, population, normalization);

        return ExecuteGenerations(
            problem,
            termination,
            options,
            rng,
            refs,
            normalization,
            tournament,
            survival,
            mutProb,
            population,
            generation,
            evaluations,
            sw);
    }

    /// <summary>
    /// Resume an interrupted run deterministically from a serialized or captured
    /// <see cref="OptimizationCheckpoint"/>.
    /// </summary>
    public OptimizationResult RunFromCheckpoint(
        IProblem problem,
        TerminationCriterion termination,
        OptimizationCheckpoint checkpoint,
        RunOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(termination);
        ArgumentNullException.ThrowIfNull(checkpoint);
        checkpoint.Validate();

        if (_referenceDirections[0].Length != problem.NumberOfObjectives)
            throw new ArgumentException(
                $"Reference directions have {_referenceDirections[0].Length} objectives, problem has {problem.NumberOfObjectives}.");
        if (checkpoint.NumberOfVariables != problem.NumberOfVariables)
            throw new ArgumentException(
                $"Checkpoint has {checkpoint.NumberOfVariables} variables; problem expects {problem.NumberOfVariables}.",
                nameof(checkpoint));
        if (checkpoint.NumberOfObjectives != problem.NumberOfObjectives)
            throw new ArgumentException(
                $"Checkpoint has {checkpoint.NumberOfObjectives} objectives; problem expects {problem.NumberOfObjectives}.",
                nameof(checkpoint));
        if (checkpoint.NumberOfConstraints != problem.NumberOfConstraints)
            throw new ArgumentException(
                $"Checkpoint has {checkpoint.NumberOfConstraints} constraints; problem expects {problem.NumberOfConstraints}.",
                nameof(checkpoint));
        if (checkpoint.Population.Length != _populationSize)
            throw new ArgumentException(
                $"Checkpoint has {checkpoint.Population.Length} individuals; algorithm expects {_populationSize}.",
                nameof(checkpoint));

        var sw = System.Diagnostics.Stopwatch.StartNew();
        options?.CancellationToken.ThrowIfCancellationRequested();

        var rng = new RandomProvider(checkpoint.ResumeSeed);
        var refs = new ReferencePointManager(_referenceDirections);
        var normalization = new Normalization(problem.NumberOfObjectives);
        normalization.RestoreSnapshot(checkpoint.Normalization);
        var tournament = new TournamentSelection(_tournamentMode, _matingPool);
        var survival = new NondominatedSortingSurvival(refs, normalization);
        double mutProb = _mutationProbability ?? (1.0 / problem.NumberOfVariables);

        var population = new Population(_populationSize);
        for (int i = 0; i < checkpoint.Population.Length; i++)
        {
            var src = checkpoint.Population[i];
            var ind = new Individual(
                problem.NumberOfVariables,
                problem.NumberOfObjectives,
                problem.NumberOfConstraints);
            Array.Copy(src.Variables, ind.Variables, problem.NumberOfVariables);
            Array.Copy(src.Objectives, ind.Objectives, problem.NumberOfObjectives);
            Array.Copy(src.Constraints, ind.Constraints, problem.NumberOfConstraints);
            ind.RefreshConstraintViolation();
            ind.Evaluated = src.Evaluated;
            population.Add(ind);
        }

        TournamentSelection.PrepareForSelection(population.Members, refs, normalization);

        return ExecuteGenerations(
            problem,
            termination,
            options,
            rng,
            refs,
            normalization,
            tournament,
            survival,
            mutProb,
            population,
            checkpoint.Generation,
            checkpoint.Evaluations,
            sw);
    }

    private OptimizationResult ExecuteGenerations(
        IProblem problem,
        TerminationCriterion termination,
        RunOptions? options,
        RandomProvider rng,
        ReferencePointManager refs,
        Normalization normalization,
        TournamentSelection tournament,
        NondominatedSortingSurvival survival,
        double mutProb,
        Population population,
        int generation,
        int evaluations,
        System.Diagnostics.Stopwatch sw)
    {
        while (!termination.ShouldStop(generation, evaluations, population))
        {
            options?.CancellationToken.ThrowIfCancellationRequested();

            // Parents via U-NSGA-III niching tournament.
            var parents = tournament.SelectParents(population.Members, _populationSize, rng);

            // Variation → offspring (optionally de-duplicated vs parents + siblings).
            var offspring = CreateOffspring(problem, population.Members, parents, rng, mutProb);

            evaluations += EvaluateAll(problem, offspring, options);

            // Environmental selection on R = P ∪ Q.
            var combined = new List<Individual>(population.Count + offspring.Count);
            combined.AddRange(population.Members);
            combined.AddRange(offspring);
            var next = survival.Select(combined, _populationSize, rng);

            population = new Population(next);
            // pymoo keeps the niche ids written during survival. This call normalizes the
            // survivors again and overwrites AssociatedReference before the next mating.
            TournamentSelection.PrepareForSelection(population.Members, refs, normalization);
            generation++;

            ReportProgressIfRequested(options, generation, evaluations, population, sw.Elapsed);
            EmitCheckpointIfDue(options, problem, _seed, generation, evaluations, population, normalization);
        }

        return new OptimizationResult(population.Members.ToList(), generation, evaluations);
    }

    private static void ReportProgressIfRequested(
        RunOptions? options,
        int generation,
        int evaluations,
        Population population,
        TimeSpan elapsed)
    {
        var progress = options?.Progress;
        if (progress is null)
            return;

        var members = population.Members;
        int feasibleCount = 0;
        for (int i = 0; i < members.Count; i++)
        {
            if (members[i].IsFeasible)
                feasibleCount++;
        }

        int ndCount = 0;
        if (members.Count > 0)
        {
            var fronts = NonDominatedSort.SortReadOnly(members);
            if (fronts.Count > 0)
            {
                var first = fronts[0];
                if (feasibleCount > 0)
                {
                    for (int i = 0; i < first.Count; i++)
                    {
                        if (members[first[i]].IsFeasible)
                            ndCount++;
                    }
                }
                else
                {
                    ndCount = first.Count;
                }
            }
        }

        progress.Report(new GenerationReport(generation, evaluations, ndCount, feasibleCount, elapsed));
    }

    private static void EmitCheckpointIfDue(
        RunOptions? options,
        IProblem problem,
        int? seed,
        int generation,
        int evaluations,
        Population population,
        Normalization normalization)
    {
        var callback = options?.OnCheckpoint;
        int interval = options?.CheckpointInterval ?? 0;
        if (callback is null || interval <= 0 || generation % interval != 0)
            return;

        var members = population.Members;
        var ckptPop = new CheckpointIndividual[members.Count];
        for (int i = 0; i < members.Count; i++)
        {
            var m = members[i];
            ckptPop[i] = new CheckpointIndividual(
                (double[])m.Variables.Clone(),
                (double[])m.Objectives.Clone(),
                (double[])m.Constraints.Clone(),
                m.Evaluated);
        }

        int resumeSeed = DeriveResumeSeed(seed, generation, evaluations, members);
        var ckpt = new OptimizationCheckpoint(
            OptimizationCheckpoint.CurrentSchemaVersion,
            generation,
            evaluations,
            resumeSeed,
            problem.NumberOfVariables,
            problem.NumberOfObjectives,
            problem.NumberOfConstraints,
            ckptPop,
            normalization.CaptureSnapshot());
        callback(ckpt);
    }

    private static int DeriveResumeSeed(int? seed, int generation, int evaluations, IReadOnlyList<Individual> members)
    {
        unchecked
        {
            uint hash = 2166136261u;
            hash = Mix(hash, (uint)(seed ?? 0));
            hash = Mix(hash, (uint)generation);
            hash = Mix(hash, (uint)evaluations);
            for (int i = 0; i < members.Count; i++)
            {
                var vars = members[i].Variables;
                for (int j = 0; j < vars.Length; j++)
                {
                    long bits = BitConverter.DoubleToInt64Bits(vars[j]);
                    hash = Mix(hash, (uint)bits);
                    hash = Mix(hash, (uint)(bits >> 32));
                }
            }
            return (int)(hash & 0x7FFFFFFFu);
        }

        static uint Mix(uint h, uint v)
        {
            h ^= v;
            return h * 16777619u;
        }
    }

    internal List<Individual> CreateOffspring(
        IProblem problem,
        IReadOnlyList<Individual> currentPop,
        IReadOnlyList<Individual> parents,
        RandomProvider rng,
        double mutProb)
    {
        var offspring = new List<Individual>(_populationSize);
        // Hash of decision vectors already present (parents + accepted offspring).
        HashSet<string>? seen = null;
        if (_eliminateDuplicates)
        {
            seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < currentPop.Count; i++)
                seen.Add(DecisionKey(currentPop[i].Variables));
        }

        int safety = 0;
        int maxAttempts = _populationSize * 40;
        int pair = 0;
        while (offspring.Count < _populationSize && safety < maxAttempts)
        {
            safety++;
            // Even N: (0,1), (2,3), … then wrap to (0,1). That sequence is what the
            // published even populations (ZDT1 52, DTLZ2 92) already used. Odd N used
            // to wrap before reading the last index, so parents[N-1] never entered SBX.
            (int left, int right, int next) = AdvanceMatingPair(pair, parents.Count);
            pair = next;
            var (c1, c2) = _crossover.Crossover(parents[left], parents[right], problem, rng);
            _mutation.Mutate(c1, problem, rng, mutProb);
            _mutation.Mutate(c2, problem, rng, mutProb);

            TryAddOffspring(offspring, c1, seen);
            if (offspring.Count < _populationSize)
                TryAddOffspring(offspring, c2, seen);
        }

        // Mutation that cannot change x used to spin here: a duplicate was accepted
        // only when one slot remained, and nothing incremented when two or more remained.
        int fallbackAttempts = 0;
        int fallbackCap = Math.Max(_populationSize * 20, 1);
        while (offspring.Count < _populationSize && fallbackAttempts < fallbackCap)
        {
            fallbackAttempts++;
            var extra = parents[rng.Next(parents.Count)].Clone();
            _mutation.Mutate(extra, problem, rng, mutProb);
            if (seen is null || seen.Add(DecisionKey(extra.Variables)))
                offspring.Add(extra);
        }

        // Last resort: accept duplicates so elimination cannot hang.
        while (offspring.Count < _populationSize)
        {
            var extra = parents[rng.Next(parents.Count)].Clone();
            _mutation.Mutate(extra, problem, rng, mutProb);
            offspring.Add(extra);
        }

        return offspring;
    }

    /// <summary>
    /// Next SBX pair and the cursor after it.
    /// Even <paramref name="parentCount"/> yields consecutive pairs and wraps from
    /// <c>parentCount</c> back to <c>(0, 1)</c> with no extra draw.
    /// Odd counts pair the leftover last parent with parent 0, then restart at 0.
    /// </summary>
    internal static (int Left, int Right, int Next) AdvanceMatingPair(int pair, int parentCount)
    {
        if (parentCount < 2)
            throw new ArgumentOutOfRangeException(nameof(parentCount), "Need at least two parents to cross.");

        if (pair >= parentCount)
            pair = 0;

        if (pair + 1 < parentCount)
            return (pair, pair + 1, pair + 2);

        return (pair, 0, 0);
    }

    private static void TryAddOffspring(List<Individual> offspring, Individual child, HashSet<string>? seen)
    {
        if (seen is null)
        {
            offspring.Add(child);
            return;
        }
        if (seen.Add(DecisionKey(child.Variables)))
            offspring.Add(child);
    }

    /// <summary>
    /// Decision-vector key for duplicate elimination. <c>G12</c> is 12 significant digits,
    /// not 12 digits after the decimal point. Negative zero is normalized to <c>0</c>.
    /// </summary>
    internal static string DecisionKey(double[] x)
    {
        var sb = new System.Text.StringBuilder(x.Length * 18);
        for (int i = 0; i < x.Length; i++)
        {
            if (i > 0) sb.Append('|');
            double v = x[i] == 0.0 ? 0.0 : x[i];
            sb.Append(v.ToString("G12", System.Globalization.CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }

    private static Population CreateInitialPopulation(
        IProblem problem,
        int size,
        RandomProvider rng,
        IReadOnlyList<Individual>? seed = null)
    {
        var pop = new Population(size);
        int nVar = problem.NumberOfVariables;
        int nObj = problem.NumberOfObjectives;
        int nCon = problem.NumberOfConstraints;

        if (seed is { Count: > 0 })
        {
            int nTake = Math.Min(size, seed.Count);
            for (int i = 0; i < nTake; i++)
            {
                var src = seed[i];
                if (src is null)
                    throw new ArgumentException($"Seed individual {i} is null.", nameof(seed));
                if (src.Variables.Length != nVar)
                    throw new ArgumentException(
                        $"Seed individual {i} has {src.Variables.Length} variables; problem expects {nVar}.",
                        nameof(seed));
                var ind = new Individual(nVar, nObj, nCon);
                Array.Copy(src.Variables, ind.Variables, nVar);
                // Clamp into bounds (categorical genes already live in [0,1]).
                for (int j = 0; j < nVar; j++)
                {
                    (double lo, double hi) = problem.Bounds[j];
                    double v = ind.Variables[j];
                    if (!double.IsFinite(v))
                        throw new ArgumentException(
                            $"Seed individual {i} variable {j} must be finite.",
                            nameof(seed));
                    if (v < lo) v = lo;
                    if (v > hi) v = hi;
                    ind.Variables[j] = v;
                }
                pop.Add(ind);
            }
        }

        while (pop.Count < size)
        {
            var ind = new Individual(nVar, nObj, nCon);
            for (int j = 0; j < nVar; j++)
            {
                (double lo, double hi) = problem.Bounds[j];
                ind.Variables[j] = rng.NextDouble(lo, hi);
            }
            pop.Add(ind);
        }
        return pop;
    }

    private static int EvaluateAll(IProblem problem, Population population, RunOptions? options) =>
        EvaluateAll(problem, population.Members, options);

    private static int EvaluateAll(IProblem problem, IReadOnlyList<Individual> individuals, RunOptions? options)
    {
        options?.CancellationToken.ThrowIfCancellationRequested();
        int count = individuals.Count;
        if (count == 0)
            return 0;

        if (problem is IBatchProblem batch)
        {
            batch.EvaluateBatch(individuals);
            for (int i = 0; i < count; i++)
            {
                var ind = individuals[i];
                ind.RefreshConstraintViolation();
                ind.Evaluated = true;
            }
            return count;
        }

        if (options?.EnableParallelEvaluation == true)
        {
            var parallelOptions = new ParallelOptions
            {
                CancellationToken = options.CancellationToken,
                MaxDegreeOfParallelism = options.MaxDegreeOfParallelism ?? -1,
            };
            Parallel.For(0, count, parallelOptions, i =>
            {
                var ind = individuals[i];
                problem.Evaluate(ind);
                ind.RefreshConstraintViolation();
                ind.Evaluated = true;
            });
            return count;
        }

        for (int i = 0; i < count; i++)
        {
            var ind = individuals[i];
            problem.Evaluate(ind);
            ind.RefreshConstraintViolation();
            ind.Evaluated = true;
        }
        return count;
    }
}
