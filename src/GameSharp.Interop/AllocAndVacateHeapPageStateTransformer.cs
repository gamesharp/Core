using System.Runtime.CompilerServices;

namespace GameSharp.Interop;

internal readonly struct AllocAndVacateHeapPageStateTransformer : IHeapPageStateTransformer<AllocAndVacateHeapPageStateTransformer>
{
    private readonly uint _bitmask;
    private readonly uint _clearMask;

    private AllocAndVacateHeapPageStateTransformer(uint bitmask)
    {
        _bitmask = bitmask;
        _clearMask = ~bitmask;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static AllocAndVacateHeapPageStateTransformer Create(uint bitmask) => new(bitmask);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public HeapPageState Transform(HeapPageState state) => state with
    {
        AllocMask = state.AllocMask | _bitmask,
        ClaimedMask = state.ClaimedMask & _clearMask
    };
}
