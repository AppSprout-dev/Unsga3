using System.Diagnostics;
using Unsga3.Tools.NdsBench;

namespace Unsga3.Tools.NdsBench.Tests;

public class TierWarmupTests
{
    [Fact]
    public void Method_flags_decode_quick_jit_and_tier1()
    {
        Assert.Equal(OptimizationTier.QuickJitted, JitTierListener.DecodeMethodFlags(392));
        Assert.Equal(OptimizationTier.OptimizedTier1, JitTierListener.DecodeMethodFlags(520));
        Assert.False(JitTierListener.IsSteadyOptimized(OptimizationTier.QuickJitted));
        Assert.False(JitTierListener.IsSteadyOptimized(OptimizationTier.OptimizedTier1OSR));
        Assert.True(JitTierListener.IsSteadyOptimized(OptimizationTier.OptimizedTier1));
        Assert.True(JitTierListener.IsSteadyOptimized(OptimizationTier.Optimized));
    }

    [Fact]
    public void Missing_tier_detection_is_refused()
    {
        var snapshot = new TierSnapshot(false, "unverified", Array.Empty<MethodTier>(), "tier: unverified");
        Assert.Equal("tier: unverified", TierWarmup.RefuseUnlessSteadyTier1(snapshot));
    }

    [Fact]
    public void Tier_probe_fails_when_tiered_compilation_cannot_reach_tier1()
    {
        string dll = Path.Combine(AppContext.BaseDirectory, "NdsBench.dll");
        Assert.True(File.Exists(dll), "NdsBench.dll was not copied beside the test assembly.");

        var start = new ProcessStartInfo
        {
            FileName = "dotnet",
            ArgumentList = { "exec", dll, "tier-probe" },
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.Environment["DOTNET_TieredCompilation"] = "1";
        start.Environment["DOTNET_TieredPGO"] = "0";
        start.Environment["DOTNET_TC_QuickJitForLoops"] = "1";
        start.Environment["DOTNET_TC_CallCountThreshold"] = "7FFFFFFF";

        using Process process = Process.Start(start)!;
        string stdout = process.StandardOutput.ReadToEnd();
        string stderr = process.StandardError.ReadToEnd();
        Assert.True(process.WaitForExit(60000), "tier-probe did not exit.");
        Assert.NotEqual(0, process.ExitCode);
        string text = stdout + stderr;
        Assert.Contains("not at steady-state tier-1", text, StringComparison.Ordinal);
    }
}
