using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace GameSharp.Interop.Tests;

internal sealed class ConcurrentTestHeap(int threadCount, int opsPerThread, int totalElements, uint stride, int allocCount) : 
    TestHeap(totalElements, stride, allocCount)
{
    private readonly CancellationTokenSource _cts = new(TimeSpan.FromSeconds(30));
    public CancellationToken StoppingToken => _cts.Token;
    private readonly BlockingCollection<ImmutableArray<TraceEvent>> _traceEvents = [with(boundedCapacity: threadCount)];
    public IEnumerable<ImmutableArray<TraceEvent>> TraceEvents => _traceEvents.GetConsumingEnumerable();
    private readonly Barrier _barrier = new(threadCount);
    private Action<IList<WorkloadItem>, ICollection<TraceEvent>>? _callback;

    public async Task RunTestAsync(Action<IList<WorkloadItem>, ICollection<TraceEvent>> callback)
    {
        if (Interlocked.Exchange(ref _callback, callback) is { })
        {
            throw new InvalidOperationException("Already started.");
        }

        Task[] workers = new Task[threadCount];
        foreach (ref Task worker in workers.AsSpan())
        {
            worker = Task.Run(DoWork, StoppingToken);
        }

        Task whenAll = Task.WhenAll(workers);
        await whenAll.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        _traceEvents.CompleteAdding();
        whenAll.GetAwaiter().GetResult();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        _cts.Dispose();
        _traceEvents.Dispose();
        _barrier.Dispose();
    }

    private void DoWork()
    {
        List<WorkloadItem> inflight = [with(capacity: 64)];
        ImmutableArray<TraceEvent>.Builder traceEvents = ImmutableArray.CreateBuilder<TraceEvent>(opsPerThread * 2);
        _barrier.SignalAndWait(StoppingToken);
        try
        {
            _callback!(inflight, traceEvents);
        }
        finally
        {
            foreach (WorkloadItem work in inflight)
            {
                SafeHandle handle = work.Handle;
                int wordCount = (int)(work.ByteLength / sizeof(ulong));
                VerifyMemory(handle, work.AllocID, wordCount);
                PoisonMemory(handle, wordCount);
                TraceEvent.BeginTrace();
                handle.Dispose();
                TraceEvent traceEvent = TraceEvent.EndTrace(TraceOp.Free, work.AllocID, (nuint)handle.DangerousGetHandle(), work.ByteLength);
                traceEvents.Add(traceEvent);
            }

            _traceEvents.Add(traceEvents.Count == traceEvents.Capacity ? traceEvents.MoveToImmutable() : traceEvents.ToImmutable());
        }
    }
}
