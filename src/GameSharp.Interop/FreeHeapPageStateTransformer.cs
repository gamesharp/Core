using System.Runtime.CompilerServices;

namespace GameSharp.Interop;

internal readonly struct FreeHeapPageStateTransformer : IHeapPageStateTransformer<FreeHeapPageStateTransformer>
{
    private readonly uint _clearMask;

    private FreeHeapPageStateTransformer(uint bitmask) => _clearMask = ~bitmask;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static FreeHeapPageStateTransformer Create(uint bitmask) => new(bitmask);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public HeapPageState Transform(HeapPageState state) => state with 
    { 
        AllocMask = state.AllocMask & _clearMask 
    };
}
