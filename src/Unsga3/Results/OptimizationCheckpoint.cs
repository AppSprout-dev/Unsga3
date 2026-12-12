using System.Text.Json;
using System.Text.Json.Serialization;

namespace Unsga3.Results;

/// <summary>Serialized individual state inside an <see cref="OptimizationCheckpoint"/>.</summary>
public sealed record CheckpointIndividual(
    double[] Variables,
    double[] Objectives,
    double[] Constraints,
    bool Evaluated);

/// <summary>Serialized persistent hyperplane state inside an <see cref="OptimizationCheckpoint"/>.</summary>
public sealed record NormalizationSnapshot(
    double[] IdealPoint,
    double[] WorstPoint,
    double[] NadirPoint,
    double[][]? ExtremePoints,
    bool HasFeasibleHistory);

/// <summary>
/// JSON-serializable snapshot allowing an interrupted <see cref="Algorithm.Unsga3Algorithm"/>
/// run to resume deterministically via <see cref="Algorithm.Unsga3Algorithm.RunFromCheckpoint"/>.
/// </summary>
public sealed record OptimizationCheckpoint(
    int SchemaVersion,
    int Generation,
    int Evaluations,
    int ResumeSeed,
    int NumberOfVariables,
    int NumberOfObjectives,
    int NumberOfConstraints,
    CheckpointIndividual[] Population,
    NormalizationSnapshot Normalization)
{
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    private static readonly JsonSerializerOptions IndentedSerializerOptions = new()
    {
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        WriteIndented = true,
    };

    /// <summary>Serialize this checkpoint to JSON (preserving Infinity / NaN literals).</summary>
    public string ToJson(bool writeIndented = false) =>
        JsonSerializer.Serialize(this, writeIndented ? IndentedSerializerOptions : SerializerOptions);

    /// <summary>Deserialize and structurally validate a checkpoint JSON string.</summary>
    public static OptimizationCheckpoint FromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        var ckpt = JsonSerializer.Deserialize<OptimizationCheckpoint>(json, SerializerOptions)
            ?? throw new InvalidDataException("Checkpoint JSON deserialized to null.");
        ckpt.Validate();
        return ckpt;
    }

    internal void Validate()
    {
        if (SchemaVersion != CurrentSchemaVersion)
            throw new InvalidDataException($"Unsupported checkpoint SchemaVersion {SchemaVersion} (expected {CurrentSchemaVersion}).");
        if (Generation < 0)
            throw new InvalidDataException($"Checkpoint Generation must be non-negative, got {Generation}.");
        if (Evaluations < 0)
            throw new InvalidDataException($"Checkpoint Evaluations must be non-negative, got {Evaluations}.");
        if (NumberOfVariables < 1 || NumberOfObjectives < 1 || NumberOfConstraints < 0)
            throw new InvalidDataException("Checkpoint problem dimensions are invalid.");
        if (Population is null || Population.Length < 2)
            throw new InvalidDataException("Checkpoint Population must contain at least 2 individuals.");

        for (int i = 0; i < Population.Length; i++)
        {
            var ind = Population[i]
                ?? throw new InvalidDataException($"Checkpoint Population[{i}] is null.");
            if (ind.Variables is null || ind.Variables.Length != NumberOfVariables)
                throw new InvalidDataException($"Checkpoint Population[{i}].Variables length mismatch.");
            if (ind.Objectives is null || ind.Objectives.Length != NumberOfObjectives)
                throw new InvalidDataException($"Checkpoint Population[{i}].Objectives length mismatch.");
            if (ind.Constraints is null || ind.Constraints.Length != NumberOfConstraints)
                throw new InvalidDataException($"Checkpoint Population[{i}].Constraints length mismatch.");
        }

        if (Normalization is null)
            throw new InvalidDataException("Checkpoint Normalization snapshot is null.");
        if (Normalization.IdealPoint is null || Normalization.IdealPoint.Length != NumberOfObjectives
            || Normalization.WorstPoint is null || Normalization.WorstPoint.Length != NumberOfObjectives
            || Normalization.NadirPoint is null || Normalization.NadirPoint.Length != NumberOfObjectives)
        {
            throw new InvalidDataException("Checkpoint Normalization array lengths do not match NumberOfObjectives.");
        }

        if (Normalization.ExtremePoints is not null)
        {
            if (Normalization.ExtremePoints.Length != NumberOfObjectives)
                throw new InvalidDataException("Checkpoint Normalization.ExtremePoints length mismatch.");
            for (int i = 0; i < Normalization.ExtremePoints.Length; i++)
            {
                if (Normalization.ExtremePoints[i] is null || Normalization.ExtremePoints[i].Length != NumberOfObjectives)
                    throw new InvalidDataException($"Checkpoint Normalization.ExtremePoints[{i}] length mismatch.");
            }
        }
    }
}
