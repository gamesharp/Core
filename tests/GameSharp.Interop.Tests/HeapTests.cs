using GameSharp.Random;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Channels;
using Xunit.Abstractions;

namespace GameSharp.Interop.Tests;

public sealed class HeapTests(ITestOutputHelper output)
{
    private const int Timeout = 60_000;
    private static readonly UnboundedChannelOptions _channelOptions = new()
    {
        SingleReader = true,
        SingleWriter = true,
        AllowSynchronousContinuations = false
    };

    // -------------------------------------------------------------------------
    // 1. Full Capacity & Fragmentation Recovery (No OOM)
    // -------------------------------------------------------------------------
    [Theory]
    [InlineData(64, 16, 1)]    // Exact 1-chunk, 1-element allocations
    [InlineData(1024, 32, 1)]  // Multi-chunk, 1-element allocations
    [InlineData(1024, 32, 4)]  // Multi-chunk, multi-element allocations
    [InlineData(4096, 64, 16)] // Larger stride & block size
    public void FullCapacity_AllocatesAndReuses100PercentWithoutOom(int totalElements, uint stride, int allocCount)
    {
        TestHeap heap = new(totalElements, stride, allocCount);
        SafeHandle[] handles = new SafeHandle[heap.ExpectedAllocations];
        try
        {
            FillAndStamp(heap, handles);
            ValidateMemory(heap, handles);
            CheckerboardFragment(heap, handles);
            Refill(heap, handles);
            RevalidateMemory(heap, handles);
        }
        finally
        {
            heap.Dispose();
            foreach (SafeHandle handle in handles)
            {
                if (handle is null)
                {
                    break;
                }
                else if (!handle.IsClosed)
                {
                    handle.Dispose();
                }
            }
        }
    }

    private static void FillAndStamp(TestHeap heap, Span<SafeHandle> handles)
    {
        int expectedAllocations = handles.Length, i = 0;
        foreach (ref SafeHandle handle in handles)
        {
            handle = heap.Alloc(heap.AllocCount);
            try
            {
                if (handle.IsInvalid)
                {
                    Assert.Fail($"Allocation failed at {i}/{expectedAllocations}.");
                }

                heap.StampMemory(handle, (uint)i);
            }
            catch
            {
                handle.Dispose();
                throw;
            }

            i++;
        }
    }

    private static void ValidateMemory(TestHeap heap, ReadOnlySpan<SafeHandle> handles)
    {
        uint i = 0;
        foreach (SafeHandle handle in handles)
        {
            heap.VerifyMemory(handle, i++);
        }
    }

    private static void CheckerboardFragment(TestHeap heap, Span<SafeHandle> handles)
    {
        ref SafeHandle firstHandle = ref MemoryMarshal.GetReference(handles);
        for (int i = 0; i < handles.Length; i += 2)
        {
            using SafeHandle currHandle = Unsafe.Add(ref firstHandle, i);
            heap.PoisonMemory(currHandle);
        }
    }

    private static void Refill(TestHeap heap, Span<SafeHandle> handles)
    {
        ref SafeHandle firstHandle = ref MemoryMarshal.GetReference(handles);
        int expectedAllocations = handles.Length;
        int i = 0, length = handles.Length;
        for (; i < length; i += 2)
        {
            ref SafeHandle currHandle = ref Unsafe.Add(ref firstHandle, i);
            currHandle = heap.Alloc(heap.AllocCount);
            try
            {
                if (currHandle.IsInvalid)
                {
                    Assert.Fail($"Failed to refill gap at index {i}.");
                }

                heap.StampMemory(currHandle, (uint)(i + expectedAllocations));
            }
            catch
            {
                currHandle.Dispose();
                throw;
            }
        }
    }

    private static void RevalidateMemory(TestHeap heap, ReadOnlySpan<SafeHandle> handles)
    {
        Assert.True((handles.Length & 1) == 0, "Handles length must be even for checkerboard validation.");
        ref SafeHandle firstHandle = ref MemoryMarshal.GetReference(handles);
        int expectedAllocations = handles.Length, i = 0;
        while (i < handles.Length)
        {
            heap.VerifyMemory(Unsafe.Add(ref firstHandle, i), (uint)(i++ + expectedAllocations));
            heap.VerifyMemory(Unsafe.Add(ref firstHandle, i), (uint)i++);
        }
    }

    // -------------------------------------------------------------------------
    // 2. Realistic Concurrent Workload + Integrity + External Trace
    // -------------------------------------------------------------------------
    [Theory(Timeout = Timeout)]
    [InlineData(4, 5_000, 1337)]
    [InlineData(8, 10_000, 42)]
    public async Task ConcurrentWorkload_PreservesIntegrityUnderContention(int threadCount, int opsPerThread, int baseSeed)
    {
        ConcurrentTestHeap heap = new(threadCount, opsPerThread, totalElements: 16_384, stride: 32, allocCount: 64);
        StrongBox<uint> nextAllocID = new(uint.MaxValue);
        void Execute(IList<WorkloadItem> inflight, ICollection<TraceEvent> traceEvents)
        {
            Seed seed = (Seed)baseSeed;
            for (int i = 0; i < opsPerThread; i++)
            {
                heap.StoppingToken.ThrowIfCancellationRequested();
                if (inflight.Count == 0 || (inflight.Count < 48 && Randomizer.Condition(++seed, Chance.Even)))
                {
                    int count = (int)(Randomizer.MinBiasedRange(1.0f, 17.0f, ++seed) + 0.5f);
                    uint allocID = Interlocked.Increment(ref nextAllocID.Value);
                    nuint byteLength = (uint)count * 32U;
                    TraceEvent.BeginTrace();
                    SafeHandle handle = heap.Alloc(count);
                    TraceEvent traceEvent = TraceEvent.EndTrace(TraceOp.Alloc, allocID, (nuint)handle.DangerousGetHandle(), byteLength);
                    traceEvents.Add(traceEvent);
                    heap.StampMemory(handle, allocID, (int)(byteLength / sizeof(ulong)));
                    inflight.Add(new WorkloadItem(handle, allocID, byteLength));
                }
                else
                {
                    int indexToRemove = Randomizer.UniformRange(++seed, inflight.Count);
                    WorkloadItem work = inflight[indexToRemove];
                    int lastIndex = inflight.Count - 1;
                    if (indexToRemove != lastIndex)
                    {
                        (inflight[indexToRemove], inflight[lastIndex]) = (inflight[lastIndex], inflight[indexToRemove]);
                    }

                    inflight.RemoveAt(lastIndex);
                    SafeHandle handle = work.Handle;
                    int wordCount = (int)(work.ByteLength / sizeof(ulong));
                    heap.VerifyMemory(handle, work.AllocID, wordCount);
                    heap.PoisonMemory(handle, wordCount);
                    TraceEvent.BeginTrace();
                    handle.Dispose();
                    TraceEvent traceEvent = TraceEvent.EndTrace(TraceOp.Free, work.AllocID, (nuint)handle.DangerousGetHandle(), work.ByteLength);
                    traceEvents.Add(traceEvent);
                }
            }
        }

        try
        {
            await Task.WhenAll(heap.RunTestAsync(Execute), WriteTestArtifactsAsync(heap.TraceEvents));
        }
        finally
        {
            heap.Dispose();
        }
    }

    // -------------------------------------------------------------------------
    // 3. Targeted Chunk-Shift Contention Stress Test
    // -------------------------------------------------------------------------
    [Fact(Timeout = Timeout)]
    public async Task SinglePageShiftStress_NoCorruptionOrLivelock()
    {
        // 64 elements forces all contention onto the first chunk's shift paths
        using var heap = new TestHeap(totalElements: 64, stride: 16, allocCount: 1);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));

        // Pre-fill 48 of 64 slots so shifts are frequently triggered
        SafeHandle[] anchors = new SafeHandle[48];
        for (int i = 0; i < anchors.Length; i++)
        {
            anchors[i] = heap.Alloc(1);
            heap.StampMemory(anchors[i], (uint)(1_000_000 + i));
        }

        try
        {
            Task[] workers = new Task[4];
            foreach (ref Task worker in workers.AsSpan())
            {
                worker = Task.Run(() =>
                {
                    for (int i = 0; i < 2_000; i++)
                    {
                        cts.Token.ThrowIfCancellationRequested();
                        using SafeHandle h = heap.Alloc(1);
                        uint id = (uint)(Environment.CurrentManagedThreadId * 100_000 + i);
                        heap.StampMemory(h, id);
                        Thread.SpinWait(10);
                        heap.VerifyMemory(h, id);
                        heap.PoisonMemory(h);
                    }
                }, cts.Token);
            }

            await Task.WhenAll(workers);

            // Ensure none of the pre-filled anchor nodes were corrupted by concurrent shifts
            for (int i = 0; i < anchors.Length; i++)
            {
                heap.VerifyMemory(anchors[i], (uint)(1_000_000 + i));
            }
        }
        finally
        {
            foreach (var a in anchors)
            {
                a.Dispose();
            }
        }
    }

    private Task WriteTestArtifactsAsync(IEnumerable<ImmutableArray<TraceEvent>> traceEvents, [CallerMemberName] string? testName = null)
    {
        DateTime now = DateTime.UtcNow;
        ImmutableArray<TestArtifactWriter> artifWriters = TestArtifactWriter.Writers;
        ChannelWriter<TraceEvent>[] fileWriters = new ChannelWriter<TraceEvent>[artifWriters.Length];
        ref ChannelWriter<TraceEvent> currFileWriter = ref MemoryMarshal.GetArrayDataReference(fileWriters);
        Task[] tasks = new Task[artifWriters.Length + 1];
        ref Task currTask = ref MemoryMarshal.GetArrayDataReference(tasks);

        foreach (TestArtifactWriter artifWriter in artifWriters)
        {
            Channel<TraceEvent> channel = Channel.CreateUnbounded<TraceEvent>(_channelOptions);
            currFileWriter = channel.Writer;
            currFileWriter = ref Unsafe.Add(ref currFileWriter, 1);
            currTask = BuildArtifactFileAsync(channel.Reader, artifWriter, testName, now);
            currTask = ref Unsafe.Add(ref currTask, 1);
        }

        currTask = Task.Run(() => BroadcastTraceEvents(traceEvents, fileWriters));
        return Task.WhenAll(tasks);
    }

    private static void BroadcastTraceEvents(IEnumerable<ImmutableArray<TraceEvent>> traceEvents, ChannelWriter<TraceEvent>[] fileWriters)
    {
        try
        {
            foreach (ImmutableArray<TraceEvent> bag in traceEvents)
            {
                foreach (TraceEvent traceEvent in bag)
                {
                    foreach (ChannelWriter<TraceEvent> fileWriter in fileWriters)
                    {
                        fileWriter.TryWrite(traceEvent);
                    }
                }
            }
        }
        finally
        {
            foreach (ChannelWriter<TraceEvent> fileWriter in fileWriters)
            {
                fileWriter.Complete();
            }
        }
    }

    private async Task BuildArtifactFileAsync(ChannelReader<TraceEvent> reader, TestArtifactWriter artifWriter, string? testName, DateTime time)
    {
        FileInfo file = new(artifWriter.GetAbsoluteFileName(time, testName));
        file.Directory?.Create();
        using FileWriter fileWriter = new(file.FullName);
        artifWriter.WriteHeader(fileWriter);
        await foreach (TraceEvent traceEvent in reader.ReadAllAsync())
        {
            artifWriter.WriteTrace(fileWriter, traceEvent);
        }

        artifWriter.WriteFooter(fileWriter);
        output.WriteLine($"Trace written to: {file.FullName}");
    }
}
