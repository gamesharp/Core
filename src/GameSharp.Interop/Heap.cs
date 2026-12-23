using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.ConstrainedExecution;
using System.Runtime.InteropServices;

namespace GameSharp.Interop;

/// <summary>
/// Provides thread-safe allocation and disposal of fixed-stride elements from a contiguous heap region.
/// </summary>
public abstract class Heap : CriticalFinalizerObject, IDisposable
{
    private const ulong DisposalRequestedMask = 1UL << 63;
    private HeapPage? _head;
    private HeapPage? _mid;
    private readonly Lock _syncRoot = new();
    private ulong _elementCount;
    private int _pageCount;

    /// <summary>
    /// Gets the memory address.
    /// </summary>
    protected abstract nuint Address { get; }

    /// <summary>
    /// Gets the number of bytes between consecutive elements.
    /// </summary>
    protected abstract uint Stride { get; }

    /// <summary>
    /// Gets the maximum number of elements the heap can contain.
    /// </summary>
    protected abstract uint Capacity { get; }

    /// <summary>
    /// Releases resources held by this instance during garbage collection.
    /// </summary>
    ~Heap()
    {
        Dispose(disposing: false);
    }

    /// <summary>
    /// Allocates capacity for the specified number of elements and returns a safe handle to the allocated region.
    /// </summary>
    /// <param name="count">The number of elements to allocate.</param>
    /// <returns>A safe handle to the allocated heap node.</returns>
    public SafeHandle Alloc(int count)
    {
        ushort truncCount = GetTruncatedCount(count);
        ReserveCapacity(truncCount);
        try
        {
            if (!TryAllocFromExisting(truncCount, out nuint address, out HeapPage? currEnd))
            {
                address = AllocFromNew(truncCount, currEnd);
            }

            return new HeapNodeSafeHandle(this, (nint)address);
        }
        catch
        {
            FreeCapacity(truncCount);
            throw;
        }
    }

    /// <inheritdoc/>
    [SkipLocalsInit]
    public void Dispose()
    {
        ulong newCount, currCount = Volatile.Read(ref _elementCount), prevCount;
        do
        {
            if ((currCount & DisposalRequestedMask) != 0)
            {
                newCount = currCount;
                break;
            }

            newCount = currCount | DisposalRequestedMask;
            (currCount, prevCount) = (Interlocked.CompareExchange(ref _elementCount, newCount, currCount), currCount);
        }
        while (currCount != prevCount);
        if ((newCount & ~DisposalRequestedMask) == 0)
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }

    /// <inheritdoc cref="IDisposable.Dispose"/>
    /// <param name="disposing"><see langword="true"/> to dispose managed resources; <see langword="false"/> to dispose unmanaged resources only.</param>
    protected abstract void Dispose(bool disposing);

    internal bool Free(nuint address)
    {
        HeapPage? chunk = Volatile.Read(in _mid);
        if (chunk is null)
        {
            return false;
        }

        if (TryFreeFrom(chunk, address))
        {
            return true;
        }

        chunk = Volatile.Read(in _head);
        if (chunk is not null && TryFreeFrom(chunk, address))
        {
            return true;
        }

        lock (_syncRoot)
        {
            chunk = _head;
            while (chunk is { })
            {
                if (chunk.Head <= address && address < chunk.Tail && chunk.TryFree(address, out HeapNode node))
                {
                    FreeCapacity(node.Count);
                    return true;
                }

                chunk = chunk.Next;
            }
        }

        return false;
    }

    private bool TryFreeFrom(HeapPage chunk, nuint address)
    {
        HeapPage? curr = chunk;
        do
        {
            if (curr.Head > address)
            {
                curr = Volatile.Read(in curr.Previous);
                continue;
            }
            else if (curr.Tail <= address)
            {
                curr = Volatile.Read(in curr.Next);
                continue;
            }
            else if (curr.TryFree(address, out HeapNode node))
            {
                FreeCapacity(node.Count);
                return true;
            }

            return false;
        }
        while (curr is { });
        return false;
    }

    [StackTraceHidden, MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ushort GetTruncatedCount(int count, [CallerArgumentExpression(nameof(count))] string? paramName = null)
    {
        ArgumentOutOfRangeException.ThrowIfZero(count, paramName);
        if ((uint)count > ushort.MaxValue)
        {
            ThrowHelpers.ThrowCountOutOfRange(count, paramName);
        }

        return (ushort)count;
    }

    [SkipLocalsInit]
    private void ReserveCapacity(ushort count)
    {
        ulong currCount = Volatile.Read(ref _elementCount), prevCount;
        do
        {
            ObjectDisposedException.ThrowIf((currCount & DisposalRequestedMask) != 0, this);
            ulong newCount = currCount + count;
            ThrowHelpers.ThrowHeapCapacityExhaustedIf(newCount > Capacity);
            (currCount, prevCount) = (Interlocked.CompareExchange(ref _elementCount, newCount, currCount), currCount);
        }
        while (currCount != prevCount);
    }

    [SkipLocalsInit]
    private void FreeCapacity(uint count)
    {
        ulong newCount, currCount = Volatile.Read(ref _elementCount), prevCount;
        do
        {
            newCount = currCount - count;
            (currCount, prevCount) = (Interlocked.CompareExchange(ref _elementCount, newCount, currCount), currCount);
        }
        while (currCount != prevCount);
        if ((newCount & DisposalRequestedMask) != 0)
        {
            Dispose();
        }
    }

    [SkipLocalsInit]
    private bool TryAllocFromExisting(ushort elementCount, out nuint address, out HeapPage currEnd)
    {
        currEnd = GetOrInitHead();
        nuint maxByteOffset;
        int runningChunkCount = 0, currChunkCount = Volatile.Read(ref _pageCount);
        int midIndex = currChunkCount >> 1;
        for (; Volatile.Read(ref currEnd.Next) is { } nextEnd; runningChunkCount++, currEnd = nextEnd)
        {
            maxByteOffset = nextEnd.Head - currEnd.Head;
            if (currEnd.TryAlloc(elementCount, maxByteOffset, out address))
            {
                return true;
            }

            if (runningChunkCount != midIndex)
            {
                continue;
            }

            (int prevChunkCount, currChunkCount) = (currChunkCount, Volatile.Read(ref _pageCount));
            if (currChunkCount == prevChunkCount)
            {
                Volatile.Write(ref _mid, currEnd);
                continue;
            }

            midIndex = currChunkCount >> 1;
        }

        maxByteOffset = Address + (Capacity * (nuint)Stride) - currEnd.Head;
        return currEnd.TryAlloc(elementCount, maxByteOffset, out address);
    }

    [SkipLocalsInit]
    private nuint AllocFromNew(ushort count, HeapPage currEnd)
    {
        HeapPage? newEnd;
        nuint address, extent = Address + ((nuint)Capacity * Stride);
        do
        {
            newEnd = Volatile.Read(ref currEnd.Next);
            if (newEnd is { } && !newEnd.IsRetired)
            {
                currEnd = newEnd;
                continue;
            }

            lock (_syncRoot)
            {
                if (currEnd.IsRetired)
                {
                    currEnd = GetOrInitHead();
                }

                while (Volatile.Read(ref currEnd.Next) is { } existingNext)
                {
                    currEnd = existingNext;
                }

                if (currEnd.TryAlloc(count, extent - currEnd.Head, out address))
                {
                    return address;
                }

                address = currEnd.Append(count, extent);
            }

            Interlocked.Increment(ref _pageCount);
            return address;
        }
        while (!newEnd.TryAlloc(count, extent - newEnd.Head, out address));
        return address;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private HeapPage GetOrInitHead()
    {
        if (TryGetHead(out HeapPage? head))
        {
            return head;
        }

        return GetOrInitHeadLocked();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private HeapPage GetOrInitHeadLocked()
    {
        HeapPage? head;
        lock (_syncRoot)
        {
            if (TryGetHead(out head))
            {
                return head;
            }

            head = new(_syncRoot)
            {
                Head = Address,
                Stride = Stride
            };

            Volatile.Write(ref _head, head);
            Volatile.Write(ref _mid, head);
        }

        return head;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool TryGetHead([MaybeNullWhen(false)] out HeapPage head)
    {
        head = Volatile.Read(ref _head);
        return head is { };
    }
}
