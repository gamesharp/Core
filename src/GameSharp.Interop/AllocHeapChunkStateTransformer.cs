using System.Runtime.CompilerServices;

namespace GameSharp.Interop;

internal readonly struct AllocHeapChunkStateTransformer : IHeapPageStateTransformer<AllocHeapChunkStateTransformer>
{
    private readonly uint _bitmask;

    private AllocHeapChunkStateTransformer(uint bitmask) => _bitmask = bitmask;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static AllocHeapChunkStateTransformer Create(uint bitmask) => new(bitmask);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public HeapPageState Transform(HeapPageState state) => state with
    {
        AllocMask = state.AllocMask | _bitmask
    };
}
