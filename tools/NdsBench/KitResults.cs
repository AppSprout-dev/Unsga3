using System.Text.Json;

namespace Unsga3.Tools.NdsBench;

internal static class KitResults
{
    public const string KitTag = "bench-kit-v1.1";

    public static void Write(
        string path,
        string port,
        string portSha,
        MachineRecord machine,
        IReadOnlyDictionary<string, string> toolchain,
        IReadOnlyList<Dictionary<string, object?>> cells)
    {
        var payload = new Dictionary<string, object?>
        {
            ["port"] = port,
            ["port_sha"] = portSha,
            ["kit_tag"] = KitTag,
            ["machine"] = new Dictionary<string, object?>
            {
                ["cpu"] = machine.Cpu,
                ["cores"] = machine.Cores,
                ["ram"] = machine.Ram,
                ["os"] = machine.Os,
            },
            ["toolchain"] = toolchain,
            ["cells"] = cells,
            ["parity"] = new Dictionary<string, object?>
            {
                ["cases"] = 148,
                ["match"] = 0,
                ["mismatch"] = 0,
                ["pending"] = 148,
                ["exceptions"] = Array.Empty<object>(),
            },
        };

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }) + "\n");
    }
}
