using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace GameSharp.Interop.Tests;

internal unsafe class TestHeap : Heap
{
    public const ulong PoisonFreed = 0xDDDDDDDD_DDDDDDDDUL;
    private nuint _address;
    protected override nuint Address => _address;
    protected override uint Stride { get; }
    protected override uint Capacity { get; }
    public nuint ByteLength { get; }
    public int AllocCount { get; }
    public int TotalElements { get; }
    public int ExpectedAllocations { get; }
    public int WordCount { get; }

    public TestHeap(int totalElements, uint stride, int allocCount)
    {
        _address = (nuint)NativeMemory.Alloc((nuint)totalElements, stride);
        Stride = stride;
        Capacity = (uint)totalElements;
        AllocCount = allocCount;
        TotalElements = totalElements;
        ExpectedAllocations = totalElements / allocCount;
        ByteLength = stride * (nuint)allocCount;
        WordCount = (int)(ByteLength / sizeof(ulong));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong MakePattern(uint allocID, int wordIndex) => ((ulong)allocID << 32) | (uint)(wordIndex ^ 0x5A5A5A5A);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void StampMemory(SafeHandle handle, uint allocID)
    {
        StampMemory(handle, allocID, WordCount);
    }

    public void StampMemory(SafeHandle handle, uint allocID, int wordCount)
    {
        ulong* ptr = handle.AddRefAndGet<ulong>(out bool hasRef);
        try
        {
            for (int i = 0; i < wordCount; i++)
            {
                ptr[i] = MakePattern(allocID, i);
            }
        }
        finally
        {
            handle.Release(hasRef);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void VerifyMemory(SafeHandle handle, uint allocID)
    {
        VerifyMemory(handle, allocID, WordCount);
    }

    public void VerifyMemory(SafeHandle handle, uint allocID, int wordCount)
    {
        ulong* ptr = handle.AddRefAndGet<ulong>(out bool hasRef);
        try
        {
            for (int i = 0; i < wordCount; i++)
            {
                ulong expected = MakePattern(allocID, i), actual = ptr[i];
                if (actual != expected)
                {
                    Assert.Fail($"Memory corruption at 0x{(nuint)(ptr + i):X} (AllocID={allocID}): expected 0x{expected:X16}, actual 0x{actual:X16}");
                }
            }
        }
        finally
        {
            handle.Release(hasRef);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void PoisonMemory(SafeHandle handle)
    {
        PoisonMemory(handle, WordCount);
    }

    public void PoisonMemory(SafeHandle handle, int wordCount)
    {
        ulong* ptr = handle.AddRefAndGet<ulong>(out bool hasRef);
        try
        {
            for (int i = 0; i < wordCount; i++)
            {
                ptr[i] = PoisonFreed;
            }
        }
        finally
        {
            handle.Release(hasRef);
        }
    }

    protected override void Dispose(bool disposing)
    {
        nuint address = Interlocked.Exchange(ref _address, nuint.Zero);
        if (address != nuint.Zero)
        {
            NativeMemory.Free((void*)address);
        }
    }
}
