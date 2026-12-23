using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;

namespace GameSharp.Interop;

internal readonly struct FullNodeEqualityComparer : INodeEqualityComparer
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector256<int> Equals(Vector256<int> a, Vector256<int> b)
    {
        return Vector256.Equals(a, b);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector128<int> Equals(Vector128<int> a, Vector128<int> b)
    {
        return Vector128.Equals(a, b);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Equals(HeapNode x, HeapNode y)
    {
        return x == y;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int GetHashCode([DisallowNull] HeapNode obj)
    {
        return obj.GetHashCode();
    }
}
