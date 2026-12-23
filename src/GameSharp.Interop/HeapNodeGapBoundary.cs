using System.Runtime.CompilerServices;

namespace GameSharp.Interop;

internal ref struct HeapNodeGapBoundary
{
    public required ref int NodeIndex;
    public required ref int PairIndex;
    public required ref HeapNode Node;
}
