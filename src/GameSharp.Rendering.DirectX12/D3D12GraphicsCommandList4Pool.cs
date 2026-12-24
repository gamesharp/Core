using System.Diagnostics.CodeAnalysis;
using TerraFX.Interop.DirectX;

namespace GameSharp.Rendering.DirectX12;

internal sealed class D3D12GraphicsCommandList4Pool<TDevice>(ComSafeHandle<TDevice> device) : 
    ObjectPool<D3D12GraphicsCommandListSafeHandle<ID3D12GraphicsCommandList4>>
    where TDevice : unmanaged, ID3D12Device.Interface
{
    protected unsafe override D3D12GraphicsCommandListSafeHandle<ID3D12GraphicsCommandList4> Create()
    {
        ComSafeHandle<ID3D12CommandAllocator> cmdAlloc = device.CreateCommandAllocator(D3D12_COMMAND_LIST_TYPE.D3D12_COMMAND_LIST_TYPE_DIRECT);
        try
        {
            return device.CreateCommandList4(nodeMask: 0, 
                D3D12_COMMAND_LIST_TYPE.D3D12_COMMAND_LIST_TYPE_DIRECT, 
                cmdAlloc);
        }
        catch
        {
            cmdAlloc.Dispose();
            throw;
        }
    }

    protected override unsafe bool TryReset([NotNullWhen(true)] D3D12GraphicsCommandListSafeHandle<ID3D12GraphicsCommandList4>? item)
    {
        if (item is null)
        {
            return false;
        }

        ComSafeHandle<ID3D12CommandAllocator> allocHandle = item.AllocatorHandle;
        item.Reset(allocHandle);
        allocHandle.Reset();
        return true;
    }
}
