using System.Globalization;
using System.Reflection;
using Unsga3.Algorithm;

namespace Unsga3.Tools.NdsBench;

/// <summary>
/// nds-fixture v1 reader. Spec: AppSprout-dev/unsga3-blood fixtures/README.md
/// at 9609f93. Tokens are IEEE-754 binary64.
/// </summary>
internal sealed class NdsFixture
{
    private static readonly PropertyInfo ConstraintViolationProperty =
        typeof(Individual).GetProperty(nameof(Individual.ConstraintViolation))
        ?? throw new InvalidOperationException("Individual.ConstraintViolation is missing.");

    public required string Stem { get; init; }
    public required int N { get; init; }
    public required int M { get; init; }
    public required double[][] Objectives { get; init; }
    public required double[] ConstraintViolations { get; init; }

    public static NdsFixture Load(string path)
    {
        string stem = Path.GetFileNameWithoutExtension(path);
        string text = File.ReadAllText(path);
        var dataLines = new List<(int LineNumber, string Line)>();
        string[] rawLines = text.Split('\n');
        for (int i = 0; i < rawLines.Length; i++)
        {
            string line = rawLines[i].TrimEnd('\r');
            if (IsIgnored(line))
                continue;
            dataLines.Add((i + 1, line));
        }

        if (dataLines.Count < 2)
            throw new InvalidDataException($"{path}: expected n and m header lines.");

        int n = ParseHeader(path, dataLines[0], "n");
        int m = ParseHeader(path, dataLines[1], "m");
        if (n < 0)
            throw new InvalidDataException($"{path}: n must be >= 0.");
        if (m < 0)
            throw new InvalidDataException($"{path}: m must be >= 0.");

        int expectedPoints = n;
        int actualPoints = dataLines.Count - 2;
        if (actualPoints != expectedPoints)
        {
            throw new InvalidDataException(
                $"{path}: expected {expectedPoints} point lines, found {actualPoints}.");
        }

        var objectives = new double[n][];
        var cvs = new double[n];
        for (int p = 0; p < n; p++)
        {
            (int lineNumber, string line) = dataLines[p + 2];
            string[] tokens = SplitAsciiWhitespace(line);
            if (tokens.Length != m + 1)
            {
                throw new InvalidDataException(
                    $"{path}:{lineNumber}: expected {m + 1} tokens, found {tokens.Length}.");
            }

            var obj = new double[m];
            for (int j = 0; j < m; j++)
                obj[j] = ParseF64(path, lineNumber, tokens[j]);
            objectives[p] = obj;
            cvs[p] = ParseF64(path, lineNumber, tokens[m]);
        }

        return new NdsFixture
        {
            Stem = stem,
            N = n,
            M = m,
            Objectives = objectives,
            ConstraintViolations = cvs,
        };
    }

    public List<Individual> BuildPopulation()
    {
        var population = new List<Individual>(N);
        if (N == 0)
            return population;

        if (M < 1)
        {
            throw new InvalidDataException(
                $"{Stem}: Individual requires nObjectives >= 1 when n > 0 (m={M}).");
        }

        for (int i = 0; i < N; i++)
        {
            // Dummy decision vector: Sort reads objectives and constraint violation only.
            var individual = new Individual(nVariables: 1, nObjectives: M, nConstraints: 1);
            Array.Copy(Objectives[i], individual.Objectives, M);
            individual.Constraints[0] = ConstraintViolations[i];
            // RefreshConstraintViolation maps a NaN constraint to +Inf. Keep the
            // fixture token, including NaN, on Individual.ConstraintViolation.
            ConstraintViolationProperty.SetValue(individual, ConstraintViolations[i]);
            population.Add(individual);
        }

        return population;
    }

    private static bool IsIgnored(string line)
    {
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c is ' ' or '\t' or '\v' or '\f')
                continue;
            return c == '#';
        }

        return true;
    }

    private static int ParseHeader(string path, (int LineNumber, string Line) data, string expectedName)
    {
        string[] tokens = SplitAsciiWhitespace(data.Line);
        if (tokens.Length != 2 || tokens[0] != expectedName)
        {
            throw new InvalidDataException(
                $"{path}:{data.LineNumber}: expected '{expectedName} <int>', found '{data.Line}'.");
        }

        if (!int.TryParse(tokens[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
        {
            throw new InvalidDataException(
                $"{path}:{data.LineNumber}: '{tokens[1]}' is not a decimal integer.");
        }

        return value;
    }

    private static string[] SplitAsciiWhitespace(string line)
    {
        return line.Split([' ', '\t', '\v', '\f'], StringSplitOptions.RemoveEmptyEntries);
    }

    internal static double ParseF64(string path, int lineNumber, string token)
    {
        switch (token)
        {
            case "nan":
            case "NaN":
                return double.NaN;
            case "inf":
            case "+inf":
            case "Infinity":
            case "+Infinity":
                return double.PositiveInfinity;
            case "-inf":
            case "-Infinity":
                return double.NegativeInfinity;
        }

        if (!double.TryParse(
                token,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double value))
        {
            throw new InvalidDataException($"{path}:{lineNumber}: cannot parse f64 token '{token}'.");
        }

        return value;
    }
}
