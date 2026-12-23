using System.Buffers;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text;

namespace GameSharp.Interop.Tests;

internal sealed class FileWriter(string path) : IBufferWriter<char>, IDisposable
{
    private readonly StreamWriter _writer = new(path, append: false, encoding: Encoding.UTF8);
    private readonly char[] _buffer = GC.AllocateUninitializedArray<char>(4096);
    private int _index;

    public void Advance(int count)
    {
        ThrowIfCountIsOutOfBounds(count);
        _index += count;
    }

    public Memory<char> GetMemory(int sizeHint = 0)
    {
        EnsureCapacity(sizeHint);
        return _buffer.AsMemory(_index);
    }

    public Span<char> GetSpan(int sizeHint = 0)
    {
        EnsureCapacity(sizeHint);
        return _buffer.AsSpan(_index);
    }

    public void Dispose()
    {
        Flush();
        _writer.Dispose();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Flush()
    {
        if (_index > 0)
        {
            FlushImpl();
        }
    }

    private void FlushImpl()
    {
        _writer.Write(_buffer, 0, _index);
        _index = 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void EnsureCapacity(int sizeHint, [CallerArgumentExpression(nameof(sizeHint))] string? paramName = null)
    {
        long requiredCapacity = _index + (sizeHint == 0 ? 1L : (uint)sizeHint);
        if (requiredCapacity > _buffer.Length)
        {
            ThrowIfRequestedRangeUnsatifible(sizeHint, paramName);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool CountExceedsBufferCapacity(int count)
    {
        return (count + _index) > _buffer.Length;
    }

    [StackTraceHidden]
    private void ThrowIfRequestedRangeUnsatifible(int requestedCapacity, string? paramName)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(requestedCapacity, paramName);
        Flush();
        if (CountExceedsBufferCapacity(requestedCapacity))
        {
            ThrowOutOfMemoryException();
        }
    }

    [StackTraceHidden, MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ThrowIfCountIsOutOfBounds(int count, [CallerArgumentExpression(nameof(count))] string? paramName = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count, paramName);
        if (CountExceedsBufferCapacity(count))
        {
            ThrowArgumentOutOfRangeException(paramName);
        }
    }

    [DoesNotReturn, MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowArgumentOutOfRangeException(string? paramName)
    {
        throw new ArgumentOutOfRangeException(paramName);
    }

    [DoesNotReturn, MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowOutOfMemoryException()
    {
        throw new OutOfMemoryException();
    }
}
