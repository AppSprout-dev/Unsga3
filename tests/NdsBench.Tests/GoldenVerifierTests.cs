using Unsga3.Core;
using Unsga3.Tools.NdsBench;

namespace Unsga3.Tools.NdsBench.Tests;

public class GoldenVerifierTests
{
    [Fact]
    public void Verify_accepts_recomputed_goldens()
    {
        using TempCorpus corpus = TempCorpus.CreateSortAssignsRankZero();
        using var error = new StringWriter();
        using var output = new StringWriter();

        int code = GoldenVerifier.VerifyDirectory(corpus.CasesDir, corpus.GoldensDir, requiredCount: 1, error, output);

        Assert.Equal(0, code);
        Assert.Contains("recomputing NonDominatedSort.Sort", output.ToString(), StringComparison.Ordinal);
        Assert.Equal("", error.ToString());
    }

    [Fact]
    public void Verify_rejects_tampered_golden()
    {
        using TempCorpus corpus = TempCorpus.CreateSortAssignsRankZero();
        File.WriteAllText(Path.Combine(corpus.GoldensDir, "sort_assigns_rank_zero.json"), "[[0,1,3],[2]]\n");
        using var error = new StringWriter();
        using var output = new StringWriter();

        int code = GoldenVerifier.VerifyDirectory(corpus.CasesDir, corpus.GoldensDir, requiredCount: 1, error, output);

        Assert.Equal(1, code);
        Assert.Contains("sort_assigns_rank_zero", error.ToString(), StringComparison.Ordinal);
    }
}

public class ProvenanceTests
{
    [Fact]
    public void Unsga3_sha_mismatch_fails_when_build_sha_is_embedded()
    {
        if (!Provenance.IsFullSha(BuildInfo.SourceRevisionId))
            return;

        ProvenanceResult result = Provenance.CheckUnsga3Sha("0000000000000000000000000000000000000000");
        Assert.False(result.Ok);
        Assert.Equal("mismatch", result.Status);
    }

    [Fact]
    public void Unsga3_sha_match_succeeds_when_build_sha_is_embedded()
    {
        if (!Provenance.IsFullSha(BuildInfo.SourceRevisionId))
        {
            ProvenanceResult missing = Provenance.CheckUnsga3Sha("383392d18d19e70d94eefd887abb104217595782");
            Assert.False(missing.Ok);
            Assert.Equal("missing", missing.Status);
            Assert.Null(missing.VerifiedValue);
            return;
        }

        ProvenanceResult result = Provenance.CheckUnsga3Sha(BuildInfo.SourceRevisionId);
        Assert.True(result.Ok);
        Assert.Equal("verified", result.Status);
        Assert.Equal(BuildInfo.SourceRevisionId, result.VerifiedValue);
    }

    [Fact]
    public void Unknown_blood_sha_is_a_hard_error()
    {
        using TempCorpus corpus = TempCorpus.CreateSortAssignsRankZero();
        ProvenanceResult result = Provenance.CheckBloodCases(
            "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
            corpus.CasesDir);

        Assert.False(result.Ok);
        Assert.Equal("unknown", result.Status);
        Assert.Null(result.VerifiedValue);
        Assert.Contains("unknown or wrong blood SHA", result.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_embedded_git_sha_is_a_hard_error()
    {
        ProvenanceResult result = Provenance.CheckUnsga3Sha("383392d18d19e70d94eefd887abb104217595782");
        if (Provenance.IsFullSha(BuildInfo.SourceRevisionId))
        {
            Assert.False(result.Ok);
            Assert.Equal("mismatch", result.Status);
            return;
        }

        Assert.False(result.Ok);
        Assert.Equal("missing", result.Status);
    }

    [Fact]
    public void Known_blood_sha_rejects_wrong_cases_hash()
    {
        using TempCorpus corpus = TempCorpus.CreateSortAssignsRankZero();
        ProvenanceResult result = Provenance.CheckBloodCases(FixtureManifest.KnownBloodSha, corpus.CasesDir);

        Assert.False(result.Ok);
        Assert.Equal("mismatch", result.Status);
    }
}

public class BuildInfoTests
{
    [Fact]
    public void Optimized_release_requires_release_configuration_and_enabled_jit()
    {
        Assert.True(BuildInfo.IsOptimizedRelease("Release", jitOptimizerDisabled: false, debugDefined: false));
        Assert.False(BuildInfo.IsOptimizedRelease("Debug", jitOptimizerDisabled: false, debugDefined: false));
        Assert.False(BuildInfo.IsOptimizedRelease("Release", jitOptimizerDisabled: true, debugDefined: false));
        Assert.False(BuildInfo.IsOptimizedRelease("Release", jitOptimizerDisabled: false, debugDefined: true));
    }
}

public class PublicNameTests
{
    [Fact]
    public void Of_strips_directories()
    {
        Assert.Equal("bench-net10.0.json", PublicName.Of("/tmp/secret-user/bench-net10.0.json"));
        Assert.Equal("golden_csharp.zip", PublicName.Of(@"C:\Users\someone\golden_csharp.zip"));
    }
}

internal sealed class TempCorpus : IDisposable
{
    public required string Root { get; init; }
    public required string CasesDir { get; init; }
    public required string GoldensDir { get; init; }

    public static TempCorpus CreateSortAssignsRankZero()
    {
        string root = Path.Combine(Path.GetTempPath(), "ndsbench-tests-" + Guid.NewGuid().ToString("N"));
        string cases = Path.Combine(root, "cases");
        string goldens = Path.Combine(root, "goldens");
        Directory.CreateDirectory(cases);
        Directory.CreateDirectory(goldens);

        File.WriteAllText(
            Path.Combine(cases, "sort_assigns_rank_zero.nds"),
            """
            # nds-fixture 1
            n 4
            m 2
            1 3 0
            2 2 0
            3 1 0
            3 3 0
            """);

        NdsFixture fixture = NdsFixture.Load(Path.Combine(cases, "sort_assigns_rank_zero.nds"));
        List<List<int>> fronts = NonDominatedSort.Sort(fixture.BuildPopulation());
        File.WriteAllText(Path.Combine(goldens, "sort_assigns_rank_zero.json"), FormatFronts(fronts));

        return new TempCorpus { Root = root, CasesDir = cases, GoldensDir = goldens };
    }

    public void Dispose()
    {
        if (Directory.Exists(Root))
            Directory.Delete(Root, recursive: true);
    }

    private static string FormatFronts(List<List<int>> fronts)
    {
        var parts = fronts.Select(front => "[" + string.Join(",", front) + "]");
        return "[" + string.Join(",", parts) + "]\n";
    }
}
