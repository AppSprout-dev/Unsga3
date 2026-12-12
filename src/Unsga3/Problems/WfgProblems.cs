using Unsga3.Core;

namespace Unsga3.Problems;

/// <summary>
/// Base class for the Walking Fish Group (WFG1–WFG9) multi- and many-objective benchmark toolkit
/// (Huband et al., 2006). Decision bounds are <c>x_i in [0, 2*(i+1)]</c>.
/// </summary>
public abstract class WfgProblemBase : ProblemBase
{
    /// <summary>Number of position-related parameters (<c>k</c>; divisible by <c>M - 1</c>).</summary>
    public int PositionParameters { get; }

    /// <summary>Number of distance-related parameters (<c>l = n - k</c>).</summary>
    public int DistanceParameters { get; }

    protected WfgProblemBase(int nObjectives, int? k, int l, bool requireEvenDistance)
        : base(
            ValidateTotalVariables(nObjectives, ResolveK(nObjectives, k), l, requireEvenDistance),
            nObjectives,
            0,
            BuildBounds(ResolveK(nObjectives, k) + l))
    {
        PositionParameters = ResolveK(nObjectives, k);
        DistanceParameters = l;
    }

    private static int ResolveK(int nObjectives, int? k)
    {
        if (nObjectives < 2)
            throw new ArgumentOutOfRangeException(nameof(nObjectives), "WFG problems require at least 2 objectives.");
        return k ?? (nObjectives == 2 ? 4 : 2 * (nObjectives - 1));
    }

    private static int ValidateTotalVariables(int nObjectives, int k, int l, bool requireEvenDistance)
    {
        if (k < 1)
            throw new ArgumentOutOfRangeException(nameof(k), "Position parameter k must be at least 1.");
        if (k % (nObjectives - 1) != 0)
            throw new ArgumentException($"Position parameter k ({k}) must be divisible by M - 1 ({nObjectives - 1}).", nameof(k));
        if (l < 1)
            throw new ArgumentOutOfRangeException(nameof(l), "Distance parameter l must be at least 1.");
        if (requireEvenDistance && (l % 2 != 0))
            throw new ArgumentException($"Distance parameter l ({l}) must be divisible by 2 for this WFG problem.", nameof(l));
        return checked(k + l);
    }

    private static (double Lower, double Upper)[] BuildBounds(int nVariables)
    {
        var bounds = new (double Lower, double Upper)[nVariables];
        for (int i = 0; i < nVariables; i++)
            bounds[i] = (0.0, 2.0 * (i + 1));
        return bounds;
    }

    protected double[] NormalizeInputs(double[] x)
    {
        var y = new double[x.Length];
        for (int i = 0; i < x.Length; i++)
            y[i] = x[i] / (2.0 * (i + 1));
        return y;
    }

    protected static double CorrectTo01(double value, double epsilon = 1.0e-10)
    {
        if (value < 0.0 && value >= -epsilon) return 0.0;
        if (value > 1.0 && value <= 1.0 + epsilon) return 1.0;
        return value;
    }

    protected static double ShiftLinear(double value, double shift = 0.35) =>
        CorrectTo01(Math.Abs(value - shift) / Math.Abs(Math.Floor(shift - value) + shift));

    protected static double ShiftDeceptive(double y, double a = 0.35, double b = 0.005, double c = 0.05)
    {
        double tmp1 = Math.Floor(y - a + b) * (1.0 - c + (a - b) / b) / (a - b);
        double tmp2 = Math.Floor(a + b - y) * (1.0 - c + (1.0 - a - b) / b) / (1.0 - a - b);
        return CorrectTo01(1.0 + (Math.Abs(y - a) - b) * (tmp1 + tmp2 + 1.0 / b));
    }

    protected static double ShiftMultiModal(double y, double a, double b, double c)
    {
        double tmp1 = Math.Abs(y - c) / (2.0 * (Math.Floor(c - y) + c));
        double tmp2 = (4.0 * a + 2.0) * Math.PI * (0.5 - tmp1);
        return CorrectTo01((1.0 + Math.Cos(tmp2) + 4.0 * b * (tmp1 * tmp1)) / (b + 2.0));
    }

    protected static double BiasFlat(double y, double a, double b, double c)
    {
        double ret = a
            + Math.Min(0.0, Math.Floor(y - b)) * (a * (b - y) / b)
            - Math.Min(0.0, Math.Floor(c - y)) * ((1.0 - a) * (y - c) / (1.0 - c));
        return CorrectTo01(ret);
    }

    protected static double BiasPoly(double y, double alpha) =>
        CorrectTo01(Math.Pow(y, alpha));

    protected static double ParamDependent(
        double y,
        double yDeg,
        double a = 0.98 / 49.98,
        double b = 0.02,
        double c = 50.0)
    {
        double aux = a - (1.0 - 2.0 * yDeg) * Math.Abs(Math.Floor(0.5 - yDeg) + a);
        return CorrectTo01(Math.Pow(y, b + (c - b) * aux));
    }

    protected static double ReductionWeightedSum(double[] y, int start, int count)
    {
        double num = 0.0;
        double den = 0.0;
        for (int idx = start; idx < start + count; idx++)
        {
            double w = 2.0 * (idx + 1);
            num += y[idx] * w;
            den += w;
        }
        return CorrectTo01(num / den);
    }

    protected static double ReductionWeightedSumUniform(double[] y, int start, int count)
    {
        double sum = 0.0;
        for (int idx = start; idx < start + count; idx++)
            sum += y[idx];
        return CorrectTo01(sum / count);
    }

    protected static double ReductionNonSep(double[] y, int start, int m, int a)
    {
        double val = Math.Ceiling(a / 2.0);
        double num = 0.0;
        for (int j = 0; j < m; j++)
        {
            double yj = y[start + j];
            num += yj;
            for (int kp = 0; kp <= a - 2; kp++)
                num += Math.Abs(yj - y[start + ((1 + j + kp) % m)]);
        }
        double denom = m * val * (1.0 + 2.0 * a - 2.0 * val) / a;
        return CorrectTo01(num / denom);
    }

    protected static double[] Wfg1T1(double[] y, int k)
    {
        for (int i = k; i < y.Length; i++)
            y[i] = ShiftLinear(y[i], 0.35);
        return y;
    }

    protected static double[] Wfg2T2(double[] y, int k)
    {
        int n = y.Length;
        int l = n - k;
        int halfL = l / 2;
        var ret = new double[k + halfL];
        for (int i = 0; i < k; i++)
            ret[i] = y[i];
        for (int i = 0; i < halfL; i++)
            ret[k + i] = ReductionNonSep(y, k + 2 * i, 2, 2);
        return ret;
    }

    protected static double[] ReduceUniformGroups(double[] y, int nObjectives, int k)
    {
        int gap = k / (nObjectives - 1);
        var t = new double[nObjectives];
        for (int m = 0; m < nObjectives - 1; m++)
            t[m] = ReductionWeightedSumUniform(y, m * gap, gap);
        t[nObjectives - 1] = ReductionWeightedSumUniform(y, k, y.Length - k);
        return t;
    }

    protected static double[] ReduceNonSepGroups(double[] y, int nObjectives, int k)
    {
        int gap = k / (nObjectives - 1);
        var t = new double[nObjectives];
        for (int m = 0; m < nObjectives - 1; m++)
            t[m] = ReductionNonSep(y, m * gap, gap, gap);
        t[nObjectives - 1] = ReductionNonSep(y, k, y.Length - k, y.Length - k);
        return t;
    }

    protected static double[] PostProcess(double[] t, bool degenerateWfg3 = false)
    {
        int m = t.Length;
        double last = t[m - 1];
        var x = new double[m];
        for (int i = 0; i < m - 1; i++)
        {
            double a = (degenerateWfg3 && i > 0) ? 0.0 : 1.0;
            x[i] = Math.Max(last, a) * (t[i] - 0.5) + 0.5;
        }
        x[m - 1] = last;
        return x;
    }

    internal static double ShapeConcave(double[] p, int objectiveOneBased)
    {
        int mx = p.Length - 1;
        double ret = 1.0;
        if (objectiveOneBased == 1)
        {
            for (int j = 0; j < mx; j++)
                ret *= Math.Sin(0.5 * p[j] * Math.PI);
        }
        else if (objectiveOneBased <= mx)
        {
            int limit = mx - objectiveOneBased + 1;
            for (int j = 0; j < limit; j++)
                ret *= Math.Sin(0.5 * p[j] * Math.PI);
            ret *= Math.Cos(0.5 * p[limit] * Math.PI);
        }
        else
        {
            ret = Math.Cos(0.5 * p[0] * Math.PI);
        }
        return CorrectTo01(ret);
    }

    internal static double ShapeConvex(double[] p, int objectiveOneBased)
    {
        int mx = p.Length - 1;
        double ret = 1.0;
        if (objectiveOneBased == 1)
        {
            for (int j = 0; j < mx; j++)
                ret *= 1.0 - Math.Cos(0.5 * p[j] * Math.PI);
        }
        else if (objectiveOneBased <= mx)
        {
            int limit = mx - objectiveOneBased + 1;
            for (int j = 0; j < limit; j++)
                ret *= 1.0 - Math.Cos(0.5 * p[j] * Math.PI);
            ret *= 1.0 - Math.Sin(0.5 * p[limit] * Math.PI);
        }
        else
        {
            ret = 1.0 - Math.Sin(0.5 * p[0] * Math.PI);
        }
        return CorrectTo01(ret);
    }

    internal static double ShapeLinear(double[] p, int objectiveOneBased)
    {
        int mx = p.Length - 1;
        double ret = 1.0;
        if (objectiveOneBased == 1)
        {
            for (int j = 0; j < mx; j++)
                ret *= p[j];
        }
        else if (objectiveOneBased <= mx)
        {
            int limit = mx - objectiveOneBased + 1;
            for (int j = 0; j < limit; j++)
                ret *= p[j];
            ret *= 1.0 - p[limit];
        }
        else
        {
            ret = 1.0 - p[0];
        }
        return CorrectTo01(ret);
    }

    internal static double ShapeMixed(double p0, double a = 5.0, double alpha = 1.0)
    {
        double aux = 2.0 * a * Math.PI;
        double ret = Math.Pow(1.0 - p0 - (Math.Cos(aux * p0 + 0.5 * Math.PI) / aux), alpha);
        return CorrectTo01(ret);
    }

    internal static double ShapeDisconnected(double p0, double alpha = 1.0, double beta = 1.0, double a = 5.0)
    {
        double aux = Math.Cos(a * Math.PI * Math.Pow(p0, beta));
        return CorrectTo01(1.0 - Math.Pow(p0, alpha) * (aux * aux));
    }

    protected static void CalculateObjectives(double[] post, double[] f, Func<int, double> shapeAtZeroBased)
    {
        int m = f.Length;
        double dist = post[m - 1];
        for (int i = 0; i < m; i++)
        {
            double s = 2.0 * (i + 1);
            f[i] = dist + s * shapeAtZeroBased(i);
        }
    }
}

/// <summary>WFG1: separable, unimodal, flat + polynomial bias, convex + mixed Pareto front.</summary>
public sealed class Wfg1Problem : WfgProblemBase
{
    public Wfg1Problem(int nObjectives = 3, int? k = null, int l = 20)
        : base(nObjectives, k, l, requireEvenDistance: false)
    {
    }

    protected override void EvaluateCore(double[] x, double[] f, double[] g)
    {
        int k = PositionParameters;
        int m = NumberOfObjectives;
        var y = NormalizeInputs(x);
        Wfg1T1(y, k);
        for (int i = k; i < y.Length; i++)
            y[i] = BiasFlat(y[i], 0.8, 0.75, 0.85);
        for (int i = 0; i < y.Length; i++)
            y[i] = BiasPoly(y[i], 0.02);

        int gap = k / (m - 1);
        var t = new double[m];
        for (int i = 0; i < m - 1; i++)
            t[i] = ReductionWeightedSum(y, i * gap, gap);
        t[m - 1] = ReductionWeightedSum(y, k, y.Length - k);

        var p = PostProcess(t);
        CalculateObjectives(p, f, idx => idx < m - 1 ? ShapeConvex(p, idx + 1) : ShapeMixed(p[0], a: 5.0, alpha: 1.0));
    }
}

/// <summary>WFG2: partially non-separable, unimodal/multimodal last objective, convex + disconnected front.</summary>
public sealed class Wfg2Problem : WfgProblemBase
{
    public Wfg2Problem(int nObjectives = 3, int? k = null, int l = 20)
        : base(nObjectives, k, l, requireEvenDistance: true)
    {
    }

    protected override void EvaluateCore(double[] x, double[] f, double[] g)
    {
        int k = PositionParameters;
        int m = NumberOfObjectives;
        var y = NormalizeInputs(x);
        Wfg1T1(y, k);
        y = Wfg2T2(y, k);
        var t = ReduceUniformGroups(y, m, k);
        var p = PostProcess(t);
        CalculateObjectives(p, f, idx => idx < m - 1 ? ShapeConvex(p, idx + 1) : ShapeDisconnected(p[0], alpha: 1.0, beta: 1.0, a: 5.0));
    }
}

/// <summary>WFG3: partially non-separable, unimodal, degenerate 1-D linear Pareto front.</summary>
public sealed class Wfg3Problem : WfgProblemBase
{
    public Wfg3Problem(int nObjectives = 3, int? k = null, int l = 20)
        : base(nObjectives, k, l, requireEvenDistance: true)
    {
    }

    protected override void EvaluateCore(double[] x, double[] f, double[] g)
    {
        int k = PositionParameters;
        int m = NumberOfObjectives;
        var y = NormalizeInputs(x);
        Wfg1T1(y, k);
        y = Wfg2T2(y, k);
        var t = ReduceUniformGroups(y, m, k);
        var p = PostProcess(t, degenerateWfg3: true);
        CalculateObjectives(p, f, idx => ShapeLinear(p, idx + 1));
    }
}

/// <summary>WFG4: separable, multi-modal, concave hyper-ellipse Pareto front.</summary>
public sealed class Wfg4Problem : WfgProblemBase
{
    public Wfg4Problem(int nObjectives = 3, int? k = null, int l = 20)
        : base(nObjectives, k, l, requireEvenDistance: false)
    {
    }

    protected override void EvaluateCore(double[] x, double[] f, double[] g)
    {
        int k = PositionParameters;
        int m = NumberOfObjectives;
        var y = NormalizeInputs(x);
        for (int i = 0; i < y.Length; i++)
            y[i] = ShiftMultiModal(y[i], 30.0, 10.0, 0.35);
        var t = ReduceUniformGroups(y, m, k);
        var p = PostProcess(t);
        CalculateObjectives(p, f, idx => ShapeConcave(p, idx + 1));
    }
}

/// <summary>WFG5: separable, deceptive, concave hyper-ellipse Pareto front.</summary>
public sealed class Wfg5Problem : WfgProblemBase
{
    public Wfg5Problem(int nObjectives = 3, int? k = null, int l = 20)
        : base(nObjectives, k, l, requireEvenDistance: false)
    {
    }

    protected override void EvaluateCore(double[] x, double[] f, double[] g)
    {
        int k = PositionParameters;
        int m = NumberOfObjectives;
        var y = NormalizeInputs(x);
        for (int i = 0; i < y.Length; i++)
            y[i] = ShiftDeceptive(y[i], a: 0.35, b: 0.001, c: 0.05);
        var t = ReduceUniformGroups(y, m, k);
        var p = PostProcess(t);
        CalculateObjectives(p, f, idx => ShapeConcave(p, idx + 1));
    }
}

/// <summary>WFG6: non-separable, unimodal, concave hyper-ellipse Pareto front.</summary>
public sealed class Wfg6Problem : WfgProblemBase
{
    public Wfg6Problem(int nObjectives = 3, int? k = null, int l = 20)
        : base(nObjectives, k, l, requireEvenDistance: false)
    {
    }

    protected override void EvaluateCore(double[] x, double[] f, double[] g)
    {
        int k = PositionParameters;
        int m = NumberOfObjectives;
        var y = NormalizeInputs(x);
        Wfg1T1(y, k);
        var t = ReduceNonSepGroups(y, m, k);
        var p = PostProcess(t);
        CalculateObjectives(p, f, idx => ShapeConcave(p, idx + 1));
    }
}

/// <summary>WFG7: separable, unimodal, parameter-dependent bias, concave hyper-ellipse Pareto front.</summary>
public sealed class Wfg7Problem : WfgProblemBase
{
    public Wfg7Problem(int nObjectives = 3, int? k = null, int l = 20)
        : base(nObjectives, k, l, requireEvenDistance: false)
    {
    }

    protected override void EvaluateCore(double[] x, double[] f, double[] g)
    {
        int k = PositionParameters;
        int m = NumberOfObjectives;
        var y = NormalizeInputs(x);
        for (int i = 0; i < k; i++)
        {
            double aux = ReductionWeightedSumUniform(y, i + 1, y.Length - (i + 1));
            y[i] = ParamDependent(y[i], aux);
        }
        Wfg1T1(y, k);
        var t = ReduceUniformGroups(y, m, k);
        var p = PostProcess(t);
        CalculateObjectives(p, f, idx => ShapeConcave(p, idx + 1));
    }
}

/// <summary>WFG8: non-separable, unimodal, cumulative parameter-dependent bias, concave hyper-ellipse Pareto front.</summary>
public sealed class Wfg8Problem : WfgProblemBase
{
    public Wfg8Problem(int nObjectives = 3, int? k = null, int l = 20)
        : base(nObjectives, k, l, requireEvenDistance: false)
    {
    }

    protected override void EvaluateCore(double[] x, double[] f, double[] g)
    {
        int k = PositionParameters;
        int m = NumberOfObjectives;
        int n = NumberOfVariables;
        var y = NormalizeInputs(x);
        var distUpdated = new double[n - k];
        for (int i = k; i < n; i++)
        {
            double aux = ReductionWeightedSumUniform(y, 0, i);
            distUpdated[i - k] = ParamDependent(y[i], aux, a: 0.98 / 49.98, b: 0.02, c: 50.0);
        }
        Array.Copy(distUpdated, 0, y, k, n - k);

        Wfg1T1(y, k);
        var t = ReduceUniformGroups(y, m, k);
        var p = PostProcess(t);
        CalculateObjectives(p, f, idx => ShapeConcave(p, idx + 1));
    }
}

/// <summary>WFG9: non-separable, parameter-dependent deceptive + multimodal bias, concave hyper-ellipse Pareto front.</summary>
public sealed class Wfg9Problem : WfgProblemBase
{
    public Wfg9Problem(int nObjectives = 3, int? k = null, int l = 20)
        : base(nObjectives, k, l, requireEvenDistance: false)
    {
    }

    protected override void EvaluateCore(double[] x, double[] f, double[] g)
    {
        int k = PositionParameters;
        int m = NumberOfObjectives;
        int n = NumberOfVariables;
        var y = NormalizeInputs(x);

        var t1 = new double[n - 1];
        for (int i = 0; i < n - 1; i++)
        {
            double aux = ReductionWeightedSumUniform(y, i + 1, n - (i + 1));
            t1[i] = ParamDependent(y[i], aux);
        }
        Array.Copy(t1, 0, y, 0, n - 1);

        for (int i = 0; i < k; i++)
            y[i] = ShiftDeceptive(y[i], a: 0.35, b: 0.001, c: 0.05);
        for (int i = k; i < n; i++)
            y[i] = ShiftMultiModal(y[i], 30.0, 95.0, 0.35);

        var t = ReduceNonSepGroups(y, m, k);
        CalculateObjectives(t, f, idx => ShapeConcave(t, idx + 1));
    }
}
