using System.Runtime.InteropServices;
using TerraFX.Interop.DirectX;
using TerraFX.Interop.Windows;

namespace GameSharp.Rendering.DirectX12;

internal sealed class D3D12GraphicsCommandListSafeHandle<T>(ComSafeHandle<ID3D12CommandAllocator> allocHandle) : ComSafeHandle<T>
    where T : unmanaged, ID3D12GraphicsCommandList.Interface
{
    public ComSafeHandle<ID3D12CommandAllocator> AllocatorHandle { get; private set; } = allocHandle;

    public unsafe void Reset(ComSafeHandle<ID3D12CommandAllocator> cmdAllocHandle, ID3D12PipelineState* pInitialState = null)
    {
        ID3D12GraphicsCommandList* cmdListPtr = this.AddRefAndGet<ID3D12GraphicsCommandList>(out bool hasCmdListRef);
        ID3D12CommandAllocator* cmdAllocPtr = cmdAllocHandle.AddRefAndGet<ID3D12CommandAllocator>(out bool hasCmdAllocRef);
        HRESULT hr = cmdListPtr->Reset(cmdAllocPtr, pInitialState);
        cmdAllocHandle.Release(hasCmdAllocRef);
        this.Release(hasCmdListRef);
        Marshal.ThrowExceptionForHR(hr);
        AllocatorHandle = cmdAllocHandle;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            AllocatorHandle.Dispose();
        }
    }
}
