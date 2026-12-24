using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using TerraFX.Interop.DirectX;

namespace GameSharp.Rendering.DirectX12;

internal class D3D12CommandQueueWorkItemPool<TState, TCommandList>(ComSafeHandle<ID3D12CommandQueue> commandQueue, ComSafeHandle<ID3D12Fence> fence) : 
    ObjectPool<D3D12CommandQueueWorkItem<TState, TCommandList>>
    where TState : struct, ID3D12CommandQueueWorkItemState<TState, TCommandList>
    where TCommandList : unmanaged, ID3D12CommandList.Interface
{
    protected override D3D12CommandQueueWorkItem<TState, TCommandList> Create()
    {
        return new D3D12CommandQueueWorkItem<TState, TCommandList>(commandQueue, fence, this);
    }

    protected override bool TryReset([NotNullWhen(true)] D3D12CommandQueueWorkItem<TState, TCommandList>? item)
    {
        if (item is null)
        {
            return false;
        }

        item.Reset();
        if (RuntimeHelpers.IsReferenceOrContainsReferences<TState>())
        {
            item.State = default;
        }

        return true;
    }
}
