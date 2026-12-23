using System.Runtime.CompilerServices;

namespace GameSharp.Interop;

internal readonly struct VacateHeapPageStateTransformer : IHeapPageStateTransformer<VacateHeapPageStateTransformer>
{
    private readonly uint _clearMask;

    private VacateHeapPageStateTransformer(uint bitmask) => _clearMask = ~bitmask;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static VacateHeapPageStateTransformer Create(uint bitmask) => new(bitmask);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public HeapPageState Transform(HeapPageState state) => state with
    {
        ClaimedMask = state.ClaimedMask & _clearMask
    };
}
