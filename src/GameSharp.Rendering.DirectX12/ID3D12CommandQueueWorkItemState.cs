using TerraFX.Interop.DirectX;

namespace GameSharp.Rendering.DirectX12;

internal interface ID3D12CommandQueueWorkItemState<TSelf, TCommandList> 
    where TSelf : struct, ID3D12CommandQueueWorkItemState<TSelf, TCommandList>
    where TCommandList : unmanaged, ID3D12CommandList.Interface
{
    ReadOnlySpan<ComSafeHandle<TCommandList>> CommandLists { get; }
    ulong FenceValue { get; }
    void OnCompleted(D3D12CommandQueueWorkItem<TSelf, TCommandList> workItem);
}
