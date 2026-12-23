using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace GameSharp.Interop;

[StructLayout(LayoutKind.Sequential, Size = 32)]
internal struct HeapNodeGap(int nodeStartIndex, int nodeEndIndex)
{
    public Range<int> NodeIndices = new(nodeStartIndex, nodeEndIndex);
    public Range<int> PairIndices = new(nodeStartIndex >> 1, nodeEndIndex >> 1);
    public Range<HeapNode> Nodes;

    [UnscopedRef]
    public HeapNodeGapBoundary Start => new()
    {
        NodeIndex = ref NodeIndices.Start,
        PairIndex = ref PairIndices.Start,
        Node = ref Nodes.Start
    };

    [UnscopedRef]
    public HeapNodeGapBoundary End => new()
    {
        NodeIndex = ref NodeIndices.End,
        PairIndex = ref PairIndices.End,
        Node = ref Nodes.End
    };

    [SkipLocalsInit, MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly HeapNodeGap Advance()
    {
        if (Vector256.IsHardwareAccelerated)
        {
            Vector256<int> indices = Vector256.Create(1, 0, 3, 2, 5, 4, 7, 6);
            Vector256<int> result = Vector256.ShuffleNative(Unsafe.BitCast<HeapNodeGap, Vector256<int>>(this), indices);
            return Unsafe.BitCast<Vector256<int>, HeapNodeGap>(result);
        }
        else if (Vector128.IsHardwareAccelerated)
        {
            Vector128<int> indices = Vector128.Create(1, 0, 3, 2);
            InlineArray2<Vector128<int>> result = Unsafe.BitCast<HeapNodeGap, InlineArray2<Vector128<int>>>(this);
            result[0] = Vector128.ShuffleNative(result[0], indices);
            result[1] = Vector128.ShuffleNative(result[1], indices);
            return Unsafe.BitCast<InlineArray2<Vector128<int>>, HeapNodeGap>(result);
        }
        else
        {
            Unsafe.SkipInit(out HeapNodeGap result);
            result.NodeIndices = new Range<int>(NodeIndices.End, NodeIndices.Start);
            result.PairIndices = new Range<int>(PairIndices.End, PairIndices.Start);
            result.Nodes = new Range<HeapNode>(Nodes.End, Nodes.Start);
            return result;
        }
    }
}
