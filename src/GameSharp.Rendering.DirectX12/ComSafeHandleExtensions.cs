using Microsoft.Win32.SafeHandles;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TerraFX.Interop.DirectX;
using TerraFX.Interop.Windows;
using static TerraFX.Interop.Windows.Windows;

namespace GameSharp.Rendering.DirectX12;

internal static unsafe class ComSafeHandleExtensions
{
    extension<TObject>(ComSafeHandle<TObject> objHandle) where TObject : unmanaged, ID3D12Object.Interface
    {
        [Conditional("DEBUG"), SkipLocalsInit]
        public void SetName(string? name)
        {
            TObject* objPtr = objHandle.AddRefAndGet<TObject>(out bool hasRef);
            HRESULT hr;
            fixed (char* namePtr = name)
            {
                hr = objPtr->SetName(namePtr);
            }

            objHandle.Release(hasRef);
            Marshal.ThrowExceptionForHR(hr);
        }
    }

    extension<TAllocator>(ComSafeHandle<TAllocator> cmdAllocHandle) where TAllocator : unmanaged, ID3D12CommandAllocator.Interface
    {
        public void Reset()
        {
            TAllocator* cmdAllocPtr = cmdAllocHandle.AddRefAndGet<TAllocator>(out bool hasCmdAllocRef);
            HRESULT hr = cmdAllocPtr->Reset();
            cmdAllocHandle.Release(hasCmdAllocRef);
            Marshal.ThrowExceptionForHR(hr);
        }
    }

    extension<TQueue>(ComSafeHandle<TQueue> cmdQueueHandle) where TQueue : unmanaged, ID3D12CommandQueue.Interface
    {
        public void Enqueue(uint numCommandLists, ID3D12CommandList** ppCommandLists)
        {
            TQueue* cmdQueuePtr = cmdQueueHandle.AddRefAndGet<TQueue>(out bool hasQueueRef);
            cmdQueuePtr->ExecuteCommandLists(numCommandLists, ppCommandLists);
            cmdQueueHandle.Release(hasQueueRef);
        }

        public void Enqueue<TList>(ComSafeHandle<TList> commandList) where TList : unmanaged, ID3D12CommandList.Interface
        {
            TQueue* cmdQueuePtr = cmdQueueHandle.AddRefAndGet<TQueue>(out bool hasQueueRef);
            ID3D12CommandList* commandListPtr = commandList.AddRefAndGet<ID3D12CommandList>(out bool hasCmdListRef);
            cmdQueuePtr->ExecuteCommandLists(1u, &commandListPtr);
            commandList.Release(hasCmdListRef);
            cmdQueueHandle.Release(hasQueueRef);
        }

        public void Enqueue<TFence>(ComSafeHandle<TFence> fenceHandle, ulong value) where TFence : unmanaged, ID3D12Fence.Interface
        {
            TQueue* cmdQueuePtr = cmdQueueHandle.AddRefAndGet<TQueue>(out bool hasQueueRef);
            ID3D12Fence* fencePtr = fenceHandle.AddRefAndGet<ID3D12Fence>(out bool hasFenceRef);
            HRESULT hr = cmdQueuePtr->Signal(fencePtr, value);
            fenceHandle.Release(hasFenceRef);
            cmdQueueHandle.Release(hasQueueRef);
            Marshal.ThrowExceptionForHR(hr);
        }
    }

    extension<TDevice>(ComSafeHandle<TDevice> deviceHandle) where TDevice : unmanaged, ID3D12Device.Interface
    {
        [SkipLocalsInit]
        public ComSafeHandle<ID3D12CommandAllocator> CreateCommandAllocator(D3D12_COMMAND_LIST_TYPE type)
        {
            TDevice* devicePtr = deviceHandle.AddRefAndGet<TDevice>(out bool hasDeviceRef);
            ID3D12CommandAllocator* cmdAllocPtr;
            HRESULT hr = devicePtr->CreateCommandAllocator(type, __uuidof<ID3D12CommandAllocator>(), (void**)&cmdAllocPtr);
            deviceHandle.Release(hasDeviceRef);
            Marshal.ThrowExceptionForHR(hr);
            return ComSafeHandle<ID3D12CommandAllocator>.WithPtr(cmdAllocPtr);
        }

        [SkipLocalsInit]
        public D3D12GraphicsCommandListSafeHandle<ID3D12GraphicsCommandList4> CreateCommandList4<TAllocator>(uint nodeMask,
            D3D12_COMMAND_LIST_TYPE type,
            ComSafeHandle<TAllocator> cmdAllocHandle,
            ID3D12PipelineState* initialState = null)
            where TAllocator : unmanaged, ID3D12CommandAllocator.Interface
        {
            TDevice* devicePtr = deviceHandle.AddRefAndGet<TDevice>(out bool hasDeviceRef);
            ID3D12CommandAllocator* cmdAllocPtr = cmdAllocHandle.AddRefAndGet<ID3D12CommandAllocator>(out bool hasCmdAllocRef);
            ID3D12GraphicsCommandList4* cmdListPtr;
            HRESULT hr = devicePtr->CreateCommandList(nodeMask, type, cmdAllocPtr, initialState, __uuidof<ID3D12GraphicsCommandList4>(), (void**)&cmdListPtr);
            cmdAllocHandle.Release(hasCmdAllocRef);
            deviceHandle.Release(hasDeviceRef);
            Marshal.ThrowExceptionForHR(hr);
            ComSafeHandle<ID3D12CommandAllocator> allocHandle = ComSafeHandle<ID3D12CommandAllocator>.WithPtr(cmdAllocPtr);
            D3D12GraphicsCommandListSafeHandle<ID3D12GraphicsCommandList4> cmdListHandle = new(allocHandle);
            Marshal.InitHandle(cmdListHandle, (nint)cmdListPtr);
            return cmdListHandle;
        }

        [SkipLocalsInit]
        public ComSafeHandle<ID3D12CommandQueue> CreateCommandQueue(D3D12_COMMAND_QUEUE_DESC* desc)
        {
            TDevice* devicePtr = deviceHandle.AddRefAndGet<TDevice>(out bool hasDeviceRef);
            ID3D12CommandQueue* queuePtr;
            HRESULT hr = devicePtr->CreateCommandQueue(desc, __uuidof<ID3D12CommandQueue>(), (void**)&queuePtr);
            deviceHandle.Release(hasDeviceRef);
            Marshal.ThrowExceptionForHR(hr);
            return ComSafeHandle<ID3D12CommandQueue>.WithPtr(queuePtr);
        }

        [SkipLocalsInit]
        public ComSafeHandle<ID3D12Fence> CreateFence(ulong initialValue, D3D12_FENCE_FLAGS flags)
        {
            TDevice* devicePtr = deviceHandle.AddRefAndGet<TDevice>(out bool hasDeviceRef);
            ID3D12Fence* fencePtr;
            HRESULT hr = devicePtr->CreateFence(initialValue, flags, __uuidof<ID3D12Fence>(), (void**)&fencePtr);
            deviceHandle.Release(hasDeviceRef);
            Marshal.ThrowExceptionForHR(hr);
            return ComSafeHandle<ID3D12Fence>.WithPtr(fencePtr);
        }

        [SkipLocalsInit]
        public void CreateCommittedResource<T>(
            D3D12_HEAP_PROPERTIES* heapProperties,
            D3D12_HEAP_FLAGS heapFlags,
            D3D12_RESOURCE_DESC* resourceDesc,
            D3D12_RESOURCE_STATES initialResourceState,
            D3D12_CLEAR_VALUE* optimizedClearValue,
            ComSafeHandle<T> resourceHandle) 
            where T : unmanaged, ID3D12Resource.Interface
        {
            TDevice* devicePtr = deviceHandle.AddRefAndGet<TDevice>(out bool hasDeviceRef);
            T* resourcePtr;
            HRESULT hr = devicePtr->CreateCommittedResource(
                heapProperties,
                heapFlags,
                resourceDesc,
                initialResourceState,
                optimizedClearValue,
                __uuidof<T>(),
                (void**)&resourcePtr);
            deviceHandle.Release(hasDeviceRef);
            Marshal.ThrowExceptionForHR(hr);
            Marshal.InitHandle(resourceHandle, (nint)resourcePtr);
        }

        public void CreateRenderTargetView(ComSafeHandle<ID3D12Resource> resourceHandle, 
            DXGI_FORMAT format, 
            D3D12_RENDER_TARGET_VIEW_DESC* rtvDesc, 
            D3D12_CPU_DESCRIPTOR_HANDLE rtvHandle)
        {
            TDevice* devicePtr = deviceHandle.AddRefAndGet<TDevice>(out bool hasDeviceRef);
            ID3D12Resource* resourcePtr = resourceHandle.AddRefAndGet<ID3D12Resource>(out bool hasResourceRef);
            devicePtr->CreateRenderTargetView(resourcePtr, rtvDesc, rtvHandle);
            resourceHandle.Release(hasResourceRef);
            deviceHandle.Release(hasDeviceRef);
        }
    }

    extension<TDevice>(ComSafeHandle<TDevice> deviceHandle) where TDevice : unmanaged, ID3D12Device10.Interface
    {
        [SkipLocalsInit]
        public void CreateCommittedResource3<T>(D3D12_HEAP_PROPERTIES* pHeapProperties,
            D3D12_HEAP_FLAGS HeapFlags,
            D3D12_RESOURCE_DESC1* pDesc,
            D3D12_BARRIER_LAYOUT InitialLayout,
            D3D12_CLEAR_VALUE* pOptimizedClearValue,
            ID3D12ProtectedResourceSession* pProtectedSession,
            uint NumCastableFormats,
            DXGI_FORMAT* pCastableFormats,
            ComSafeHandle<T> resourceHandle) 
            where T : unmanaged, ID3D12Resource.Interface
        {
            TDevice* devicePtr = deviceHandle.AddRefAndGet<TDevice>(out bool hasDeviceRef);
            ID3D12Resource* resourcePtr;
            HRESULT hr = devicePtr->CreateCommittedResource3(pHeapProperties,
                HeapFlags,
                pDesc,
                InitialLayout,
                pOptimizedClearValue,
                pProtectedSession,
                NumCastableFormats,
                pCastableFormats,
                __uuidof<ID3D12Resource>(),
                (void**)&resourcePtr);
            deviceHandle.Release(hasDeviceRef);
            Marshal.ThrowExceptionForHR(hr);
            Marshal.InitHandle(resourceHandle, (nint)resourcePtr);
        }
    }

    extension<TFence>(ComSafeHandle<TFence> fenceHandle) where TFence : unmanaged, ID3D12Fence.Interface
    {
        public void Signal(ulong value)
        {
            TFence* fencePtr = fenceHandle.AddRefAndGet<TFence>(out bool hasRef);
            HRESULT hr = fencePtr->Signal(value);
            fenceHandle.Release(hasRef);
            Marshal.ThrowExceptionForHR(hr);
        }

        public void SetEventOnCompletion(ulong value, WaitHandle waitHandle)
        {
            SafeWaitHandle safeWaitHandle = waitHandle.SafeWaitHandle;
            HANDLE* eventHandlePtr = safeWaitHandle.AddRefAndGet<HANDLE>(out bool hasEventRef);
            TFence* fencePtr = fenceHandle.AddRefAndGet<TFence>(out bool hasRef);
            HRESULT hr = fencePtr->SetEventOnCompletion(value, *eventHandlePtr);
            safeWaitHandle.Release(hasEventRef);
            fenceHandle.Release(hasRef);
            Marshal.ThrowExceptionForHR(hr);
        }
    }

    extension<TList>(ComSafeHandle<TList> cmdListHandle) where TList : unmanaged, ID3D12GraphicsCommandList.Interface
    {
        public void Close()
        {
            TList* cmdListPtr = cmdListHandle.AddRefAndGet<TList>(out bool hasRef);
            HRESULT hr = cmdListPtr->Close();
            cmdListHandle.Release(hasRef);
            Marshal.ThrowExceptionForHR(hr);
        }
    }

    extension<TList>(ComSafeHandle<TList> cmdListHandle) where TList : unmanaged, ID3D12GraphicsCommandList4.Interface
    {
        public void BeginRenderPass(uint numRenderTargets, 
            D3D12_RENDER_PASS_RENDER_TARGET_DESC* renderTargetDescs, 
            D3D12_RENDER_PASS_DEPTH_STENCIL_DESC* depthStencilDesc, 
            D3D12_RENDER_PASS_FLAGS flags)
        {
            TList* cmdListPtr = cmdListHandle.AddRefAndGet<TList>(out bool hasRef);
            cmdListPtr->BeginRenderPass(numRenderTargets, renderTargetDescs, depthStencilDesc, flags);
            cmdListHandle.Release(hasRef);
        }

        public void EndRenderPass()
        {
            TList* cmdListPtr = cmdListHandle.AddRefAndGet<TList>(out bool hasRef);
            cmdListPtr->EndRenderPass();
            cmdListHandle.Release(hasRef);
        }
    }

    extension<TSwapChain>(ComSafeHandle<TSwapChain> swapChainHandle) where TSwapChain : unmanaged, IDXGISwapChain.Interface
    {
        public void Present(uint syncInterval, uint flags)
        {
            TSwapChain* swapChainPtr = swapChainHandle.AddRefAndGet<TSwapChain>(out bool hasRef);
            HRESULT hr = swapChainPtr->Present(syncInterval, flags);
            swapChainHandle.Release(hasRef);
            Marshal.ThrowExceptionForHR(hr);
        }

        public void ResizeBuffers(uint bufferCount, uint width, uint height, DXGI_FORMAT newFormat, uint swapChainFlags)
        {
            TSwapChain* swapChainPtr = swapChainHandle.AddRefAndGet<TSwapChain>(out bool hasRef);
            HRESULT hr = swapChainPtr->ResizeBuffers(bufferCount, width, height, newFormat, swapChainFlags);
            swapChainHandle.Release(hasRef);
            Marshal.ThrowExceptionForHR(hr);
        }
    }

    extension<TSwapChain>(ComSafeHandle<TSwapChain> swapChainHandle) where TSwapChain : unmanaged, IDXGISwapChain3.Interface
    {
        public uint GetCurrentBackBufferIndex()
        {
            TSwapChain* swapChainPtr = swapChainHandle.AddRefAndGet<TSwapChain>(out bool hasRef);
            uint index = swapChainPtr->GetCurrentBackBufferIndex();
            swapChainHandle.Release(hasRef);
            return index;
        }
    }

    extension<TFactory>(ComSafeHandle<TFactory> factoryHandle) where TFactory : unmanaged, IDXGIFactory6.Interface
    {
        [SkipLocalsInit]
        public void CreateSwapChainForHwnd<TDevice, TSwapChain>(ComSafeHandle<TDevice> device,
            HWND hWnd,
            DXGI_SWAP_CHAIN_DESC1* pDesc,
            DXGI_SWAP_CHAIN_FULLSCREEN_DESC* pFullscreenDesc,
            IDXGIOutput* pRestrictToOutput,
            ComSafeHandle<TSwapChain> swapChainHandle)
            where TDevice : unmanaged, IUnknown.Interface
            where TSwapChain : unmanaged, IDXGISwapChain.Interface
        {
            TFactory* factoryPtr = factoryHandle.AddRefAndGet<TFactory>(out bool hasFactoryRef);
            IUnknown* devicePtr = device.AddRefAndGet<IUnknown>(out bool hasDeviceRef);
            try
            {
                IDXGISwapChain1* swapChain1Ptr;
                Marshal.ThrowExceptionForHR(factoryPtr->CreateSwapChainForHwnd(devicePtr, hWnd, pDesc, pFullscreenDesc, pRestrictToOutput, &swapChain1Ptr));
                TSwapChain* swapChainPtr;
                Marshal.ThrowExceptionForHR(swapChain1Ptr->QueryInterface(__uuidof<TSwapChain>(), (void**)&swapChainPtr));
                Marshal.InitHandle(swapChainHandle, (nint)swapChainPtr);
            }
            finally
            {
                factoryHandle.Release(hasFactoryRef);
                device.Release(hasDeviceRef);
            }
        }
    }
}
