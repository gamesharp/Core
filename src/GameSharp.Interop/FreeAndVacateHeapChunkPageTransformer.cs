using System.Runtime.CompilerServices;

namespace GameSharp.Interop;

internal readonly struct FreeAndVacateHeapChunkPageTransformer : IHeapPageStateTransformer<FreeAndVacateHeapChunkPageTransformer>
{
    private readonly uint _clearMask;

    private FreeAndVacateHeapChunkPageTransformer(uint bitmask) => _clearMask = ~bitmask;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FreeAndVacateHeapChunkPageTransformer Create(uint bitmask) => new(bitmask);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public HeapPageState Transform(HeapPageState state) => state with
    {
        AllocMask = state.AllocMask & _clearMask,
        ClaimedMask = state.ClaimedMask & _clearMask
    };
}
