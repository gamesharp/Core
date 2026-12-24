using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace GameSharp;

internal static class ThrowHelpers
{
    [StackTraceHidden, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void ReleaseAndThrowIfFailed(this SafeHandle handle, int errorCode, bool hasRef)
    {
        if (Marshal.GetExceptionForHR(errorCode) is Exception exception)
        {
            ReleaseAndThrow(handle, hasRef, exception);
        }
    }

    [StackTraceHidden, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void ThrowIfIndexOutOfRange(int index, int length, [CallerArgumentExpression(nameof(index))] string? paramName = null)
    {
        if ((uint)index >= (uint)length)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index, paramName);
            IndexOutOfRange(index, paramName);
        }
    }

    [StackTraceHidden, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void ThrowIfDestinationTooSmall(int count, int length, [CallerArgumentExpression(nameof(count))] string? paramName = null)
    {
        if ((uint)count > (uint)length)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(count, paramName);
            DestinationTooSmall(paramName);
        }
    }

    [DoesNotReturn, StackTraceHidden, MethodImpl(MethodImplOptions.NoInlining)]
    public static void Throw<T>() where T : Exception, new()
    {
        throw new T();
    }

    [DoesNotReturn, MethodImpl(MethodImplOptions.NoInlining)]
    private static void ReleaseAndThrow(SafeHandle handle, bool hasRef, Exception exception)
    {
        handle.Release(hasRef);
        throw exception;
    }

    [DoesNotReturn, MethodImpl(MethodImplOptions.NoInlining)]
    private static void IndexOutOfRange(int index, string? paramName)
    {
        throw new ArgumentOutOfRangeException(paramName);
    }

    [DoesNotReturn, MethodImpl(MethodImplOptions.NoInlining)]
    private static void DestinationTooSmall(string? paramName)
    {
        throw new ArgumentException("The destination is not large enough to hold the copied data.", paramName);
    }
}
