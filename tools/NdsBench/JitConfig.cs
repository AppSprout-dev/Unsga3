using System.Globalization;
using System.Runtime.InteropServices;

namespace Unsga3.Tools.NdsBench;

internal sealed record JitConfiguration(
    string RuntimeVersion,
    string FrameworkDescription,
    string TieredCompilation,
    string TieredPgo,
    string QuickJitForLoops,
    string ReadyToRun,
    string DotnetOverrides);

internal static class JitConfig
{
    public static JitConfiguration Capture()
    {
        return new JitConfiguration(
            Environment.Version.ToString(),
            RuntimeInformation.FrameworkDescription,
            Effective("DOTNET_TieredCompilation", "COMPlus_TieredCompilation", "System.Runtime.TieredCompilation", "1"),
            Effective("DOTNET_TieredPGO", "COMPlus_TieredPGO", "System.Runtime.TieredPGO", "1"),
            Effective("DOTNET_TC_QuickJitForLoops", "COMPlus_TC_QuickJitForLoops", "System.Runtime.TieredCompilation.QuickJitForLoops", "1"),
            Effective("DOTNET_ReadyToRun", "COMPlus_ReadyToRun", "System.Runtime.ReadyToRun", "1"),
            FormatOverrides());
    }

    private static string Effective(string primary, string legacy, string switchName, string defaultValue)
    {
        string? env = Environment.GetEnvironmentVariable(primary);
        if (string.IsNullOrWhiteSpace(env))
            env = Environment.GetEnvironmentVariable(legacy);
        if (!string.IsNullOrWhiteSpace(env))
            return env.Trim();

        if (AppContext.TryGetSwitch(switchName, out bool enabled))
            return enabled ? "1" : "0";

        return defaultValue;
    }

    private static string FormatOverrides()
    {
        var parts = new List<string>();
        foreach (System.Collections.DictionaryEntry entry in Environment.GetEnvironmentVariables())
        {
            string key = entry.Key?.ToString() ?? "";
            if (!key.StartsWith("DOTNET_", StringComparison.OrdinalIgnoreCase)
                && !key.StartsWith("COMPlus_", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!IsJitOverride(key))
                continue;

            string value = entry.Value?.ToString() ?? "";
            parts.Add(key + "=" + value);
        }

        parts.Sort(StringComparer.OrdinalIgnoreCase);
        return parts.Count == 0 ? "none" : string.Join(",", parts);
    }

    private static bool IsJitOverride(string key)
    {
        return key.Contains("Tiered", StringComparison.OrdinalIgnoreCase)
            || key.Contains("QuickJit", StringComparison.OrdinalIgnoreCase)
            || key.Contains("ReadyToRun", StringComparison.OrdinalIgnoreCase)
            || key.Contains("TC_", StringComparison.OrdinalIgnoreCase)
            || key.Contains("PGO", StringComparison.OrdinalIgnoreCase)
            || key.Contains("MinOpts", StringComparison.OrdinalIgnoreCase)
            || key.Contains("JIT", StringComparison.OrdinalIgnoreCase);
    }

    public static string FormatMilliseconds(double milliseconds) =>
        milliseconds.ToString("F1", CultureInfo.InvariantCulture);
}
