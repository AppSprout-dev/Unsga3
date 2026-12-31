using System.Security.Cryptography;
using System.Text;

namespace Unsga3.Tools.NdsBench;

internal static class FixtureManifest
{
    public const string KnownBloodSha = "9609f93faa6afc3f1ae404401979c4b7201ce131";
    public const string KnownCasesManifestSha256 = "27aec571e6ee19ce32e325172f028d96ee392bd6b1be9fa4e01dc49086cfb639";
    public const string KnownBenchManifestSha256 = "ea81967b28dcafcf75ccbb9620f1f7d1e6c4f3cc2d8bf1f09bc3c1e29c30b380";
    public const int KnownCaseCount = 148;
    public const int KnownBenchCount = 3;

    public static string HashDirectory(string directory)
    {
        if (!Directory.Exists(directory))
            throw new DirectoryNotFoundException($"fixtures directory '{PublicName.Of(directory)}' was not found.");

        string[] files = Directory.GetFiles(directory, "*.nds");
        Array.Sort(files, StringComparer.Ordinal);
        var lines = new StringBuilder();
        foreach (string path in files)
        {
            lines.Append(Sha256File(path));
            lines.Append("  ");
            lines.Append(Path.GetFileName(path));
            lines.Append('\n');
        }

        return Sha256Text(lines.ToString());
    }

    public static int CountNds(string directory) =>
        Directory.Exists(directory) ? Directory.GetFiles(directory, "*.nds").Length : 0;

    public static string Sha256File(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    public static string Sha256Text(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
}
