using System.Globalization;
using System.Runtime.InteropServices;

namespace Unsga3.Tools.NdsBench;

internal sealed record MachineRecord(string Cpu, int Cores, string Ram, string Os);

internal static class MachineInfo
{
    public static MachineRecord Capture()
    {
        return new MachineRecord(
            ReadCpu(),
            Math.Max(1, Environment.ProcessorCount),
            ReadRam(),
            RuntimeInformation.OSDescription);
    }

    private static string ReadCpu()
    {
        if (OperatingSystem.IsLinux() && File.Exists("/proc/cpuinfo"))
        {
            foreach (string line in File.ReadLines("/proc/cpuinfo"))
            {
                if (line.StartsWith("model name", StringComparison.OrdinalIgnoreCase)
                    || line.StartsWith("Hardware", StringComparison.OrdinalIgnoreCase))
                {
                    int colon = line.IndexOf(':');
                    if (colon >= 0)
                    {
                        string value = line[(colon + 1)..].Trim();
                        if (value.Length > 0)
                            return value;
                    }
                }
            }
        }

        string? identifier = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER");
        if (!string.IsNullOrWhiteSpace(identifier))
            return identifier.Trim();

        return RuntimeInformation.ProcessArchitecture.ToString();
    }

    private static string ReadRam()
    {
        if (OperatingSystem.IsLinux() && File.Exists("/proc/meminfo"))
        {
            foreach (string line in File.ReadLines("/proc/meminfo"))
            {
                if (!line.StartsWith("MemTotal:", StringComparison.Ordinal))
                    continue;
                string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2
                    && long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long kib))
                {
                    double gib = kib / (1024.0 * 1024.0);
                    return gib.ToString("F1", CultureInfo.InvariantCulture) + " GiB";
                }
            }
        }

        long bytes = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        if (bytes > 0)
        {
            double gib = bytes / (1024.0 * 1024.0 * 1024.0);
            return gib.ToString("F1", CultureInfo.InvariantCulture) + " GiB";
        }

        return "unknown";
    }
}
