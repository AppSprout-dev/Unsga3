namespace Unsga3.Tools.NdsBench;

internal readonly record struct ProvenanceResult(
    bool Ok,
    string Status,
    string? VerifiedValue,
    string Detail);

internal static class Provenance
{
    public static ProvenanceResult CheckUnsga3Sha(string claimed)
    {
        string embedded = BuildInfo.SourceRevisionId;
        if (!IsFullSha(embedded))
        {
            return new ProvenanceResult(
                true,
                "unverified",
                null,
                "SourceRevisionId was not embedded at build time");
        }

        if (!ShaEquals(claimed, embedded))
        {
            return new ProvenanceResult(
                false,
                "mismatch",
                embedded,
                $"--unsga3-sha does not match SourceRevisionId embedded at build time ({embedded})");
        }

        return new ProvenanceResult(
            true,
            "verified",
            embedded,
            "matched SourceRevisionId embedded at build time");
    }

    public static ProvenanceResult CheckBloodCases(string claimedBloodSha, string casesDir)
    {
        return CheckBloodDirectory(
            claimedBloodSha,
            casesDir,
            FixtureManifest.KnownCasesManifestSha256,
            FixtureManifest.KnownCaseCount,
            "cases");
    }

    public static ProvenanceResult CheckBloodBench(string claimedBloodSha, string benchDir)
    {
        return CheckBloodDirectory(
            claimedBloodSha,
            benchDir,
            FixtureManifest.KnownBenchManifestSha256,
            FixtureManifest.KnownBenchCount,
            "bench");
    }

    public static ProvenanceResult CheckBloodDirectory(
        string claimedBloodSha,
        string directory,
        string knownManifestSha256,
        int knownCount,
        string kind)
    {
        string computed = FixtureManifest.HashDirectory(directory);
        int count = FixtureManifest.CountNds(directory);

        if (!ShaEquals(claimedBloodSha, FixtureManifest.KnownBloodSha))
        {
            return new ProvenanceResult(
                true,
                "unverified",
                null,
                $"no fixture manifest hash is recorded for the supplied blood SHA; computed {kind} manifest hash is {computed}");
        }

        if (count != knownCount || !ShaEquals(computed, knownManifestSha256))
        {
            return new ProvenanceResult(
                false,
                "mismatch",
                computed,
                $"{kind} fixture manifest hash {computed} (count {count}) does not match blood {FixtureManifest.KnownBloodSha}");
        }

        return new ProvenanceResult(
            true,
            "verified",
            FixtureManifest.KnownBloodSha,
            $"{kind} fixture manifest hash matched blood {FixtureManifest.KnownBloodSha}");
    }

    public static bool IsFullSha(string? value) =>
        value is { Length: 40 } && value.All(Uri.IsHexDigit);

    public static bool ShaEquals(string left, string right) =>
        string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);
}
