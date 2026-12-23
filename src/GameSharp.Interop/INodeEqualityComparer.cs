using System.Runtime.Intrinsics;

namespace GameSharp.Interop;

internal interface INodeEqualityComparer : IEqualityComparer<HeapNode>
{
    Vector256<int> Equals(Vector256<int> a, Vector256<int> b);
    Vector128<int> Equals(Vector128<int> a, Vector128<int> b);
}
