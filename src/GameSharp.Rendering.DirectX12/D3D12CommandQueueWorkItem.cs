using System.Runtime.CompilerServices;
using System.Threading.Tasks.Sources;
using TerraFX.Interop.DirectX;

namespace GameSharp.Rendering.DirectX12;

internal sealed class D3D12CommandQueueWorkItem<TState, TCommandList> : IValueTaskSource, IDisposable
    where TState : struct, ID3D12CommandQueueWorkItemState<TState, TCommandList>
    where TCommandList : unmanaged, ID3D12CommandList.Interface
{
    private readonly D3D12CommandQueueWorkItemPool<TState, TCommandList> _pool;
    private readonly ManualResetEventSlim _renderingEvent;
    private readonly RegisteredWaitHandle _waitHandleRegistration;
    private ManualResetValueTaskSourceCore<byte> _mrvtsc;
    private bool _wasSet;
    private CancellationTokenRegistration _cancellationTokenRegistration;
    public ComSafeHandle<ID3D12CommandQueue> CommandQueue { get; }
    public ComSafeHandle<ID3D12Fence> Fence { get; }
    public TState State;

    public D3D12CommandQueueWorkItem(ComSafeHandle<ID3D12CommandQueue> commandQueue, 
        ComSafeHandle<ID3D12Fence> fence, 
        D3D12CommandQueueWorkItemPool<TState, TCommandList> pool)
    {
        _pool = pool;
        CommandQueue = commandQueue;
        Fence = fence;
        _mrvtsc = new ManualResetValueTaskSourceCore<byte>() { RunContinuationsAsynchronously = true };
        _renderingEvent = new ManualResetEventSlim(initialState: false);
        _waitHandleRegistration = ThreadPool.RegisterWaitForSingleObject(_renderingEvent.WaitHandle,
            static (state, timedOut) => Unsafe.As<D3D12CommandQueueWorkItem<TState, TCommandList>>(state!).OnRenderingCompleted(), 
            this, 
            Timeout.InfiniteTimeSpan, 
            executeOnlyOnce: false);
    }

    public unsafe ValueTask DispatchAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ulong fenceValue = State.FenceValue;
        ReadOnlySpan<ComSafeHandle<TCommandList>> cmdListHandles = State.CommandLists;
        ID3D12CommandList** cmdListPtrs = stackalloc ID3D12CommandList*[cmdListHandles.Length];
        bool* hasCmdListRefs = stackalloc bool[cmdListHandles.Length];
        int i = 0;
        try
        {
            foreach (ComSafeHandle<TCommandList> cmdListHandle in cmdListHandles)
            {
                cmdListPtrs[i] = cmdListHandle.AddRefAndGet<ID3D12CommandList>(out hasCmdListRefs[i]);
                i++;
            }

            CommandQueue.Enqueue((uint)cmdListHandles.Length, cmdListPtrs);
            CommandQueue.Enqueue(Fence, fenceValue);
            Fence.SetEventOnCompletion(fenceValue, _renderingEvent.WaitHandle);
            if (cancellationToken.CanBeCanceled)
            {
                _cancellationTokenRegistration = cancellationToken.UnsafeRegister(
                    static (s, ct) => Unsafe.As<D3D12CommandQueueWorkItem<TState, TCommandList>>(s!).SetCancelled(ct),
                    this);
            }

            return new ValueTask(this, _mrvtsc.Version);
        }
        finally
        {
            while (--i >= 0)
            {
                cmdListHandles[i].Release(hasCmdListRefs[i]);
            }
        }
    }

    public void Reset()
    {
        _cancellationTokenRegistration = default;
        _wasSet = false;
        _mrvtsc.Reset();
    }

    private void OnRenderingCompleted()
    {
        _cancellationTokenRegistration.Dispose();
        _renderingEvent.Reset();
        if (!Interlocked.Exchange(ref _wasSet, true))
        {
            _mrvtsc.SetResult(default);
        }
        
        State.OnCompleted(this);
    }

    public void GetResult(short token)
    {
        _mrvtsc.GetResult(token);
        _pool.Return(this);
    }

    public ValueTaskSourceStatus GetStatus(short token)
    {
        return _mrvtsc.GetStatus(token);
    }

    public void OnCompleted(Action<object?> continuation, object? state, short token, ValueTaskSourceOnCompletedFlags flags)
    {
        _mrvtsc.OnCompleted(continuation, state, token, flags);
    }

    public void Dispose()
    {
        _waitHandleRegistration.Unregister(_renderingEvent.WaitHandle);
        _renderingEvent.Dispose();
    }

    private void SetCancelled(CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref _wasSet, true))
        {
            return;
        }

        OperationCanceledException exception = new(cancellationToken);
        _mrvtsc.SetException(exception);
    }
}
