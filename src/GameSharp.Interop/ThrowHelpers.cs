using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace GameSharp.Interop;

internal static class ThrowHelpers
{
    [StackTraceHidden, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void ThrowNodeUnclaimedIf([DoesNotReturnIf(true)] bool condition, string? paramName)
    {
        if (condition)
        {
            ThrowNodeUnclaimed(paramName);
        }
    }

    [DoesNotReturn, StackTraceHidden, MethodImpl(MethodImplOptions.NoInlining)]
    public static void ThrowNodeUnclaimed(string? paramName)
    {
        throw new ArgumentException("Cannot modify a node that is not claimed by the current thread.", paramName);
    }

    [DoesNotReturn, StackTraceHidden, MethodImpl(MethodImplOptions.NoInlining)]
    public static void ThrowCountOutOfRange(int count, string? paramName)
    {
        throw new ArgumentOutOfRangeException(paramName, count, "The count must be a positive integer less than or equal to 65535.");
    }

    [DoesNotReturn, StackTraceHidden, MethodImpl(MethodImplOptions.NoInlining)]
    public static void ThrowHeapCapacityExhaustedException()
    {
        throw new OutOfMemoryException("The heap has exhausted its capacity and cannot allocate any more nodes.");
    }

    [StackTraceHidden, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void ThrowHeapCapacityExhaustedIf([DoesNotReturnIf(true)] bool condition)
    {
        if (condition)
        {
            ThrowHeapCapacityExhaustedException();
        }
    }
}
