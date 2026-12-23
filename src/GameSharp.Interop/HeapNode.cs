using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace GameSharp.Interop;

[StructLayout(LayoutKind.Sequential, Size = 4)]
internal struct HeapNode(ushort offset, ushort count)
{
    public ushort Offset = offset;
    public ushort Count = count;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static nuint ComputeHead(nuint head, uint stride, ushort offset)
    {
        return head + (offset * (nuint)stride);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly nuint ComputeHead(nuint head, uint stride)
    {
        return ComputeHead(head, stride, Offset);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly nuint ComputeTail(nuint head, uint stride)
    {
        return ComputeHead(head, stride) + (Count * (nuint)stride);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly uint ComputeTail()
    {
        return (uint)Offset + Count;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator uint(HeapNode value)
    {
        return Unsafe.BitCast<HeapNode, uint>(value);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator HeapNode(uint value)
    {
        return Unsafe.BitCast<uint, HeapNode>(value);
    }
}