using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.Reflection;
using System.Runtime.CompilerServices;
using Unsga3.Algorithm;
using Unsga3.Core;

namespace Unsga3.Tools.NdsBench;

internal enum OptimizationTier
{
    Unknown = 0,
    MinOptJitted = 1,
    Optimized = 2,
    QuickJitted = 3,
    OptimizedTier1 = 4,
    OptimizedTier1OSR = 5,
    QuickJittedInstrumented = 6,
    OptimizedTier1Instrumented = 7,
}

internal sealed record MethodTier(string Method, string Tier, bool SteadyOptimized);

internal sealed record TierSnapshot(
    bool DetectionAvailable,
    string Status,
    IReadOnlyList<MethodTier> Methods,
    string Detail);

internal sealed class JitTierListener : EventListener
{
    public const string ProviderName = "Microsoft-Windows-DotNETRuntime";
    public const EventKeywords JitKeyword = (EventKeywords)0x10;

    private readonly object gate = new();
    private readonly Dictionary<string, OptimizationTier> latest = new(StringComparer.Ordinal);
    private bool providerSeen;
    private bool verboseLoadSeen;

    public bool ProviderSeen
    {
        get { lock (gate) return providerSeen; }
    }

    public bool VerboseLoadSeen
    {
        get { lock (gate) return verboseLoadSeen; }
    }

    protected override void OnEventSourceCreated(EventSource eventSource)
    {
        if (eventSource.Name != ProviderName)
            return;

        lock (gate)
            providerSeen = true;

        EnableEvents(eventSource, EventLevel.Verbose, JitKeyword);
    }

    protected override void OnEventWritten(EventWrittenEventArgs eventData)
    {
        if (eventData.EventName is null
            || !eventData.EventName.StartsWith("MethodLoadVerbose", StringComparison.Ordinal))
        {
            return;
        }

        if (eventData.PayloadNames is null || eventData.Payload is null)
            return;

        string ns = "";
        string name = "";
        string tierPayload = "";
        int flags = 0;
        bool haveFlags = false;
        for (int i = 0; i < eventData.PayloadNames.Count; i++)
        {
            string key = eventData.PayloadNames[i];
            object? value = eventData.Payload[i];
            switch (key)
            {
                case "MethodNamespace":
                    ns = value?.ToString() ?? "";
                    break;
                case "MethodName":
                    name = value?.ToString() ?? "";
                    break;
                case "OptimizationTier":
                    tierPayload = value?.ToString() ?? "";
                    break;
                case "MethodFlags":
                    haveFlags = TryInt(value, out flags);
                    break;
                default:
                    break;
            }
        }

        if (!IsTracked(ns, name))
            return;

        OptimizationTier tier = ParseTier(tierPayload, haveFlags, flags);
        lock (gate)
        {
            verboseLoadSeen = true;
            latest[ns + "." + name] = tier;
        }
    }

    public TierSnapshot Snapshot()
    {
        lock (gate)
        {
            if (!providerSeen || !verboseLoadSeen)
            {
                return new TierSnapshot(
                    false,
                    "unverified",
                    Array.Empty<MethodTier>(),
                    "tier: unverified");
            }

            var methods = new List<MethodTier>();
            foreach (string method in TrackedMethods)
            {
                if (!latest.TryGetValue(method, out OptimizationTier tier))
                {
                    methods.Add(new MethodTier(method, "not separately jitted", true));
                    continue;
                }

                methods.Add(new MethodTier(method, tier.ToString(), IsSteadyOptimized(tier)));
            }

            MethodTier? sort = methods.Find(m => m.Method == "Unsga3.Core.NonDominatedSort.Sort");
            bool sortOk = sort is { SteadyOptimized: true }
                && sort.Tier != "not separately jitted";
            bool calleesOk = methods.TrueForAll(m => m.SteadyOptimized);
            string status = sortOk && calleesOk ? "tier-1" : "not-tier-1";
            string detail = string.Join(
                "; ",
                methods.Select(m => m.Method + "=" + m.Tier));
            return new TierSnapshot(true, status, methods, detail);
        }
    }

    public static bool IsSteadyOptimized(OptimizationTier tier) =>
        tier is OptimizationTier.Optimized
            or OptimizationTier.OptimizedTier1
            or OptimizationTier.OptimizedTier1Instrumented;

    public static OptimizationTier DecodeMethodFlags(int methodFlags) =>
        (OptimizationTier)((methodFlags >> 7) & 0x7);

    internal static readonly string[] TrackedMethods =
    [
        "Unsga3.Core.NonDominatedSort.Sort",
        "Unsga3.Core.NonDominatedSort.SortCore",
        "Unsga3.Core.NonDominatedSort.CompareConstraintDominated",
        "Unsga3.Core.NonDominatedSort.ComparePareto",
    ];

    private static bool IsTracked(string ns, string name) =>
        ns == "Unsga3.Core.NonDominatedSort"
        && name is "Sort" or "SortCore" or "CompareConstraintDominated" or "ComparePareto";

    private static OptimizationTier ParseTier(string payload, bool haveFlags, int flags)
    {
        if (payload.Length > 0)
        {
            if (Enum.TryParse(payload, ignoreCase: true, out OptimizationTier named))
                return named;
            if (int.TryParse(payload, out int numeric) && Enum.IsDefined(typeof(OptimizationTier), numeric))
                return (OptimizationTier)numeric;
        }

        if (haveFlags)
            return DecodeMethodFlags(flags);

        return OptimizationTier.Unknown;
    }

    private static bool TryInt(object? value, out int result)
    {
        switch (value)
        {
            case int i:
                result = i;
                return true;
            case uint u:
                result = unchecked((int)u);
                return true;
            case long l:
                result = unchecked((int)l);
                return true;
            default:
                return int.TryParse(value?.ToString(), out result);
        }
    }
}

internal static class TierWarmup
{
    public const int MinCalls = 50;
    public const int MinMilliseconds = 1000;
    public const int StableCalls = 20;
    public const int SettleMilliseconds = 250;
    public const int MaxMilliseconds = 20000;

    public static WarmupResult Warm(JitTierListener listener, IReadOnlyList<Individual> population, int minCalls)
    {
        int floor = Math.Max(MinCalls, minCalls);
        var clock = Stopwatch.StartNew();
        int calls = 0;
        int sink = 0;
        TouchSortBody(population);

        while (calls < floor || clock.ElapsedMilliseconds < MinMilliseconds)
        {
            sink ^= Invoke(population);
            calls++;
            if (clock.ElapsedMilliseconds > MaxMilliseconds && calls >= floor)
                break;
        }

        for (int i = 0; i < StableCalls; i++)
        {
            sink ^= Invoke(population);
            calls++;
        }

        Thread.Sleep(SettleMilliseconds);

        TierSnapshot snapshot = listener.Snapshot();
        while (!IsReady(snapshot) && clock.ElapsedMilliseconds < MaxMilliseconds)
        {
            sink ^= Invoke(population);
            calls++;
            if ((calls & 15) == 0)
            {
                Thread.Sleep(SettleMilliseconds);
                snapshot = listener.Snapshot();
            }
        }

        Thread.Sleep(SettleMilliseconds);
        snapshot = listener.Snapshot();
        GC.KeepAlive(sink);
        return new WarmupResult(calls, clock.Elapsed.TotalMilliseconds, snapshot);
    }

    public static string? RefuseUnlessSteadyTier1(TierSnapshot snapshot)
    {
        if (!snapshot.DetectionAvailable)
            return "tier: unverified";

        MethodTier? sort = null;
        foreach (MethodTier method in snapshot.Methods)
        {
            if (method.Method == "Unsga3.Core.NonDominatedSort.Sort")
                sort = method;
        }

        if (sort is null || sort.Tier == "not separately jitted" || !sort.SteadyOptimized)
        {
            string tier = sort?.Tier ?? "missing";
            return $"NonDominatedSort.Sort is not at steady-state tier-1 (observed {tier}). {snapshot.Detail}";
        }

        foreach (MethodTier method in snapshot.Methods)
        {
            if (!method.SteadyOptimized)
                return $"{method.Method} is not at steady-state tier-1 (observed {method.Tier}). {snapshot.Detail}";
        }

        return null;
    }

    private static bool IsReady(TierSnapshot snapshot) => RefuseUnlessSteadyTier1(snapshot) is null;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static List<List<int>> CallSort(IReadOnlyList<Individual> population) =>
        NonDominatedSort.Sort(population);

    // Direct calls can inline Sort into the harness. A reflective call forces a
    // standalone JIT body so MethodLoadVerbose can report Sort's own tier.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void TouchSortBody(IReadOnlyList<Individual> population)
    {
        MethodInfo sort = typeof(NonDominatedSort).GetMethod(
            nameof(NonDominatedSort.Sort),
            BindingFlags.Public | BindingFlags.Static)!;
        object? fronts = sort.Invoke(null, [population]);
        GC.KeepAlive(fronts);
    }

    private static int Invoke(IReadOnlyList<Individual> population)
    {
        List<List<int>> fronts = CallSort(population);
        int sink = fronts.Count;
        if (fronts.Count > 0)
            sink ^= fronts[0].Count;
        return sink;
    }
}

internal readonly record struct WarmupResult(int Calls, double Milliseconds, TierSnapshot Tier);
