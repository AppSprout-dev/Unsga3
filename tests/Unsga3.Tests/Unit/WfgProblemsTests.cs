using Unsga3.Algorithm;
using Unsga3.Metrics;
using Unsga3.Problems;
using Unsga3.Utilities;

namespace Unsga3.Tests.Unit;

/// <summary>
/// Unit tests for WFG1–WFG9 problems: dimensions/bounds/validation, exact parity with
/// reference vectors from pymoo 0.6.2 (WFG1..WFG9 across M=2,3,4), Pareto surface geometry,
/// and short Unsga3Algorithm end-to-end execution.
/// </summary>
public class WfgProblemsTests
{
    private static WfgProblemBase CreateWfg(int index, int nObjectives, int? k, int l) => index switch
    {
        1 => new Wfg1Problem(nObjectives, k, l),
        2 => new Wfg2Problem(nObjectives, k, l),
        3 => new Wfg3Problem(nObjectives, k, l),
        4 => new Wfg4Problem(nObjectives, k, l),
        5 => new Wfg5Problem(nObjectives, k, l),
        6 => new Wfg6Problem(nObjectives, k, l),
        7 => new Wfg7Problem(nObjectives, k, l),
        8 => new Wfg8Problem(nObjectives, k, l),
        9 => new Wfg9Problem(nObjectives, k, l),
        _ => throw new ArgumentOutOfRangeException(nameof(index)),
    };

    [Fact]
    public void Defaults_bounds_and_validation_match_Wfg_specification()
    {
        for (int idx = 1; idx <= 9; idx++)
        {
            var p3 = CreateWfg(idx, 3, k: null, l: 20);
            Assert.Equal(3, p3.NumberOfObjectives);
            Assert.Equal(4, p3.PositionParameters);
            Assert.Equal(20, p3.DistanceParameters);
            Assert.Equal(24, p3.NumberOfVariables);
            Assert.Equal(0, p3.NumberOfConstraints);
            for (int j = 0; j < p3.NumberOfVariables; j++)
            {
                Assert.Equal(0.0, p3.Bounds[j].Lower);
                Assert.Equal(2.0 * (j + 1), p3.Bounds[j].Upper);
            }

            Assert.Throws<ArgumentOutOfRangeException>(() => CreateWfg(idx, 1, null, 20));
            Assert.Throws<ArgumentOutOfRangeException>(() => CreateWfg(idx, 3, 0, 20));
            Assert.Throws<ArgumentOutOfRangeException>(() => CreateWfg(idx, 3, 4, 0));
            Assert.Throws<ArgumentException>(() => CreateWfg(idx, 4, k: 4, l: 20));
        }

        Assert.Throws<ArgumentException>(() => new Wfg2Problem(3, k: 4, l: 5));
        Assert.Throws<ArgumentException>(() => new Wfg3Problem(3, k: 4, l: 5));
    }

    [Fact]
    public void Wfg1_to_Wfg9_match_pymoo_reference_vectors_across_M2_M3_M4()
    {
        // Reference vectors evaluated via pymoo 0.6.2 get_problem("wfg{1..9}", ...).
        double[][] xM3 =
        {
            new[] { 0.65245712462109173, 2.550540343667159, 2.6375071351818447, 6.2142158532462322, 7.6221073169821967, 11.547897421541386, 0.11751257512683755, 7.1429379792982957, 14.573981824517189, 12.49538983105786 },
            new[] { 1.574742351847451, 0.13659561411453947, 1.9344837947920759, 3.238404493780938, 7.7107267817033032, 2.5589650445521204, 1.3250683862210264, 7.9533196601448228, 16.87607355714373, 12.065396681151846 },
            new[] { 1.6866272935075131, 1.5937064802493945, 3.7665435330942589, 2.259372837070674, 0.53087210125600914, 8.7283715103680972, 0.6397590722246207, 4.4391462975648732, 11.728698333765372, 5.6933160932976552 },
        };
        double[][][] refM3 =
        {
            new[] { new[] { 2.9154393296069951, 0.9882175980950213, 0.99007888339872008 }, new[] { 2.7871373677525155, 0.98849542829948556, 1.0687163699932805 }, new[] { 2.8846464132445235, 0.98410967543377159, 0.98479959807832362 } },
            new[] { new[] { 0.97202760308687064, 0.94162176788647933, 6.5144290422778575 }, new[] { 0.71240659124490524, 1.0180059053068242, 4.2537674924100282 }, new[] { 0.83393633964742842, 1.2239662171119494, 3.2799629199757643 } },
            new[] { new[] { 1.3003748685755745, 1.550460775053323, 3.849570127234593 }, new[] { 0.98667598629326714, 1.6154583499627746, 4.1840298161911154 }, new[] { 1.2053215128831858, 1.9297463714030751, 2.8937488207307629 } },
            new[] { new[] { 0.69309901203245994, 1.5149852695102615, 6.3000011145190937 }, new[] { 0.79964238474150839, 3.7903299302333915, 3.1331380965480649 }, new[] { 0.53457812623006118, 2.2149456565866701, 5.7043393658948851 } },
            new[] { new[] { 1.9370816327338813, 2.4663388066801142, 2.6096170230043425 }, new[] { 1.2462805764446314, 0.66295081166019154, 6.0159248664460172 }, new[] { 1.9589915656038475, 1.9475918203395302, 3.990080788697866 } },
            new[] { new[] { 1.9665917572274219, 2.3526143023321646, 4.7776472669660279 }, new[] { 1.4461925912545897, 3.9536425454985418, 2.6688330952009487 }, new[] { 2.0054609054960544, 3.0730135677367612, 3.3050406632265847 } },
            new[] { new[] { 0.63891432221661471, 0.65901951387497026, 6.6383345342128131 }, new[] { 0.83830850314266092, 2.9607297201132368, 5.2536893347439895 }, new[] { 1.9185397253668128, 2.7151336011673206, 3.3128742370787037 } },
            new[] { new[] { 1.7687141695446662, 2.2332065366061249, 5.0085652947529944 }, new[] { 1.2133933236148138, 2.5868775406097675, 5.3569879548155175 }, new[] { 1.6045774907135524, 3.0199877437713791, 3.8849727003110353 } },
            new[] { new[] { 0.81906910321814275, 1.0745043526745952, 6.7497022932605946 }, new[] { 1.5749090791340716, 1.9054386858542682, 6.3761235304839214 }, new[] { 2.1591901837733656, 1.8660960455162967, 3.2382839163541033 } },
        };
        AssertParity(nObjectives: 3, k: 4, l: 6, xM3, refM3);

        double[][] xM2 =
        {
            new[] { 1.0887889400863799, 3.9600025354983619, 4.5322625202570483, 3.1749156515554962, 4.3579932772600607, 2.2546503168875267, 2.3347304356137162, 5.2992367717646758 },
            new[] { 0.086843261314195175, 0.34612880365642562, 1.9656056930077073, 4.3848191198918309, 8.9964815429763085, 8.5824967148736686, 7.2330951369749164, 6.12392545417406 },
            new[] { 1.936855989031752, 3.5968338858521243, 3.6402350237008476, 4.0983552340685643, 7.0986025879188652, 1.0367678643307601, 10.349910838481783, 9.1050712002996708 },
        };
        double[][][] refM2 =
        {
            new[] { new[] { 2.9369421609630635, 0.96985664996409104 }, new[] { 2.8875108061909169, 0.98496865520586063 }, new[] { 2.9607182390990272, 0.98876791289632482 } },
            new[] { new[] { 1.4760140215329927, 3.9642134632763071 }, new[] { 0.60290478554001747, 3.9684643782154887 }, new[] { 1.7525251664987258, 3.1907033960771796 } },
            new[] { new[] { 1.8057186577963475, 1.7757636871887585 }, new[] { 0.95178756477497206, 3.4433018091865213 }, new[] { 2.0208963844188421, 1.5409413231374143 } },
            new[] { new[] { 1.1200759700504446, 3.6423201913045506 }, new[] { 1.3542930371928834, 3.7098433622879243 }, new[] { 1.6043836901167303, 3.4220829134344384 } },
            new[] { new[] { 2.2037808813914896, 3.4123612374393684 }, new[] { 2.0660650237572789, 3.3008519956748401 }, new[] { 1.6959726499634069, 3.6254703485295554 } },
            new[] { new[] { 2.1975358362610069, 2.4649575146398202 }, new[] { 2.0123446326477854, 3.7447939436944395 }, new[] { 2.1560661860608348, 2.6746517921056099 } },
            new[] { new[] { 2.1382295706087766, 1.8364827214105011 }, new[] { 0.46359314549507058, 4.4279443843815045 }, new[] { 1.753651252999215, 3.7711620132809101 } },
            new[] { new[] { 2.5015698221748623, 2.734502787757747 }, new[] { 1.2707195198170791, 4.193358017209067 }, new[] { 2.8323673544142034, 2.5387558978708107 } },
            new[] { new[] { 1.8287606763873938, 2.4584763233130253 }, new[] { 0.60076404838931963, 4.2193750746312855 }, new[] { 1.9675086494442555, 3.9499308934407509 } },
        };
        AssertParity(nObjectives: 2, k: 4, l: 4, xM2, refM2);

        double[][] xM4 =
        {
            new[] { 1.0922165631119269, 0.23372914001371869, 4.8312320454136781, 0.26619187545286582, 1.2350437886043542, 7.8716384685524563, 4.8453081295602169, 9.580686831449027, 7.7523094046937615, 8.5272702813357277 },
            new[] { 0.17906700247913632, 0.65616505817001336, 4.423363148854726, 2.6253970381999236, 6.0547446911622007, 5.9092105375880095, 2.8218045301753607, 7.0480039423380187, 13.775573296131784, 9.980541197120516 },
            new[] { 0.89833848048160703, 0.43652281791524716, 4.0172149551587442, 5.2327270075434367, 0.11126180635663618, 6.9358168325987091, 11.48218660912808, 5.7937519719495345, 11.545590241361111, 17.946578904436606 },
        };
        double[][][] refM4 =
        {
            new[] { new[] { 2.6478555115829345, 0.95823720149503877, 0.96668380990387603, 1.0383255792488255 }, new[] { 2.7742133479804858, 0.97843747659840608, 0.97936755229281136, 1.0521810305012889 }, new[] { 2.712020033291465, 0.98536660546101484, 0.97649023083000175, 1.0256322937994382 } },
            new[] { new[] { 0.24040507237093764, 0.27135777488855783, 0.48954666616222153, 8.2289290421043244 }, new[] { 0.47467120280966085, 0.47639418848616299, 0.50065382021216476, 8.3008804483045058 }, new[] { 0.71466843042861972, 0.80822784049714724, 0.78307851366315717, 8.4737541011652588 } },
            new[] { new[] { 0.37003192282636599, 0.5378316694856683, 1.1727950542334376, 5.8138407569011283 }, new[] { 0.53846286029113333, 0.59478285375972539, 0.83877990254344903, 7.4558133853644817 }, new[] { 0.82662160683698038, 1.1469670881409257, 1.3512723789827881, 6.4716525843117703 } },
            new[] { new[] { 0.77748297235417041, 1.9924412784372885, 1.9247610129930912, 6.3743689717977023 }, new[] { 0.27894617435407421, 0.88134808209443316, 3.830500262836924, 6.4170073534918242 }, new[] { 0.63972999118528928, 0.77260974427481488, 2.7180700853576294, 7.6776345729169782 } },
            new[] { new[] { 1.1764344824323461, 1.567025145460349, 4.5561035697854537, 6.8370985258328369 }, new[] { 1.5836292275821626, 1.5641361818142885, 2.29887811863165, 7.1690918519910154 }, new[] { 1.1967418744492702, 2.5563630464839546, 3.7053130933807275, 5.2032196872161203 } },
            new[] { new[] { 1.4358363492605761, 1.8757547938599786, 1.6913438379697714, 5.7031795367941962 }, new[] { 0.70496110068008699, 1.0188108716581721, 1.1747725913137614, 8.3048678929977751 }, new[] { 1.3694547153902037, 1.7276424308951741, 3.5020596552395808, 7.1286245437058184 } },
            new[] { new[] { 0.56993698458755682, 1.2697160350640062, 2.5758835647774436, 6.9393815597539072 }, new[] { 0.4809405223577653, 0.55942625333420404, 0.79804740600615109, 8.3109310928500051 }, new[] { 0.50808343247016718, 0.52480580719334324, 0.7616659087987715, 8.5008651181574368 } },
            new[] { new[] { 0.61121320364106246, 1.2055003283659733, 2.4590600495856236, 7.4047209460157308 }, new[] { 0.60701171601367299, 0.76626133310752831, 1.1791000387386064, 8.2257957981598562 }, new[] { 0.86554225175723354, 1.8490424803091807, 1.8292513855700936, 7.7819156723340965 } },
            new[] { new[] { 0.40763593879391602, 0.89855001740694895, 4.1977711882914477, 5.7824346501035091 }, new[] { 1.5411084478716004, 1.9207524361445685, 1.9665633325415057, 8.1607615344355029 }, new[] { 0.60176377921564494, 0.93140235143938344, 2.1931401525492786, 8.2732079185644256 } },
        };
        AssertParity(nObjectives: 4, k: 6, l: 4, xM4, refM4);
    }

    [Fact]
    public void Pareto_set_points_lie_on_ParetoFronts_analytical_surfaces()
    {
        // WFG4, WFG6, WFG7 all have exact distance optimal z_{k..n-1} = 0.35 -> sum (f_m / 2m)^2 == 1.
        foreach (int idx in new[] { 4, 6, 7 })
        {
            var prob = CreateWfg(idx, 3, 4, 6);
            var opt = new double[prob.NumberOfVariables];
            for (int i = 0; i < 4; i++) opt[i] = 0.4 * (2.0 * (i + 1));
            for (int i = 4; i < prob.NumberOfVariables; i++) opt[i] = 0.35 * (2.0 * (i + 1));
            var ind = new Individual(opt, 3);
            prob.Evaluate(ind);

            double sphere = 0.0;
            for (int m = 0; m < 3; m++)
            {
                double scaled = ind.Objectives[m] / (2.0 * (m + 1));
                sphere += scaled * scaled;
            }
            Assert.Equal(1.0, sphere, 10);
        }

        // ParetoFronts.WfgConcave lies on the same ellipsoid.
        foreach (var pt in ParetoFronts.WfgConcave(3, partitions: 6))
        {
            double s = 0.0;
            for (int m = 0; m < 3; m++)
                s += Math.Pow(pt[m] / (2.0 * (m + 1)), 2);
            Assert.Equal(1.0, s, 10);
        }

        // ParetoFronts.Wfg3 matches actual Wfg3Problem optimal points (x_{k..n-1} = 0.35).
        var wfg3 = new Wfg3Problem(3, k: 4, l: 6);
        var opt3 = new double[wfg3.NumberOfVariables];
        for (int m = 0; m < 4; m++) opt3[m] = (m < 2 ? 0.6 : 0.2) * (2.0 * (m + 1));
        for (int i = 4; i < wfg3.NumberOfVariables; i++) opt3[i] = 0.35 * (2.0 * (i + 1));
        var ind3 = new Individual(opt3, 3);
        wfg3.Evaluate(ind3);
        double distToWfg3Front = PerformanceIndicators.InvertedGenerationalDistance(
            ParetoFronts.Wfg3(3, 500),
            new[] { ind3.Objectives });
        Assert.True(distToWfg3Front < 0.02, $"distToWfg3Front={distToWfg3Front}");

        // Check ParetoFronts.Wfg(1..9) produce non-empty valid fronts.
        for (int idx = 1; idx <= 9; idx++)
        {
            var pf = ParetoFronts.Wfg(idx, 3, partitions: 6);
            Assert.NotEmpty(pf);
            Assert.All(pf, row => Assert.Equal(3, row.Length));
        }
        Assert.NotEmpty(ParetoFronts.WfgLinear(3, 4));
        Assert.NotEmpty(ParetoFronts.WfgConvex(3, 4));
    }

    [Fact]
    public void Unsga3Algorithm_solves_Wfg1_Wfg4_Wfg9_smoke()
    {
        var dirs = ReferenceDirections.DasDennis(3, 4);
        foreach (var prob in new WfgProblemBase[]
        {
            new Wfg1Problem(3, k: 4, l: 6),
            new Wfg4Problem(3, k: 4, l: 6),
            new Wfg9Problem(3, k: 4, l: 6),
        })
        {
            var res = new Unsga3Algorithm(dirs, populationSize: 16, seed: 7).Run(prob, 10);
            Assert.Equal(16, res.FinalPopulation.Count);
            Assert.NotEmpty(res.NonDominatedSolutions);
            Assert.All(res.NonDominatedSolutions, s =>
                Assert.All(s.Objectives, v => Assert.True(double.IsFinite(v))));
        }
    }

    private static void AssertParity(int nObjectives, int k, int l, double[][] inputs, double[][][] expectedAll)
    {
        for (int idx = 1; idx <= 9; idx++)
        {
            var prob = CreateWfg(idx, nObjectives, k, l);
            for (int p = 0; p < inputs.Length; p++)
            {
                var ind = new Individual(inputs[p], nObjectives);
                prob.Evaluate(ind);
                for (int m = 0; m < nObjectives; m++)
                {
                    Assert.Equal(expectedAll[idx - 1][p][m], ind.Objectives[m], precision: 10);
                }
            }
        }
    }
}
