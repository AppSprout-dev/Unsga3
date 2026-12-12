using Unsga3.Core;
using Unsga3.Problems;
using Unsga3.Utilities;

namespace Unsga3.Metrics;

/// <summary>
/// Analytic / sampled true Pareto fronts for standard benchmarks (for IGD/GD).
/// Sampling density follows common MOEA practice (hundreds of points on continuous fronts).
/// </summary>
public static class ParetoFronts
{
    /// <summary>ZDT1: f2 = 1 - sqrt(f1), f1 ∈ [0,1].</summary>
    public static double[][] Zdt1(int nPoints = 500)
    {
        if (nPoints < 2)
            throw new ArgumentOutOfRangeException(nameof(nPoints), "Need at least 2 points.");

        var pf = new double[nPoints][];
        for (int i = 0; i < nPoints; i++)
        {
            double f1 = i / (double)(nPoints - 1);
            pf[i] = new[] { f1, 1.0 - Math.Sqrt(f1) };
        }
        return pf;
    }

    /// <summary>ZDT2: f2 = 1 - f1².</summary>
    public static double[][] Zdt2(int nPoints = 500)
    {
        if (nPoints < 2)
            throw new ArgumentOutOfRangeException(nameof(nPoints), "Need at least 2 points.");

        var pf = new double[nPoints][];
        for (int i = 0; i < nPoints; i++)
        {
            double f1 = i / (double)(nPoints - 1);
            pf[i] = new[] { f1, 1.0 - f1 * f1 };
        }
        return pf;
    }

    /// <summary>
    /// ZDT3 disconnected segments (standard discrete sampling of the known intervals).
    /// </summary>
    public static double[][] Zdt3(int pointsPerSegment = 100)
    {
        if (pointsPerSegment < 2)
            throw new ArgumentOutOfRangeException(nameof(pointsPerSegment), "Need at least 2 points per segment.");

        // Known f1 intervals for the ZDT3 Pareto set.
        // The second left endpoint is 0.1822287280. pymoo 0.6.2 writes 0.182228780
        // in zdt.py; the two literals differ at the eighth significant digit.
        // This value stays as transcribed. MetricsTests locks it.
        double[][] intervals =
        {
            new[] { 0.0, 0.0830015349 },
            new[] { 0.1822287280, 0.2577623634 },
            new[] { 0.4093136748, 0.4538821041 },
            new[] { 0.6183967944, 0.6525117038 },
            new[] { 0.8233317983, 0.8518328654 },
        };
        var list = new List<double[]>();
        foreach (var iv in intervals)
        {
            for (int i = 0; i < pointsPerSegment; i++)
            {
                double t = i / (double)(pointsPerSegment - 1);
                double f1 = iv[0] + t * (iv[1] - iv[0]);
                double f2 = 1.0 - Math.Sqrt(f1) - f1 * Math.Sin(10.0 * Math.PI * f1);
                list.Add(new[] { f1, f2 });
            }
        }
        return list.ToArray();
    }

    /// <summary>ZDT4 same geometry as ZDT1.</summary>
    public static double[][] Zdt4(int nPoints = 500) => Zdt1(nPoints);

    /// <summary>
    /// ZDT6: f2 = 1 - f1², with f1 sampled from 0.280775 up to 1.
    /// 0.280775 is a six-digit truncation of the minimized
    /// f1(x) = 1 - exp(-4x) sin⁶(6πx). A uniform grid of 2,000,001 points on [0, 1]
    /// found a minimum of 0.280775318847039 (x = 0.081458), which is 3.188×10⁻⁷ above
    /// this floor, so the first sample sits slightly below the true front.
    /// </summary>
    public static double[][] Zdt6(int nPoints = 500)
    {
        if (nPoints < 2)
            throw new ArgumentOutOfRangeException(nameof(nPoints), "Need at least 2 points.");

        // Truncated floor. See the summary comment. MetricsTests locks 0.280775.
        double f1Min = 0.280775;
        var pf = new double[nPoints][];
        for (int i = 0; i < nPoints; i++)
        {
            double f1 = f1Min + (1.0 - f1Min) * i / (nPoints - 1);
            pf[i] = new[] { f1, 1.0 - f1 * f1 };
        }
        return pf;
    }

    /// <summary>
    /// DTLZ1 true front: linear simplex Σ f_i = 0.5, f_i ≥ 0.
    /// Sampled via Das–Dennis on the simplex scaled by 0.5.
    /// </summary>
    public static double[][] Dtlz1(int nObjectives, int partitions = 12)
    {
        var dirs = ReferenceDirections.DasDennis(nObjectives, partitions);
        var pf = new double[dirs.Length][];
        for (int i = 0; i < dirs.Length; i++)
        {
            pf[i] = new double[nObjectives];
            for (int j = 0; j < nObjectives; j++)
                pf[i][j] = 0.5 * dirs[i][j];
        }
        return pf;
    }

    /// <summary>
    /// DTLZ2/3/4 true front: unit sphere first orthant Σ f_i² = 1, f_i ≥ 0.
    /// </summary>
    public static double[][] Dtlz2(int nObjectives, int partitions = 12)
    {
        var dirs = ReferenceDirections.DasDennis(nObjectives, partitions);
        var pf = new double[dirs.Length][];
        for (int i = 0; i < dirs.Length; i++)
        {
            // Normalize direction to unit L2.
            double norm = 0;
            for (int j = 0; j < nObjectives; j++)
                norm += dirs[i][j] * dirs[i][j];
            norm = Math.Sqrt(norm);
            pf[i] = new double[nObjectives];
            for (int j = 0; j < nObjectives; j++)
                pf[i][j] = dirs[i][j] / norm;
        }
        return pf;
    }

    /// <summary>
    /// Scaled WFG concave front (WFG4–WFG9): unit hyper-sphere scaled by <c>S_m = 2 * (m + 1)</c>.
    /// </summary>
    public static double[][] WfgConcave(int nObjectives, int partitions = 12)
    {
        var unit = Dtlz2(nObjectives, partitions);
        var pf = new double[unit.Length][];
        for (int i = 0; i < unit.Length; i++)
        {
            pf[i] = new double[nObjectives];
            for (int j = 0; j < nObjectives; j++)
                pf[i][j] = 2.0 * (j + 1) * unit[i][j];
        }
        return pf;
    }

    /// <summary>
    /// Scaled WFG linear front: Das–Dennis simplex scaled by <c>S_m = 2 * (m + 1)</c>.
    /// </summary>
    public static double[][] WfgLinear(int nObjectives, int partitions = 12)
    {
        var dirs = ReferenceDirections.DasDennis(nObjectives, partitions);
        var pf = new double[dirs.Length][];
        for (int i = 0; i < dirs.Length; i++)
        {
            pf[i] = new double[nObjectives];
            for (int j = 0; j < nObjectives; j++)
                pf[i][j] = 2.0 * (j + 1) * dirs[i][j];
        }
        return pf;
    }

    /// <summary>
    /// Scaled WFG convex front generated via spherical parameter inversion onto <c>ShapeConvex</c>.
    /// </summary>
    public static double[][] WfgConvex(int nObjectives, int partitions = 12)
    {
        var unit = Dtlz2(nObjectives, partitions);
        var pf = new double[unit.Length][];
        var p = new double[nObjectives];
        for (int i = 0; i < unit.Length; i++)
        {
            AnglesFromUnitSphere(unit[i], p);
            pf[i] = new double[nObjectives];
            for (int j = 0; j < nObjectives; j++)
                pf[i][j] = 2.0 * (j + 1) * WfgProblemBase.ShapeConvex(p, j + 1);
        }
        return pf;
    }

    /// <summary>
    /// WFG3 true degenerate 1-D linear Pareto front (<c>x_0 in [0, 1]</c>, <c>x_1..M-2 = 0.5</c>).
    /// </summary>
    public static double[][] Wfg3(int nObjectives, int nPoints = 500)
    {
        if (nObjectives < 2)
            throw new ArgumentOutOfRangeException(nameof(nObjectives));
        if (nPoints < 2)
            throw new ArgumentOutOfRangeException(nameof(nPoints));

        var pf = new double[nPoints][];
        var p = new double[nObjectives];
        for (int j = 1; j < nObjectives - 1; j++)
            p[j] = 0.5;
        p[nObjectives - 1] = 0.0;

        for (int i = 0; i < nPoints; i++)
        {
            p[0] = i / (double)(nPoints - 1);
            pf[i] = new double[nObjectives];
            for (int m = 0; m < nObjectives; m++)
                pf[i][m] = 2.0 * (m + 1) * WfgProblemBase.ShapeLinear(p, m + 1);
        }
        return pf;
    }

    /// <summary>
    /// Sampled reference front for <c>WFG1</c>–<c>WFG9</c>. Uses exact geometry for WFG3–9
    /// and filtered non-dominated analytic shape points for WFG1–2.
    /// </summary>
    public static double[][] Wfg(int index, int nObjectives, int partitions = 12)
    {
        if (nObjectives < 2)
            throw new ArgumentOutOfRangeException(nameof(nObjectives));
        return index switch
        {
            3 => Wfg3(nObjectives, Math.Max(500, partitions * 20)),
            >= 4 and <= 9 => WfgConcave(nObjectives, partitions),
            1 or 2 => SampleWfgMixedOrDisconnected(index, nObjectives, partitions),
            _ => throw new ArgumentOutOfRangeException(nameof(index), "WFG index must lie in 1..9."),
        };
    }

    private static double[][] SampleWfgMixedOrDisconnected(int index, int nObjectives, int partitions)
    {
        var unit = Dtlz2(nObjectives, partitions);
        var cand = new List<double[]>(unit.Length);
        var p = new double[nObjectives];
        for (int i = 0; i < unit.Length; i++)
        {
            AnglesFromUnitSphere(unit[i], p);
            var row = new double[nObjectives];
            for (int m = 0; m < nObjectives - 1; m++)
                row[m] = 2.0 * (m + 1) * WfgProblemBase.ShapeConvex(p, m + 1);
            row[nObjectives - 1] = 2.0 * nObjectives * (index == 1
                ? WfgProblemBase.ShapeMixed(p[0], a: 5.0, alpha: 1.0)
                : WfgProblemBase.ShapeDisconnected(p[0], alpha: 1.0, beta: 1.0, a: 5.0));
            cand.Add(row);
        }
        return FilterNonDominated(cand);
    }

    private static void AnglesFromUnitSphere(double[] unit, double[] p)
    {
        int m = unit.Length;
        double prod = 1.0;
        for (int j = 0; j < m - 1; j++)
        {
            double angle;
            if (prod <= 1e-14)
            {
                angle = Math.PI * 0.5;
            }
            else
            {
                double ratio = Math.Clamp(unit[m - 1 - j] / prod, 0.0, 1.0);
                angle = Math.Acos(ratio);
                prod *= Math.Sin(angle);
            }
            p[j] = Math.Clamp(2.0 * angle / Math.PI, 0.0, 1.0);
        }
        p[m - 1] = 0.0;
    }

    private static double[][] FilterNonDominated(List<double[]> rows)
    {
        var kept = new List<double[]>(rows.Count);
        for (int i = 0; i < rows.Count; i++)
        {
            bool dominated = false;
            for (int j = 0; j < rows.Count; j++)
            {
                if (i == j) continue;
                if (NonDominatedSort.ComparePareto(rows[j], rows[i]) < 0)
                {
                    dominated = true;
                    break;
                }
            }
            if (!dominated)
                kept.Add(rows[i]);
        }
        return kept.ToArray();
    }
}
