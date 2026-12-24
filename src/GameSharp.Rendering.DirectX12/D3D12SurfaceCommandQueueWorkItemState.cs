using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TerraFX.Interop.DirectX;

namespace GameSharp.Rendering.DirectX12;

[StructLayout(LayoutKind.Sequential)]
internal readonly struct D3D12SurfaceCommandQueueWorkItemState : ID3D12CommandQueueWorkItemState<D3D12SurfaceCommandQueueWorkItemState, ID3D12GraphicsCommandList4>
{
    private readonly D3D12Surface _renderTarget;
    public required D3D12Surface RenderTarget
    {
        get => _renderTarget;
        init => _renderTarget = value;
    }

    private readonly D3D12GraphicsCommandListSafeHandle<ID3D12GraphicsCommandList4> _computePass;
    public required D3D12GraphicsCommandListSafeHandle<ID3D12GraphicsCommandList4> ComputePass
    {
        get => _computePass;
        init => _computePass = value;
    }

    private readonly D3D12GraphicsCommandListSafeHandle<ID3D12GraphicsCommandList4> _renderPass;
    public required D3D12GraphicsCommandListSafeHandle<ID3D12GraphicsCommandList4> RenderPass
    {
        get => _renderPass;
        init => _renderPass = value;
    }

    private readonly ulong _fenceValue;
    public ulong FenceValue
    {
        get => _fenceValue;
        init => _fenceValue = value;
    }

    private readonly D3D12_CPU_DESCRIPTOR_HANDLE _cpuDescriptorHandle;
    public D3D12_CPU_DESCRIPTOR_HANDLE CpuDescriptorHandle
    {
        get => _cpuDescriptorHandle;
        init => _cpuDescriptorHandle = value;
    }

    readonly ReadOnlySpan<ComSafeHandle<ID3D12GraphicsCommandList4>> ID3D12CommandQueueWorkItemState<D3D12SurfaceCommandQueueWorkItemState, ID3D12GraphicsCommandList4>.CommandLists
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            ref ComSafeHandle<ID3D12GraphicsCommandList4> computePass = ref Unsafe.As<D3D12GraphicsCommandListSafeHandle<ID3D12GraphicsCommandList4>, ComSafeHandle<ID3D12GraphicsCommandList4>>(ref Unsafe.AsRef(in _computePass));
            return MemoryMarshal.CreateReadOnlySpan(ref computePass, 2);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void OnCompleted(D3D12CommandQueueWorkItem<D3D12SurfaceCommandQueueWorkItemState, ID3D12GraphicsCommandList4> workItem)
    {
        RenderTarget.OnCommandListCompleted(ComputePass, RenderPass, CpuDescriptorHandle);
    }
}
