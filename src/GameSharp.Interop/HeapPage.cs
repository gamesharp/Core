using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.Arm;
using System.Runtime.Intrinsics.X86;

namespace GameSharp.Interop;

internal sealed class HeapPage(Lock syncRoot)
{
    private const ulong ReqRetirementMask = 1UL << 63;
    public nuint Head;
    public uint Stride;
    public HeapPage? Next;
    public HeapPage? Previous;
    private ulong _state;
    private InlineArray8<Vector256<uint>> _vectors;
    private ulong _refCount;
    private int _shiftVersion;
    public bool IsRetired => RetirementRequested(Volatile.Read(ref _refCount));
    public unsafe nuint Tail
    {
        get
        {
            HeapPageState currState = Volatile.Read(in _state);
            uint allocMask = currState.AllocMask;
            while (allocMask != 0)
            {
                int index = 31 - BitOperations.LeadingZeroCount(allocMask);
                uint bitmask = 1U << index;
                if (!HeapPageState.TryClaim(ref _state, ref currState, bitmask))
                {
                    allocMask = currState.AllocMask;
                    continue;
                }

                ulong pair = Volatile.Read(in GetPair(index));
                HeapPageState.Vacate(ref _state, currState, bitmask);
                HeapNode* nodes = (HeapNode*)&pair;
                HeapNode node = nodes[1] == default ? nodes[0] : nodes[1];
                if (node != default)
                {
                    return node.ComputeTail(Head, Stride);
                }

                allocMask &= ~bitmask;
            }

            return Head;
        }
    }

    public unsafe nuint Append(ushort count, nuint extent)
    {
        HeapPageState state = Volatile.Read(in _state);
        while (!HeapPageState.TryClaim(ref _state, ref state, uint.MaxValue)) ;
        try
        {
            HeapPage newPage = new(syncRoot)
            {
                Head = Head,
                Stride = Stride,
                Previous = this,
                _refCount = 1
            };

            uint allocMask = state.AllocMask;
            while (allocMask != 0)
            {
                int index = 31 - BitOperations.LeadingZeroCount(allocMask);
                ulong pair = Volatile.Read(in GetPair(index));
                HeapNode* nodes = (HeapNode*)&pair;
                HeapNode node = nodes[1] == default ? nodes[0] : nodes[1];
                if (node != default)
                {
                    newPage.Head = node.ComputeTail(Head, Stride);
                    break;
                }

                allocMask &= ~(1U << index);
            }

            nuint remainingElements = (extent - newPage.Head) / Stride;
            ThrowHelpers.ThrowHeapCapacityExhaustedIf(remainingElements < count);
            newPage._state = new HeapPageState { AllocMask = 1U };
            newPage.GetPair(0) = new HeapNode(0, count);
            Volatile.Write(ref Next, newPage);
            return newPage.Head;
        }
        finally
        {
            HeapPageState.Vacate(ref _state, state, uint.MaxValue);
        }
    }

    [SkipLocalsInit]
    public unsafe bool TryAlloc(ushort count, nuint maxByteOffset, out nuint address)
    {
        if ((count * (nuint)Stride) > maxByteOffset || !TryAddRef())
        {
            Unsafe.SkipInit(out address);
            return false;
        }

        ulong freeNodesMask;
        outer: do
        {
            HeapNodeGap gap;
            HeapPageState currState = Volatile.Read(in _state);
            Unsafe.SkipInit(out ulong pair);
            if (currState.AllocMask == 0)
            {
                gap = new(0, 64);
                do
                {
                    if (TryInsertBetween(in gap, 0, count, ref maxByteOffset, ref currState, out freeNodesMask))
                    {
                        address = Head;
                        return true;
                    }

                    if (Volatile.Read(ref Next) is { } next)
                    {
                        maxByteOffset = next.Head - Head;
                        if ((count * (nuint)Stride) > maxByteOffset)
                        {
                            break outer;
                        }
                    }
                }
                while (currState.AllocMask == 0);
            }

            gap = new(-1, 0);
            HeapNodeGapBoundary gapEnd = gap.End;
            ulong allocMask = DuplicateBits(currState.AllocMask);
            freeNodesMask = ulong.MaxValue;
            for (; allocMask != 0UL; allocMask &= allocMask - 1)
            {
                gapEnd.NodeIndex = BitOperations.TrailingZeroCount(allocMask);
                gapEnd.PairIndex = gap.NodeIndices.End >> 1;
                if ((currState.ClaimedMask & (1U << gap.PairIndices.End)) != 0)
                {
                    currState = HeapPageState.Refresh(in _state);
                    continue outer;
                }
                else if ((gap.NodeIndices.End & 1) == 0)
                {
                    pair = Volatile.Read(in GetPair(gap.PairIndices.End));
                    if (pair == 0UL)
                    {
                        currState = HeapPageState.Refresh(in _state);
                        continue outer;
                    }

                    gapEnd.Node = *(HeapNode*)&pair;
                }
                else
                {
                    gapEnd.Node = ((HeapNode*)&pair)[1];
                }

                if (gapEnd.Node == default)
                {
                    continue;
                }

                uint head = gap.Nodes.Start.ComputeTail();
                if (gapEnd.Node.Offset < head)
                {
                    currState = HeapPageState.Refresh(in _state);
                    continue outer;
                }
                else if (((long)gapEnd.Node.Offset - head) < count)
                {
                    gap = gap.Advance();
                    continue;
                }
                else if (IsOutOfBounds(head, count, maxByteOffset))
                {
                    break outer;
                }
                else if (TryInsertBetween(in gap, (ushort)head, count, ref maxByteOffset, ref currState, out freeNodesMask))
                {
                    address = HeapNode.ComputeHead(Head, Stride, (ushort)head);
                    return true;
                }
                else
                {
                    if (Volatile.Read(ref Next) is { } next)
                    {
                        maxByteOffset = next.Head - Head;
                        if ((count * (nuint)Stride) > maxByteOffset)
                        {
                            break outer;
                        }
                    }

                    continue outer;
                }
            }

            uint tail = gap.Nodes.Start.ComputeTail();
            if (IsOutOfBounds(tail, count, maxByteOffset))
            {
                break;
            }

            gapEnd.NodeIndex = 64;
            gapEnd.PairIndex = 32;
            gapEnd.Node = default;
            if (TryInsertBetween(in gap, (ushort)tail, count, ref maxByteOffset, ref currState, out freeNodesMask))
            {
                address = HeapNode.ComputeHead(Head, Stride, (ushort)tail);
                return true;
            }
            else
            {
                if (Volatile.Read(ref Next) is { } next)
                {
                    maxByteOffset = next.Head - Head;
                    if ((count * (nuint)Stride) > maxByteOffset)
                    {
                        break;
                    }
                }

                continue;
            }
        }
        while (freeNodesMask != 0UL);
        HeapPageState.Reset();
        ReleaseRef();
        Unsafe.SkipInit(out address);
        return false;
    }

    [SkipLocalsInit]
    public unsafe bool TryFree(nuint address, out HeapNode node)
    {
        nuint rawOffset = (address - Head) / Stride;
        if (address < Head || rawOffset > ushort.MaxValue)
        {
            Unsafe.SkipInit(out node);
            return false;
        }

        ushort offset = (ushort)rawOffset;
        HeapPageState currState = Volatile.Read(in _state), prevState;
        int startVersion;
        bool retry;
        outer: do
        {
            retry = false;
            prevState = currState;
            startVersion = Volatile.Read(ref _shiftVersion);
            ulong bitmask = ComputeNodeOffsetEqualsMask(offset) & DuplicateBits(currState.AllocMask);
            for (; bitmask != 0UL; bitmask &= bitmask - 1)
            {
                int nodeIndex = BitOperations.TrailingZeroCount(bitmask), pairIndex = nodeIndex >> 1;
                int lowBit = nodeIndex & 1;
                uint pairBit = 1U << pairIndex;
                ref ulong location = ref GetPair(pairIndex);
                ulong pair = Volatile.Read(in location);
                HeapNode* nodePtr = ((HeapNode*)&pair) + lowBit;
                while (nodePtr->Count != 0 && nodePtr->Offset == offset)
                {
                    if (!HeapPageState.TryClaim(ref _state, ref currState, pairBit))
                    {
                        pair = Volatile.Read(in location);
                        continue;
                    }

                    node = *nodePtr;
                    pair = Volatile.Read(in location);
                    if (node != *nodePtr)
                    {
                        currState = HeapPageState.Vacate(ref _state, currState, pairBit);
                        retry = true;
                        continue outer;
                    }

                    *nodePtr = default;
                    Volatile.Write(ref location, pair);
                    if (((HeapNode*)&pair)[lowBit ^ 1] == default)
                    {
                        HeapPageState.FreeAndVacate(ref _state, currState, pairBit);
                    }
                    else
                    {
                        HeapPageState.Vacate(ref _state, currState, pairBit);
                    }

                    ReleaseRef();
                    return true;
                }
            }

            currState = Volatile.Read(in _state);
        }
        while (retry || prevState != currState || (prevState.ClaimedMask | currState.ClaimedMask) != 0U || Volatile.Read(ref _shiftVersion) != startVersion);
        Unsafe.SkipInit(out node);
        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ref ulong GetPair(int pairIndex)
    {
        ref Vector256<uint> location = ref MemoryMarshal.GetReference<Vector256<uint>>(_vectors);
        return ref Unsafe.Add(ref Unsafe.As<Vector256<uint>, ulong>(ref location), pairIndex);
    }

    [SkipLocalsInit]
    private unsafe bool TryInsertBetween(
        ref readonly HeapNodeGap gap,
        ushort offset,
        ushort count,
        ref nuint maxByteOffset,
        ref HeapPageState currState,
        out ulong freeNodesMask)
    {
        if (IsOutOfBounds(offset, count, maxByteOffset))
        {
            freeNodesMask = ulong.MaxValue;
            return false;
        }

        uint gapMask = MaskRange<uint>(Math.Max(0, gap.PairIndices.Start), gap.PairIndices.End + 1);

        // Use an entirely free pair slot in the gap.
        uint freePairsInRange = ~(currState.AllocMask | currState.ClaimedMask) & MaskRange<uint>(gap.PairIndices.Start + 1, gap.PairIndices.End);
        if (freePairsInRange != 0)
        {
            int targetPair = GetMidpointOrLowestSetBit(freePairsInRange);
            if (!TryClaimIfUnchanged(in gap, ref currState, gapMask))
            {
                freeNodesMask = ulong.MaxValue;
                return false;
            }
            else if (!IsWithinNextPageBounds(offset, count, ref maxByteOffset))
            {
                currState = HeapPageState.Vacate(ref _state, currState, gapMask);
                freeNodesMask = ulong.MaxValue;
                return false;
            }

            Unsafe.SkipInit(out ulong newPair);
            ((HeapNode*)&newPair)[0] = new HeapNode(offset, count);
            ((HeapNode*)&newPair)[1] = default;
            Volatile.Write(ref GetPair(targetPair), newPair);
            currState = HeapPageState.Alloc(ref _state, currState, 1U << targetPair);
            currState = HeapPageState.Vacate(ref _state, currState, gapMask);
            Unsafe.SkipInit(out freeNodesMask);
            return true;
        }

        freeNodesMask = ComputeFreeNodesMask(ref MemoryMarshal.GetReference<Vector256<uint>>(_vectors));
        ulong freeUnclaimedNodesMask = freeNodesMask & DuplicateBits(~currState.ClaimedMask);
        if (freeUnclaimedNodesMask == 0)
        {
            currState = HeapPageState.Refresh(in _state);
            return false;
        }

        // Use one free node inside an existing pair.
        ulong freeNodesInRangeMask = freeUnclaimedNodesMask & MaskRange<ulong>(gap.NodeIndices.Start + 1, gap.NodeIndices.End);
        if (freeNodesInRangeMask != 0)
        {
            int targetNode = GetMidpointOrLowestSetBit(freeNodesInRangeMask);
            int targetPair = targetNode >> 1;
            if (!TryClaimIfUnchanged(in gap, ref currState, gapMask))
            {
                return false;
            }
            else if (!IsWithinNextPageBounds(offset, count, ref maxByteOffset))
            {
                currState = HeapPageState.Vacate(ref _state, currState, gapMask);
                return false;
            }

            ref ulong location = ref GetPair(targetPair);
            ulong pair = Volatile.Read(in location);
            HeapNode* nodePtr = ((HeapNode*)&pair) + (targetNode & 1);
            if (*nodePtr != default)
            {
                currState = HeapPageState.Vacate(ref _state, currState, gapMask);
                return false;
            }

            *nodePtr = new HeapNode(offset, count);
            Volatile.Write(ref location, pair);
            currState = HeapPageState.Alloc(ref _state, currState, 1U << targetPair);
            currState = HeapPageState.Vacate(ref _state, currState, gapMask);
            return true;
        }

        // Shift existing nodes when no suitable node exists in the gap.
        Vector256<uint>* vectors = stackalloc Vector256<uint>[8];
        int startPairIndex, endPairIndex;
        uint shiftMask;
        if (IsRightShift(freeUnclaimedNodesMask, gap.NodeIndices, out int tgtNodeIndex))
        {
            int tgtPairIndex = tgtNodeIndex >> 1;
            startPairIndex = gap.PairIndices.End;
            endPairIndex = tgtPairIndex;
            shiftMask = MaskRange<uint>(startPairIndex, endPairIndex + 1);
            gapMask |= shiftMask;
            if (!TryClaimIfUnchanged(in gap, ref currState, gapMask))
            {
                return false;
            }
            else if (!IsWithinNextPageBounds(offset, count, ref maxByteOffset))
            {
                currState = HeapPageState.Vacate(ref _state, currState, gapMask);
                return false;
            }

            Load((ulong*)vectors, startPairIndex, endPairIndex);
            if (((uint*)vectors)[tgtNodeIndex] != 0U)
            {
                currState = HeapPageState.Vacate(ref _state, currState, gapMask);
                return false;
            }

            Shift((ulong*)vectors, gap.NodeIndices.End, tgtNodeIndex, gap.NodeIndices.End + 1);
            ((uint*)vectors)[gap.NodeIndices.End] = new HeapNode(offset, count);
            Store((ulong*)vectors, startPairIndex, endPairIndex);
        }
        else
        {
            int tgtPairIndex = tgtNodeIndex >> 1;
            startPairIndex = tgtPairIndex;
            endPairIndex = gap.PairIndices.Start;
            shiftMask = MaskRange<uint>(startPairIndex, endPairIndex + 1);
            gapMask |= shiftMask;
            if (!TryClaimIfUnchanged(in gap, ref currState, gapMask))
            {
                return false;
            }
            else if (!IsWithinNextPageBounds(offset, count, ref maxByteOffset))
            {
                currState = HeapPageState.Vacate(ref _state, currState, gapMask);
                return false;
            }

            Load((ulong*)vectors, startPairIndex, endPairIndex);
            if (((uint*)vectors)[tgtNodeIndex] != 0U)
            {
                currState = HeapPageState.Vacate(ref _state, currState, gapMask);
                return false;
            }

            Shift((ulong*)vectors, tgtNodeIndex + 1, gap.NodeIndices.Start + 1, tgtNodeIndex);
            ((uint*)vectors)[gap.NodeIndices.Start] = new HeapNode(offset, count);
            Store((ulong*)vectors, startPairIndex, endPairIndex);
        }

        ulong free = ComputeFreeNodesMask(ref *vectors);
        uint allocMask = ~PackEvenBits(free & (free >> 1)) & shiftMask;
        currState = HeapPageState.AllocAndVacate(ref _state, currState, shiftMask, allocMask, gapMask);
        return true;
    }

    private bool TryClaimIfUnchanged(ref readonly HeapNodeGap gap, ref HeapPageState currState, uint bitmask)
    {
        if (HeapPageState.TryClaim(ref _state, ref currState, bitmask))
        {
            HeapNodeGapBoundary gapStart = gap.Start, gapEnd = gap.End;
            if (IsUnchanged(in gapStart, in gapEnd) && IsUnchanged(in gapEnd, in gapStart))
            {
                return true;
            }

            currState = HeapPageState.Vacate(ref _state, currState, bitmask);
        }

        return false;
    }

    private bool IsUnchanged(ref readonly HeapNodeGapBoundary value, ref readonly HeapNodeGapBoundary other)
    {
        if ((uint)value.PairIndex >= 32U)
        {
            return true;
        }

        ulong pair = Volatile.Read(in GetPair(value.PairIndex));
        int nodeSlot = value.NodeIndex & 1;
        int shift = (BitConverter.IsLittleEndian ? nodeSlot : nodeSlot ^ 1) << 5;
        if ((uint)(pair >> shift) != value.Node)
        {
            return false;
        }

        int siblingDelta = (value.NodeIndex ^ 1) - other.NodeIndex;
        return siblingDelta == 0 || ((siblingDelta >>> 31) ^ nodeSlot) == 0 || (uint)(pair >> (shift ^ 32)) == default;
    }

    private bool IsWithinNextPageBounds(ushort offset, ushort count, ref nuint maxByteOffset)
    {
        if (Volatile.Read(ref Next) is { } next)
        {
            maxByteOffset = next.Head - Head;
            return !IsOutOfBounds(offset, count, maxByteOffset);
        }

        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsRightShift(ulong freeNodesMask, Range<int> nodeIndices, out int targetNodeIndex)
    {
        ulong rightFreeMask = nodeIndices.End < 64 ? freeNodesMask & (ulong.MaxValue << nodeIndices.End) : 0UL;
        ulong leftFreeMask = freeNodesMask & MaskBelow<ulong>(nodeIndices.Start + 1);
        int rightNodeIndex = BitOperations.TrailingZeroCount(rightFreeMask);
        int leftNodeIndex = 63 - BitOperations.LeadingZeroCount(leftFreeMask);
        int rightDist = rightFreeMask == 0 ? int.MaxValue : rightNodeIndex - nodeIndices.End;
        int leftDist = leftFreeMask == 0 ? int.MaxValue : nodeIndices.Start - leftNodeIndex;
        if (rightDist <= leftDist)
        {
            targetNodeIndex = rightNodeIndex;
            return true;
        }
        else
        {
            targetNodeIndex = leftNodeIndex;
            return false;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool IsOutOfBounds(uint offset, ushort count, nuint maxByteOffset)
    {
        return offset > ushort.MaxValue || ((offset + count) * (nuint)Stride) > maxByteOffset;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private unsafe void Load(void* pairs, int startIndex, int endIndex)
    {
        ref ulong location = ref GetPair(0);
        for (int i = startIndex; i <= endIndex; i++)
        {
            ((ulong*)pairs)[i] = Volatile.Read(in Unsafe.Add(ref location, i));
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static unsafe void Shift(void* pairs, int srcStartIndex, int srcEndIndex, int dstStartIndex)
    {
        Span<uint> nodes = new(pairs, 64);
        nodes[srcStartIndex..srcEndIndex].CopyTo(nodes[dstStartIndex..]);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private unsafe void Store(void* pairs, int startIndex, int endIndex)
    {
        Interlocked.Increment(ref _shiftVersion);
        ref ulong location = ref GetPair(0);
        for (int i = startIndex; i <= endIndex; i++)
        {
            Volatile.Write(ref Unsafe.Add(ref location, i), ((ulong*)pairs)[i]);
        }

        Interlocked.Increment(ref _shiftVersion);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static T MaskRange<T>(int startInclusive, int endExclusive) where T : unmanaged, IBinaryInteger<T>, IMinMaxValue<T>
    {
        return MaskBelow<T>(endExclusive) & ~MaskBelow<T>(startInclusive);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private unsafe static T MaskBelow<T>(int index) where T : unmanaged, IBinaryInteger<T>, IMinMaxValue<T>
    {
        return index >= (sizeof(T) * 8) ? T.MaxValue : (T.One << index) - T.One;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int GetMidpointOrLowestSetBit(uint bitmask)
    {
        int low = BitOperations.TrailingZeroCount(bitmask);
        int high = 31 - BitOperations.LeadingZeroCount(bitmask);
        return GetMidpointOrLowestSetBit(bitmask, low, high);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int GetMidpointOrLowestSetBit(ulong bitmask)
    {
        int low = BitOperations.TrailingZeroCount(bitmask);
        int high = 63 - BitOperations.LeadingZeroCount(bitmask);
        return GetMidpointOrLowestSetBit(bitmask, low, high);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int GetMidpointOrLowestSetBit<T>(T bitmask, int low, int high) where T : struct, IBinaryInteger<T>
    {
        int mid = low + ((high - low) >> 1);
        return (bitmask & (T.One << mid)) != T.Zero ? mid : low;
    }

    private ulong ComputeNodeOffsetEqualsMask(ushort offset)
    {
        ref Vector256<uint> location = ref MemoryMarshal.GetReference<Vector256<uint>>(_vectors);
        int bitmask = unchecked((int)(BitConverter.IsLittleEndian ? 0x0000FFFF : 0xFFFF0000));
        if (Avx2.IsSupported)
        {
            Vector256<uint> comparand = Vector256.Create(BitConverter.IsLittleEndian ? offset : (uint)offset << 16);
            PartialNodeEqualityComparer comparer = new() { Mask256 = Vector256.Create(bitmask) };
            return ComputeNodesEqualMask(ref Unsafe.As<Vector256<uint>, Vector256<int>>(ref location), 
                comparand.AsInt32(), 
                comparer);
        }
        else
        {
            Vector128<uint> comparand = Vector128.Create(BitConverter.IsLittleEndian ? offset : (uint)offset << 16);
            PartialNodeEqualityComparer comparer = new() { Mask128 = Vector128.Create(bitmask) };
            return ComputeNodesEqualMask(ref Unsafe.As<Vector256<uint>, Vector128<int>>(ref location), 
                comparand.AsInt32(), 
                comparer);
        }
    }

    private static ulong ComputeFreeNodesMask(ref Vector256<uint> location)
    {
        if (Avx2.IsSupported)
        {
            return ComputeNodesEqualMask(ref Unsafe.As<Vector256<uint>, Vector256<int>>(ref location), 
                Vector256<int>.Zero, 
                default(FullNodeEqualityComparer));
        }
        else
        {
            return ComputeNodesEqualMask(ref Unsafe.As<Vector256<uint>, Vector128<int>>(ref location), 
                Vector128<int>.Zero, 
                default(FullNodeEqualityComparer));
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong ComputeNodesEqualMask<T>(ref Vector256<int> location, Vector256<int> comparand, T comparer) 
        where T : struct, INodeEqualityComparer
    {
        Vector256<int> perm = Vector256.Create(0, 4, 1, 5, 2, 6, 3, 7);
        return ((ulong)PackMask32(ref location, 4, perm, comparand, comparer) << 32) | PackMask32(ref location, 0, perm, comparand, comparer);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong ComputeNodesEqualMask<T>(ref Vector128<int> location, Vector128<int> comparand, T comparer) 
        where T : struct, INodeEqualityComparer
    {
        if (Sse2.IsSupported)
        {
            uint m1 = (uint)Sse2.MoveMask(PackMask16(ref location, 00, comparand, comparer));
            uint m2 = (uint)Sse2.MoveMask(PackMask16(ref location, 04, comparand, comparer)) << 16;
            uint m3 = (uint)Sse2.MoveMask(PackMask16(ref location, 08, comparand, comparer));
            uint m4 = (uint)Sse2.MoveMask(PackMask16(ref location, 12, comparand, comparer)) << 16;
            return ((ulong)(m3 | m4) << 32) | (m1 | m2);
        }
        else if (AdvSimd.Arm64.IsSupported)
        {
            Vector128<byte> bitmask = Vector128.Create(1, 2, 4, 8, 16, 32, 64, 128, 1, 2, 4, 8, 16, 32, 64, 128);
            Vector128<sbyte> p01;
            {
                Vector128<sbyte> b0 = AdvSimd.And(PackMask16(ref location, 00, comparand, comparer), bitmask.AsSByte());
                Vector128<sbyte> b1 = AdvSimd.And(PackMask16(ref location, 04, comparand, comparer), bitmask.AsSByte());
                p01 = AdvSimd.Arm64.AddPairwise(b0, b1);
            }

            Vector128<sbyte> p23;
            {
                Vector128<sbyte> b2 = AdvSimd.And(PackMask16(ref location, 08, comparand, comparer), bitmask.AsSByte());
                Vector128<sbyte> b3 = AdvSimd.And(PackMask16(ref location, 12, comparand, comparer), bitmask.AsSByte());
                p23 = AdvSimd.Arm64.AddPairwise(b2, b3);
            }
            
            Vector128<sbyte> p0123 = AdvSimd.Arm64.AddPairwise(p01, p23);
            Vector128<sbyte> final = AdvSimd.Arm64.AddPairwise(p0123, p0123);
            return final.AsUInt64().ToScalar();
        }
        else
        {
            return ComputeFreeNodesMask(ref Unsafe.As<Vector128<int>, uint>(ref location), (uint)comparand.ToScalar(), comparer);
        }
    }

    [SkipLocalsInit, MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint PackMask32<T>(ref Vector256<int> location, int offset, Vector256<int> permutation, Vector256<int> comparand, T comparer)
        where T : struct, INodeEqualityComparer
    {
        Vector256<sbyte> packed;
        {
            Vector256<int> c0 = comparer.Equals(Unsafe.Add(ref location, offset), comparand);
            Vector256<int> c1 = comparer.Equals(Unsafe.Add(ref location, offset + 1), comparand);
            Vector256<int> c2 = comparer.Equals(Unsafe.Add(ref location, offset + 2), comparand);
            Vector256<int> c3 = comparer.Equals(Unsafe.Add(ref location, offset + 3), comparand);
            packed = Avx2.PackSignedSaturate(Avx2.PackSignedSaturate(c0, c1), Avx2.PackSignedSaturate(c2, c3));
        }

        Vector256<int> permuted = Avx2.PermuteVar8x32(packed.AsInt32(), permutation);
        return permuted.AsSByte().ExtractMostSignificantBits();
    }

    [SkipLocalsInit, MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<sbyte> PackMask16<T>(ref Vector128<int> location, int offset, Vector128<int> comparand, T comparer)
        where T : struct, INodeEqualityComparer
    {
        if (Sse2.IsSupported)
        {
            Vector128<short> p01;
            {
                Vector128<int> c0 = comparer.Equals(Unsafe.Add(ref location, offset), comparand);
                Vector128<int> c1 = comparer.Equals(Unsafe.Add(ref location, offset + 1), comparand);
                p01 = Sse2.PackSignedSaturate(c0, c1);
            }

            Vector128<short> p23;
            {
                Vector128<int> c2 = comparer.Equals(Unsafe.Add(ref location, offset + 2), comparand);
                Vector128<int> c3 = comparer.Equals(Unsafe.Add(ref location, offset + 3), comparand);
                p23 = Sse2.PackSignedSaturate(c2, c3);
            }

            return Sse2.PackSignedSaturate(p01, p23);
        }
        else if (AdvSimd.Arm64.IsSupported)
        {
            Vector128<short> p01;
            {
                Vector128<int> c0 = comparer.Equals(Unsafe.Add(ref location, offset), comparand);
                Vector128<int> c1 = comparer.Equals(Unsafe.Add(ref location, offset + 1), comparand);
                p01 = AdvSimd.ExtractNarrowingUpper(AdvSimd.ExtractNarrowingLower(c0), c1);
            }

            Vector128<short> p23;
            {
                Vector128<int> c2 = comparer.Equals(Unsafe.Add(ref location, offset + 2), comparand);
                Vector128<int> c3 = comparer.Equals(Unsafe.Add(ref location, offset + 3), comparand);
                p23 = AdvSimd.ExtractNarrowingUpper(AdvSimd.ExtractNarrowingLower(c2), c3);
            }

            return AdvSimd.ExtractNarrowingUpper(AdvSimd.ExtractNarrowingLower(p01), p23);
        }
        else
        {
            throw new PlatformNotSupportedException();
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong ComputeFreeNodesMask<T>(ref uint location, uint comparand, T comparer)
        where T : struct, INodeEqualityComparer
    {
        ulong bitmask = default;
        for (int i = 0; i < 64; i++)
        {
            if (comparer.Equals(Unsafe.Add(ref location, i), comparand))
            {
                bitmask |= 1UL << i;
            }
        }

        return bitmask;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong DuplicateBits(uint value)
    {
        if (Bmi2.X64.IsSupported)
        {
            ulong evenBits = Bmi2.X64.ParallelBitDeposit(value, 0x55555555_55555555UL);
            return evenBits | (evenBits << 1);
        }

        ulong v = value;
        v = (v | (v << 16)) & 0x0000FFFF_0000FFFFUL;
        v = (v | (v << 08)) & 0x00FF00FF_00FF00FFUL;
        v = (v | (v << 04)) & 0x0F0F0F0F_0F0F0F0FUL;
        v = (v | (v << 02)) & 0x33333333_33333333UL;
        v = (v | (v << 01)) & 0x55555555_55555555UL;
        return v | (v << 1);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint PackEvenBits(ulong value)
    {
        if (Bmi2.X64.IsSupported)
        {
            return (uint)Bmi2.X64.ParallelBitExtract(value, 0x55555555_55555555UL);
        }

        value &= 0x55555555_55555555UL;
        value = (value | (value >> 01)) & 0x33333333_33333333UL;
        value = (value | (value >> 02)) & 0x0F0F0F0F_0F0F0F0FUL;
        value = (value | (value >> 04)) & 0x00FF00FF_00FF00FFUL;
        value = (value | (value >> 08)) & 0x0000FFFF_0000FFFFUL;
        value = (value | (value >> 16)) & 0x00000000_FFFFFFFFUL;
        return (uint)value;
    }

    [SkipLocalsInit]
    private bool TryAddRef()
    {
        ulong currRef = Volatile.Read(ref _refCount), prevRef;
        do
        {
            if (RetirementRequested(currRef))
            {
                return false;
            }

            ulong newRef = currRef + 1;
            (currRef, prevRef) = (Interlocked.CompareExchange(ref _refCount, newRef, currRef), currRef);
        }
        while (currRef != prevRef);
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ReleaseRef()
    {
        if ((Interlocked.Decrement(ref _refCount) & ~ReqRetirementMask) == 0 && Volatile.Read(ref Previous) is { })
        {
            Retire();
        }
    }

    [SkipLocalsInit]
    private void Retire()
    {
        ulong currRef = Volatile.Read(ref _refCount), prevRef;
        do
        {
            if ((currRef & ~ReqRetirementMask) != 0)
            {
                return;
            }

            if (RetirementRequested(currRef))
            {
                return;
            }

            ulong newRef = currRef | ReqRetirementMask;
            (currRef, prevRef) = (Interlocked.CompareExchange(ref _refCount, newRef, currRef), currRef);
        }
        while (currRef != prevRef);
        lock (syncRoot)
        {
            Previous?.Next = Next;
            Next?.Previous = Previous;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool RetirementRequested(ulong refCount)
    {
        return (refCount & ReqRetirementMask) != 0;
    }
}
