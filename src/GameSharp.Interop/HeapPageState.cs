using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace GameSharp.Interop;

[StructLayout(LayoutKind.Sequential, Size = 8)]
internal struct HeapPageState(uint allocMask, uint criticalMask)
{
    public uint AllocMask = allocMask;
    public uint ClaimedMask = criticalMask;

    public readonly uint AllocAndUnclaimedMask
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => AllocMask & ~ClaimedMask;
    }

    [ThreadStatic]
    private static uint _threadClaimMask;

    [ThreadStatic]
    private static SpinWait _spinner;

    public static bool TryClaim(ref ulong publicised, ref HeapPageState pending, uint bitmask)
    {
        if ((bitmask &= ~_threadClaimMask) == 0U)
        {
            return true;
        }
        
        if ((pending.ClaimedMask & bitmask) == 0U)
        {
            HeapPageState newState = pending;
            newState.ClaimedMask |= bitmask;
            if (Interlocked.CompareExchange(ref publicised, newState, pending) == pending)
            {
                pending = newState;
                _threadClaimMask |= bitmask;
                _spinner.Reset();
                return true;
            }
        }

        pending = Refresh(in publicised);
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static HeapPageState Refresh(ref readonly ulong publicised)
    {
        _spinner.SpinOnce();
        return Volatile.Read(in publicised);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Reset()
    {
        _spinner.Reset();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryVacate(ref ulong publicised, ref HeapPageState pending, uint bitmask)
    {
        if (TryTransform<VacateHeapPageStateTransformer>(ref publicised, ref pending, bitmask))
        {
            _threadClaimMask &= ~bitmask;
            return true;
        }

        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static HeapPageState Vacate(ref ulong publicised, HeapPageState pending, uint bitmask)
    {
        ThrowHelpers.ThrowNodeUnclaimedIf(!TryVacate(ref publicised, ref pending, bitmask), nameof(bitmask));
        return pending;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryAlloc(ref ulong publicised, ref HeapPageState pending, uint bitmask)
    {
        return TryTransform<AllocHeapChunkStateTransformer>(ref publicised, ref pending, bitmask);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static HeapPageState Alloc(ref ulong publicised, HeapPageState pending, uint bitmask)
    {
        ThrowHelpers.ThrowNodeUnclaimedIf(!TryAlloc(ref publicised, ref pending, bitmask), nameof(bitmask));
        return pending;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryAllocAndVacate(ref ulong publicised, ref HeapPageState pending, uint bitmask)
    {
        if (TryTransform<AllocAndVacateHeapPageStateTransformer>(ref publicised, ref pending, bitmask))
        {
            _threadClaimMask &= ~bitmask;
            return true;
        }

        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static HeapPageState AllocAndVacate(ref ulong publicised, HeapPageState pending, uint bitmask)
    {
        ThrowHelpers.ThrowNodeUnclaimedIf(!TryAllocAndVacate(ref publicised, ref pending, bitmask), nameof(bitmask));
        return pending;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryFree(ref ulong publicised, ref HeapPageState pending, uint bitmask)
    {
        return TryTransform<FreeHeapPageStateTransformer>(ref publicised, ref pending, bitmask);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static HeapPageState Free(ref ulong publicised, HeapPageState pending, uint bitmask)
    {
        ThrowHelpers.ThrowNodeUnclaimedIf(!TryFree(ref publicised, ref pending, bitmask), nameof(bitmask));
        return pending;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryFreeAndVacate(ref ulong publicised, ref HeapPageState pending, uint bitmask)
    {
        if (TryTransform<FreeAndVacateHeapChunkPageTransformer>(ref publicised, ref pending, bitmask))
        {
            _threadClaimMask &= ~bitmask;
            return true;
        }

        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static HeapPageState FreeAndVacate(ref ulong publicised, HeapPageState pending, uint bitmask)
    {
        ThrowHelpers.ThrowNodeUnclaimedIf(!TryFreeAndVacate(ref publicised, ref pending, bitmask), nameof(bitmask));
        return pending;
    }

    [SkipLocalsInit]
    public static HeapPageState AllocAndVacate(ref ulong publicised, HeapPageState pending, uint shiftMask, uint allocMask, uint vacateMask)
    {
        ThrowHelpers.ThrowNodeUnclaimedIf((_threadClaimMask & vacateMask) != vacateMask, nameof(vacateMask));
        uint clearShiftMask = ~shiftMask;
        uint clearVacateMask = ~vacateMask;
        HeapPageState newState, prevState;
        do
        {
            newState = pending;
            newState.AllocMask = (pending.AllocMask & clearShiftMask) | allocMask;
            newState.ClaimedMask = pending.ClaimedMask & clearVacateMask;
            (pending, prevState) = (Interlocked.CompareExchange(ref publicised, newState, pending), pending);
        }
        while (pending != prevState);
        _threadClaimMask &= clearVacateMask;
        Reset();
        return newState;
    }

    [SkipLocalsInit]
    private static bool TryTransform<T>(ref ulong publicised, ref HeapPageState pending, uint bitmask) 
        where T : struct, IHeapPageStateTransformer<T>
    {
        if ((_threadClaimMask & bitmask) != bitmask)
        {
            return false;
        }

        HeapPageState newState, prevState;
        uint clearmask = ~_threadClaimMask;
        T transformer = T.Create(bitmask);
        do
        {
            if ((pending.ClaimedMask & clearmask & bitmask) != 0)
            {
                return false;
            }

            newState = transformer.Transform(pending);
            (pending, prevState) = (Interlocked.CompareExchange(ref publicised, newState, pending), pending);
        }
        while (pending != prevState);
        pending = newState;
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator ulong(HeapPageState value)
    {
        return Unsafe.BitCast<HeapPageState, ulong>(value);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator HeapPageState(ulong value)
    {
        return Unsafe.BitCast<ulong, HeapPageState>(value);
    }
}
