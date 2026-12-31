using System.Text.Json;
using Unsga3.Core;

namespace Unsga3.Tools.NdsBench;

internal static class GoldenVerifier
{
    public static int VerifyDirectory(string casesDir, string goldensDir, int? requiredCount, TextWriter error, TextWriter output)
    {
        string[] cases = Directory.GetFiles(casesDir, "*.nds");
        string[] goldens = Directory.GetFiles(goldensDir, "*.json");
        Array.Sort(cases, StringComparer.Ordinal);

        if (requiredCount is int expected && (cases.Length != expected || goldens.Length != expected))
        {
            error.WriteLine($"count check failed: cases={cases.Length} goldens={goldens.Length}");
            return 1;
        }

        foreach (string casePath in cases)
        {
            NdsFixture fixture = NdsFixture.Load(casePath);
            string jsonName = fixture.Stem + ".json";
            string jsonPath = Path.Combine(goldensDir, jsonName);
            if (!File.Exists(jsonPath))
            {
                error.WriteLine($"missing golden {jsonName}");
                return 1;
            }

            List<List<int>> expectedFronts;
            try
            {
                expectedFronts = ParseFrontsJson(jsonPath);
            }
            catch (Exception ex) when (ex is InvalidDataException or JsonException)
            {
                error.WriteLine($"{jsonName}: {ex.Message}");
                return 1;
            }

            List<List<int>> actualFronts = NonDominatedSort.Sort(fixture.BuildPopulation());
            string? mismatch = CompareFronts(fixture.Stem, actualFronts, expectedFronts);
            if (mismatch is not null)
            {
                error.WriteLine(mismatch);
                return 1;
            }
        }

        output.WriteLine($"verified {cases.Length} fixtures by recomputing NonDominatedSort.Sort");
        return 0;
    }

    internal static string? CompareFronts(string stem, List<List<int>> actual, List<List<int>> expected)
    {
        if (actual.Count != expected.Count)
            return $"{stem}: front count {actual.Count} != golden {expected.Count}";

        for (int i = 0; i < actual.Count; i++)
        {
            if (actual[i].Count != expected[i].Count)
                return $"{stem}: front {i} length {actual[i].Count} != golden {expected[i].Count}";
            for (int j = 0; j < actual[i].Count; j++)
            {
                if (actual[i][j] != expected[i][j])
                    return $"{stem}: front {i} index {j} is {actual[i][j]}, golden has {expected[i][j]}";
            }
        }

        return null;
    }

    internal static List<List<int>> ParseFrontsJson(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"{PublicName.Of(path)}: root must be an array of fronts.");

        var fronts = new List<List<int>>();
        foreach (JsonElement frontEl in doc.RootElement.EnumerateArray())
        {
            if (frontEl.ValueKind != JsonValueKind.Array)
                throw new InvalidDataException($"{PublicName.Of(path)}: each front must be an array of indices.");
            var front = new List<int>();
            foreach (JsonElement idxEl in frontEl.EnumerateArray())
            {
                if (idxEl.ValueKind != JsonValueKind.Number || !idxEl.TryGetInt32(out int idx))
                    throw new InvalidDataException($"{PublicName.Of(path)}: front entries must be integers.");
                front.Add(idx);
            }
            fronts.Add(front);
        }

        return fronts;
    }
}
