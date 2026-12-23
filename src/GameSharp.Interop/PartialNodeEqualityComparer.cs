using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace GameSharp.Interop;

[StructLayout(LayoutKind.Explicit, Size = 32)]
internal struct PartialNodeEqualityComparer : INodeEqualityComparer
{
    [FieldOffset(0)]
    public int Mask;

    [FieldOffset(0)]
    public Vector256<int> Mask256;

    [FieldOffset(0)]
    public Vector128<int> Mask128;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly Vector256<int> Equals(Vector256<int> a, Vector256<int> b)
    {
        return Vector256.Equals(a & Mask256, b);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly Vector128<int> Equals(Vector128<int> a, Vector128<int> b)
    {
        return Vector128.Equals(a & Mask128, b);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool Equals(HeapNode x, HeapNode y)
    {
        return (x & Mask) == (y & Mask);
    }

    public readonly int GetHashCode([DisallowNull] HeapNode obj)
    {
        throw new NotSupportedException();
    }
}
