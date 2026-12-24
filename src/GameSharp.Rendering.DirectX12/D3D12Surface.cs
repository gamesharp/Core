using GameSharp.Mathematics;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TerraFX.Interop.DirectX;
using TerraFX.Interop.Windows;
using static TerraFX.Interop.Windows.Windows;

namespace GameSharp.Rendering.DirectX12;

internal sealed class D3D12Surface : IDisposable, ISurface
{
    private const uint MaxInFlightFrames = 2;
    private readonly long _startTicks;
    private ulong _frameCount;
    private long _currentTicks;
    private readonly ComSafeHandle<IDXGISwapChain3> _swapChain;
    private readonly ComSafeHandle<ID3D12Fence> _fence;
    private readonly ComSafeHandle<ID3D12CommandQueue> _commandQueue;
    private readonly D3D12GraphicsCommandList4Pool<ID3D12Device10> _cmdListPool;
    private readonly D3D12CommandQueueWorkItemPool<D3D12SurfaceCommandQueueWorkItemState, ID3D12GraphicsCommandList4> _workItemPool;
    private readonly ReaderWriterLockSlim _swapChainLock;
    private InlineArray2<D3D12Texture> _backBuffers;
    private bool _disposed;
    private Int2 _size;
    public Int2 Size
    {
        get => _size;
        set
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed), this);
            if (value != _size)
            {
                Resize(value);
            }
        }
    }

    public D3D12GraphicsDevice Device { get; }
    IGraphicsDevice ISurface.Device => Device;

    public unsafe D3D12Surface(D3D12GraphicsDevice device, ComSafeHandle<IDXGIFactory6> factory, HWND windowPtr, Int2 initialState)
    {
        Device = device;
        _size = initialState;
        _startTicks = _currentTicks = Stopwatch.GetTimestamp();
        try
        {
            _fence = device.Handle.CreateFence(initialValue: ulong.MinValue, D3D12_FENCE_FLAGS.D3D12_FENCE_FLAG_NONE);
            D3D12_COMMAND_QUEUE_DESC queueDesc = new()
            {
                Type = D3D12_COMMAND_LIST_TYPE.D3D12_COMMAND_LIST_TYPE_DIRECT,
                Priority = (int)D3D12_COMMAND_QUEUE_PRIORITY.D3D12_COMMAND_QUEUE_PRIORITY_GLOBAL_REALTIME,
                Flags = D3D12_COMMAND_QUEUE_FLAGS.D3D12_COMMAND_QUEUE_FLAG_NONE,
                NodeMask = 0
            };

            _commandQueue = device.Handle.CreateCommandQueue(&queueDesc);
            DXGI_SWAP_CHAIN_DESC1 swapChainDesc = new()
            {
                Width = (uint)initialState.X,
                Height = (uint)initialState.Y,
                Format = DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_UNORM,
                SampleDesc = new DXGI_SAMPLE_DESC { Count = 1, Quality = 0 },
                BufferUsage = DXGI.DXGI_USAGE_RENDER_TARGET_OUTPUT,
                BufferCount = MaxInFlightFrames,
                SwapEffect = DXGI_SWAP_EFFECT.DXGI_SWAP_EFFECT_FLIP_DISCARD,
                Scaling = DXGI_SCALING.DXGI_SCALING_STRETCH,
                AlphaMode = DXGI_ALPHA_MODE.DXGI_ALPHA_MODE_IGNORE
            };

            _swapChain = new ComSafeHandle<IDXGISwapChain3>();
            factory.CreateSwapChainForHwnd(
                _commandQueue,
                windowPtr,
                &swapChainDesc,
                pFullscreenDesc: null,
                pRestrictToOutput: null,
                _swapChain);
            InitializeBackBuffers(initialState.X, initialState.Y, _backBuffers, _swapChain, Device);
            _cmdListPool = device.CommandListPool;
            _workItemPool = new D3D12CommandQueueWorkItemPool<D3D12SurfaceCommandQueueWorkItemState, ID3D12GraphicsCommandList4>(_commandQueue, _fence);           
            _swapChainLock = new ReaderWriterLockSlim(LockRecursionPolicy.NoRecursion);
        }
        catch
        {
            _fence?.Dispose();
            _commandQueue?.Dispose();
            _swapChain?.Dispose();
            _swapChainLock?.Dispose();
            _workItemPool?.Dispose();
            foreach (D3D12Texture backBuffer in _backBuffers)
            {
                backBuffer?.Dispose();
            }

            throw;
        }
    }

    public ValueTask ExecuteAsync<TCompute, TRender>(ref TCompute computePass, ref TRender renderPass, CancellationToken cancellationToken)
        where TCompute : struct, IComputePass, allows ref struct
        where TRender : struct, IRenderPass, allows ref struct
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed), this);
        _swapChainLock.EnterReadLock();
        try
        {
            FrameContext ctx = AdvanceToNextFrame();
            TextureView backBuffer = new()
            {
                Texture = _backBuffers[(int)_swapChain.GetCurrentBackBufferIndex()],
                Aspect = TextureAspect.All
            };

            D3D12CommandQueueWorkItem<D3D12SurfaceCommandQueueWorkItemState, ID3D12GraphicsCommandList4> workItem = _workItemPool.Get();
            try
            {
                D3D12GraphicsCommandListSafeHandle<ID3D12GraphicsCommandList4> computeCmdList = Compute(ref computePass, in backBuffer, in ctx);
                try
                {
                    D3D12GraphicsCommandListSafeHandle<ID3D12GraphicsCommandList4> renderCmdList = Render(ref renderPass, 
                        in backBuffer, 
                        in ctx, 
                        out D3D12_CPU_DESCRIPTOR_HANDLE cpuDescHandle);
                    workItem.State = new D3D12SurfaceCommandQueueWorkItemState
                    {
                        RenderTarget = this,
                        ComputePass = computeCmdList,
                        RenderPass = renderCmdList,
                        FenceValue = ctx.Index,
                        CpuDescriptorHandle = cpuDescHandle
                    };

                    return workItem.DispatchAsync(cancellationToken);
                }
                catch
                {
                    _cmdListPool.Return(computeCmdList);
                    throw;
                }
            }
            catch
            {
                _workItemPool.Return(workItem);
                throw;
            }
        }
        catch
        {
            _swapChainLock.ExitReadLock();
            throw;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, true))
        {
            return;
        }

        _workItemPool.Dispose();
        _swapChainLock.Dispose();
        _fence.Dispose();
        _commandQueue.Dispose();
        _swapChain.Dispose();
        foreach (D3D12Texture backBuffer in _backBuffers)
        {
            backBuffer.Dispose();
        }
    }

    private unsafe D3D12GraphicsCommandListSafeHandle<ID3D12GraphicsCommandList4> Compute<TCompute>(ref TCompute computePass, 
        ref readonly TextureView backBuffer, 
        ref readonly FrameContext ctx) where TCompute : 
        struct, IComputePass, allows ref struct
    {
        D3D12GraphicsCommandListSafeHandle<ID3D12GraphicsCommandList4> cmdList = _cmdListPool.Get();
        try
        {
            cmdList.SetName(computePass.Label);
            ID3D12GraphicsCommandList4* cmdListPtr = cmdList.AddRefAndGet<ID3D12GraphicsCommandList4>(out bool hasCmdListRef);
            D3D12ComputePassEncoder computePassEncoder = new() { commandList = cmdListPtr };
            try
            {
                if (computePass.TryGetTimestampWrites(out PassTimestampWrites timestampWrites))
                {
#if DEBUG
                    ComSafeHandle<ID3D12QueryHeap> queryHeap = (ComSafeHandle<ID3D12QueryHeap>)timestampWrites.QuerySet;
#else
                    ComSafeHandle<ID3D12QueryHeap> queryHeap = Unsafe.As<ComSafeHandle<ID3D12QueryHeap>>(timestampWrites.QuerySet);
#endif
                    ID3D12QueryHeap* queryHeapPtr = queryHeap.AddRefAndGet<ID3D12QueryHeap>(out bool hasHeapRef);
                    try
                    {
                        cmdListPtr->EndQuery(queryHeapPtr, D3D12_QUERY_TYPE.D3D12_QUERY_TYPE_TIMESTAMP, (uint)timestampWrites.BeginningOfPassWriteIndex);
                        computePass.Prepare(backBuffer, in ctx, ref computePassEncoder);
                        cmdListPtr->EndQuery(queryHeapPtr, D3D12_QUERY_TYPE.D3D12_QUERY_TYPE_TIMESTAMP, (uint)timestampWrites.EndOfPassWriteIndex);
                    }
                    finally
                    {
                        queryHeap.Release(hasHeapRef);
                    }
                }
                else
                {
                    computePass.Prepare(backBuffer, in ctx, ref computePassEncoder);
                }

                cmdListPtr->Close();
                return cmdList;
            }
            finally
            {
                cmdList.Release(hasCmdListRef);
            }
        }
        catch
        {
            _cmdListPool.Return(cmdList);
            throw;
        }
    }

    private unsafe D3D12GraphicsCommandListSafeHandle<ID3D12GraphicsCommandList4> Render<T>(ref T renderPass,
        ref readonly TextureView backBuffer,
        ref readonly FrameContext ctx,
        out D3D12_CPU_DESCRIPTOR_HANDLE cpuDescHandle)
        where T : struct, IRenderPass, allows ref struct
    {
        D3D12GraphicsCommandListSafeHandle<ID3D12GraphicsCommandList4> cmdList = _cmdListPool.Get();
        cpuDescHandle = default;
        try
        {
            cmdList.SetName(renderPass.Label);
            if (renderPass.ColorAttachments is { IsEmpty: false } colorAttachments)
            {
                Span<D3D12_RENDER_PASS_RENDER_TARGET_DESC> targetDescriptors =
                    stackalloc D3D12_RENDER_PASS_RENDER_TARGET_DESC[colorAttachments.Length];
#if DEBUG
                D3D12Texture texture = (D3D12Texture)backBuffer.Texture;
#else
                D3D12Texture texture = Unsafe.As<D3D12Texture>(backBuffer.Texture);
#endif
                D3D12_RENDER_TARGET_VIEW_DESC rtvDesc = new()
                {
                    Format = texture.NativeFormat,
                    ViewDimension = D3D12_RTV_DIMENSION.D3D12_RTV_DIMENSION_TEXTURE2D
                };

                cpuDescHandle = Device.RentRenderTargetViewHandle(texture, rtvDesc);
                GetRenderTargets(colorAttachments, targetDescriptors, cpuDescHandle);
                D3D12_RENDER_PASS_RENDER_TARGET_DESC* targetDescPtr = (D3D12_RENDER_PASS_RENDER_TARGET_DESC*)
                    Unsafe.AsPointer(ref MemoryMarshal.GetReference(targetDescriptors));
                if (renderPass.TryGetDepthStencilAttachment(out RenderPassDepthStencilAttachment dsAttachment))
                {
                    D3D12_RENDER_PASS_DEPTH_STENCIL_DESC dsDesc = GetDepthStencilDescriptor(dsAttachment);
                    cmdList.BeginRenderPass((uint)colorAttachments.Length,
                        targetDescPtr,
                        &dsDesc,
                        D3D12_RENDER_PASS_FLAGS.D3D12_RENDER_PASS_FLAG_NONE);
                }
                else
                {
                    cmdList.BeginRenderPass(
                        (uint)colorAttachments.Length,
                        targetDescPtr,
                        depthStencilDesc: null,
                        D3D12_RENDER_PASS_FLAGS.D3D12_RENDER_PASS_FLAG_NONE);
                }
            }
            else if (renderPass.TryGetDepthStencilAttachment(out RenderPassDepthStencilAttachment dsAttachment))
            {
                D3D12_RENDER_PASS_DEPTH_STENCIL_DESC dsDesc = GetDepthStencilDescriptor(dsAttachment);
                cmdList.BeginRenderPass(numRenderTargets: 0,
                    renderTargetDescs: null,
                    &dsDesc,
                    D3D12_RENDER_PASS_FLAGS.D3D12_RENDER_PASS_FLAG_NONE);
            }
            else
            {
                cmdList.BeginRenderPass(numRenderTargets: 0,
                    renderTargetDescs: null,
                    depthStencilDesc: null,
                    D3D12_RENDER_PASS_FLAGS.D3D12_RENDER_PASS_FLAG_NONE);
            }

            ID3D12GraphicsCommandList4* cmdListPtr = cmdList.AddRefAndGet<ID3D12GraphicsCommandList4>(out bool hasCmdListRef);
            try
            {
                D3D12RenderPassEncoder renderPassEncoder = new() { commandList = cmdListPtr };
                renderPass.Prepare(backBuffer, in ctx, ref renderPassEncoder);
                cmdListPtr->EndRenderPass();
                cmdListPtr->Close();
                return cmdList;
            }
            finally
            {
                cmdList.Release(hasCmdListRef);
            }
        }
        catch
        {
            if (cpuDescHandle.ptr != nuint.Zero)
            {
                Device.ReturnRenderTargetViewHandle(cpuDescHandle);
            }

            _cmdListPool.Return(cmdList);
            throw;
        }
    }

    [SkipLocalsInit, MethodImpl(MethodImplOptions.AggressiveInlining)]
    private FrameContext AdvanceToNextFrame()
    {
        ulong currFrameCount = Volatile.Read(ref _frameCount), prevFrameCount;
        do
        {
            ulong newFrameCount = currFrameCount + 1;
            (currFrameCount, prevFrameCount) = (Interlocked.CompareExchange(ref _frameCount, newFrameCount, currFrameCount), currFrameCount);
        }
        while (currFrameCount != prevFrameCount);
        long currTicks = Stopwatch.GetTimestamp();
        long prevTicks = Interlocked.Exchange(ref _currentTicks, currTicks);
        return new FrameContext
        {
            Index = currFrameCount,
            Time = Stopwatch.GetElapsedTime(_startTicks, currTicks),
            DeltaTime = Stopwatch.GetElapsedTime(prevTicks, currTicks)
        };
    }

    public void OnCommandListCompleted(D3D12GraphicsCommandListSafeHandle<ID3D12GraphicsCommandList4> computeCmdList,
        D3D12GraphicsCommandListSafeHandle<ID3D12GraphicsCommandList4> renderCmdList,
        D3D12_CPU_DESCRIPTOR_HANDLE cpuDescHandle)
    {
        try
        {
            _swapChain.Present(syncInterval: 1, flags: 0u);
        }
        finally
        {
            _swapChainLock.ExitReadLock();
            _cmdListPool.Return(computeCmdList);
            _cmdListPool.Return(renderCmdList);
            if (cpuDescHandle.ptr != nuint.Zero)
            {
                Device.ReturnRenderTargetViewHandle(cpuDescHandle);
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Resize(Int2 newSize)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanAny(newSize, 0);
        _swapChainLock.EnterWriteLock();
        try
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed), this);
            if (newSize == _size)
            {
                return;
            }

            foreach (D3D12Texture backBuffer in _backBuffers)
            {
                backBuffer.Dispose();
            }

            _swapChain.ResizeBuffers(MaxInFlightFrames,
                (uint)newSize.X,
                (uint)newSize.Y,
                DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_UNORM,
                swapChainFlags: 0u);
            InitializeBackBuffers(newSize.X, newSize.Y, _backBuffers, _swapChain, Device);
            _size = newSize;
        }
        finally
        {
            _swapChainLock.ExitWriteLock();
        }
    }

    [SkipLocalsInit]
    private static unsafe void InitializeBackBuffers(int width, 
        int height, 
        Span<D3D12Texture> backBuffers, 
        ComSafeHandle<IDXGISwapChain3> swapChainHandle, 
        D3D12GraphicsDevice device)
    {
        IDXGISwapChain3* swapChainPtr = swapChainHandle.AddRefAndGet<IDXGISwapChain3>(out bool hasSwapChainPtr);
        uint i = 0;
        try
        {
            ID3D12Resource* resourcePtr;
            foreach (ref D3D12Texture backBuffer in backBuffers)
            {
                Marshal.ThrowExceptionForHR(swapChainPtr->GetBuffer(i, __uuidof<ID3D12Resource>(), (void**)&resourcePtr));
                backBuffer = new D3D12Texture(width, height, TextureFormat.Rgba8Unorm, DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_UNORM);
                Marshal.InitHandle(backBuffer, (nint)resourcePtr);
            }
        }
        catch
        {
            foreach (D3D12Texture backBuffer in backBuffers[..(int)i])
            {
                backBuffer.Dispose();
            }

            throw;
        }
        finally
        {
            swapChainHandle.Release(hasSwapChainPtr);
        }
    }

    private static void GetRenderTargets(ReadOnlySpan<RenderPassColorAttachment> colorAttachments,
        Span<D3D12_RENDER_PASS_RENDER_TARGET_DESC> targetDescriptors,
        D3D12_CPU_DESCRIPTOR_HANDLE cpuDescHandle)
    {
        ref D3D12_RENDER_PASS_RENDER_TARGET_DESC currDesc = ref MemoryMarshal.GetReference(targetDescriptors);
        foreach (RenderPassColorAttachment currAtt in colorAttachments)
        {
            currDesc.cpuDescriptor = cpuDescHandle;
            currDesc.BeginningAccess.Type = currAtt.LoadOp switch
            {
                LoadOp.Load => D3D12_RENDER_PASS_BEGINNING_ACCESS_TYPE.D3D12_RENDER_PASS_BEGINNING_ACCESS_TYPE_PRESERVE,
                LoadOp.Clear => D3D12_RENDER_PASS_BEGINNING_ACCESS_TYPE.D3D12_RENDER_PASS_BEGINNING_ACCESS_TYPE_CLEAR,
                _ => D3D12_RENDER_PASS_BEGINNING_ACCESS_TYPE.D3D12_RENDER_PASS_BEGINNING_ACCESS_TYPE_DISCARD
            };

            if (currAtt.LoadOp == LoadOp.Clear)
            {
                currDesc.BeginningAccess.Anonymous.Clear.ClearValue.Format = ((D3D12Texture)currAtt.View.Texture).NativeFormat;
                Unsafe.As<float, RGBA128>(ref currDesc.BeginningAccess.Anonymous.Clear.ClearValue.Anonymous.Color.e0) = currAtt.ClearColor;
            }

            currDesc.EndingAccess.Type = currAtt.StoreOp == StoreOp.Store
                ? D3D12_RENDER_PASS_ENDING_ACCESS_TYPE.D3D12_RENDER_PASS_ENDING_ACCESS_TYPE_PRESERVE
                : D3D12_RENDER_PASS_ENDING_ACCESS_TYPE.D3D12_RENDER_PASS_ENDING_ACCESS_TYPE_DISCARD;
            currDesc = ref Unsafe.Add(ref currDesc, 1);
        }
    }

    private static D3D12_RENDER_PASS_DEPTH_STENCIL_DESC GetDepthStencilDescriptor(RenderPassDepthStencilAttachment attachment)
    {
        D3D12_RENDER_PASS_DEPTH_STENCIL_DESC dsDesc = default;
        dsDesc.DepthBeginningAccess.Type = attachment.DepthLoadOp switch
        {
            LoadOp.Load => D3D12_RENDER_PASS_BEGINNING_ACCESS_TYPE.D3D12_RENDER_PASS_BEGINNING_ACCESS_TYPE_PRESERVE,
            LoadOp.Clear => D3D12_RENDER_PASS_BEGINNING_ACCESS_TYPE.D3D12_RENDER_PASS_BEGINNING_ACCESS_TYPE_CLEAR,
            _ => D3D12_RENDER_PASS_BEGINNING_ACCESS_TYPE.D3D12_RENDER_PASS_BEGINNING_ACCESS_TYPE_DISCARD
        };

        dsDesc.DepthBeginningAccess.Anonymous.Clear.ClearValue.DepthStencil.Depth = attachment.ClearDepth;
        dsDesc.DepthEndingAccess.Type = attachment.DepthStoreOp == StoreOp.Store
            ? D3D12_RENDER_PASS_ENDING_ACCESS_TYPE.D3D12_RENDER_PASS_ENDING_ACCESS_TYPE_PRESERVE
            : D3D12_RENDER_PASS_ENDING_ACCESS_TYPE.D3D12_RENDER_PASS_ENDING_ACCESS_TYPE_DISCARD;
        return dsDesc;
    }
}
