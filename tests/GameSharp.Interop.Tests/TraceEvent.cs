using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace GameSharp.Interop.Tests;

internal record TraceEvent
{
    public DateTime Timestamp { get; init; }
    public TraceOp Operation { get; init; }
    public uint AllocationID { get; init; }
    public nuint Address { get; init; }
    public nuint ByteLength { get; init; }
    public int ManagedThreadID { get; init; }
    public TimeSpan CompletionTime { get; init; }

    [ThreadStatic]
    private static long _threadStartTicks;

    [ThreadStatic]
    private static DateTime _threadStartTime;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void BeginTrace()
    {
        _threadStartTime = DateTime.UtcNow;
        _threadStartTicks = Stopwatch.GetTimestamp();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static TraceEvent EndTrace(TraceOp operation, uint allocationID, nuint address, nuint byteLength) => new()
    {
        Timestamp = _threadStartTime,
        Operation = operation,
        AllocationID = allocationID,
        Address = address,
        ByteLength = byteLength,
        ManagedThreadID = Environment.CurrentManagedThreadId,
        CompletionTime = Stopwatch.GetElapsedTime(_threadStartTicks)
    };
}