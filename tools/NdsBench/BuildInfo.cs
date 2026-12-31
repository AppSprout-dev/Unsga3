using System.Diagnostics;
using System.Reflection;

namespace Unsga3.Tools.NdsBench;

internal static class BuildInfo
{
    public static string Configuration =>
        string.IsNullOrWhiteSpace(BuildStamp.Configuration) ? "unknown" : BuildStamp.Configuration;

    public static string SourceRevisionId =>
        string.IsNullOrWhiteSpace(BuildStamp.SourceRevisionId) ? "unknown" : BuildStamp.SourceRevisionId;

    public static bool IsOptimizedRelease()
    {
        return IsOptimizedRelease(Configuration, JitOptimizerDisabled(), DebugDefined());
    }

    internal static bool IsOptimizedRelease(string configuration, bool jitOptimizerDisabled, bool debugDefined)
    {
        if (debugDefined)
            return false;
        if (!string.Equals(configuration, "Release", StringComparison.OrdinalIgnoreCase))
            return false;
        return !jitOptimizerDisabled;
    }

    public static string? RefuseBenchUnlessOptimizedRelease()
    {
        if (IsOptimizedRelease())
            return null;
        return
            $"bench requires an optimized Release build; this binary reports configuration '{Configuration}'" +
            (JitOptimizerDisabled() ? " with the JIT optimizer disabled" : "") +
            (DebugDefined() ? " and DEBUG defined" : "") +
            ".";
    }

    private static bool JitOptimizerDisabled()
    {
        DebuggableAttribute? debuggable = typeof(BuildInfo).Assembly.GetCustomAttribute<DebuggableAttribute>();
        return debuggable is { IsJITOptimizerDisabled: true };
    }

    private static bool DebugDefined()
    {
#if DEBUG
        return true;
#else
        return false;
#endif
    }
}
