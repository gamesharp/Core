using GameSharp.Mathematics;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using TerraFX.Interop.DirectX;

namespace GameSharp.Rendering.DirectX12;

internal ref struct D3D12ComputePassEncoder : IComputePassEncoder
{
    internal D3D12CommandEncoder commandEncoder;
    internal unsafe ID3D12CommandSignature* dispatchIndirectSignature;
    private D3D12ComputePipeline? _currentPipeline;

    public string? Label
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        readonly get => commandEncoder.Label;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set => commandEncoder.Label = value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly void Clear<T>(IBuffer<T> buffer, int startIndex, int count) where T : unmanaged
    {
        commandEncoder.Clear(buffer, startIndex, count);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void CopyBufferToBuffer<T>(IBuffer<T> source, IBuffer<T> destination, int sourceIndex, int destinationIndex, int count) where T : unmanaged
    {
        commandEncoder.CopyBufferToBuffer(source, destination, sourceIndex, destinationIndex, count);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void CopyBufferToTexture<T>(IBuffer<T> source, in TextureView destination, in Int3 count) where T : unmanaged
    {
        commandEncoder.CopyBufferToTexture(source, destination, count);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void CopyTextureToBuffer<T>(in TextureView source, IBuffer<T> destination, in Int3 count) where T : unmanaged
    {
        commandEncoder.CopyTextureToBuffer(source, destination, count);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void CopyTextureToTexture(in TextureView source, in TextureView destination, in Int3 count)
    {
        commandEncoder.CopyTextureToTexture(source, destination, count);
    }

    public unsafe void DispatchWorkgroups(Int3 count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanAny(count, 0);
        commandEncoder.handle->Dispatch((uint)count.X, (uint)count.Y, (uint)count.Z);
    }

    public unsafe void DispatchWorkgroupsIndirect<T>(IBuffer<T> indirectBuffer, int startIndex) where T : unmanaged
    {
        ArgumentNullException.ThrowIfNull(indirectBuffer);
        ThrowHelpers.ThrowIfIndexOutOfRange(startIndex, indirectBuffer.Length);
        ID3D12Resource* bufPtr = indirectBuffer.Handle.AddRefAndGet<ID3D12Resource>(out bool hasRef);
        try
        {
            ulong byteOffset = (ulong)startIndex * (ulong)sizeof(T);
            commandEncoder.handle->ExecuteIndirect(
                dispatchIndirectSignature,
                MaxCommandCount: 1,
                bufPtr,
                byteOffset,
                pCountBuffer: null,
                CountBufferOffset: 0);
        }
        finally
        {
            indirectBuffer.Handle.Release(hasRef);
        }
    }

    public unsafe void InsertDebugMarker(string markerLabel)
    {
        ArgumentNullException.ThrowIfNull(markerLabel);
        fixed (char* pLabel = markerLabel)
        {
            commandEncoder.handle->SetMarker(Metadata: 0, pLabel, (uint)(markerLabel.Length * sizeof(char)));
        }
    }

    public unsafe void PopDebugGroup()
    {
        commandEncoder.handle->EndEvent();
    }

    public unsafe void PushDebugGroup(string groupLabel)
    {
        ArgumentNullException.ThrowIfNull(groupLabel);
        fixed (char* pLabel = groupLabel)
        {
            commandEncoder.handle->BeginEvent(Metadata: 0, pLabel, (uint)(groupLabel.Length * sizeof(char)));
        }
    }

    public unsafe void SetBindGroup(int groupIndex, IBindGroup bindGroup, ReadOnlySpan<uint> dynamicOffsets = default)
    {
        ArgumentNullException.ThrowIfNull(bindGroup);
        ThrowIfNoPipelineIsSet();

        D3D12BindGroup d3dGroup = (D3D12BindGroup)bindGroup;
        RootGroupParameterMapping mapping = _currentPipeline.GroupMappings[groupIndex];

        if (mapping.CbvSrvUavRootParameterIndex is { } cbvIdx && d3dGroup.CbvSrvUavGpuHandle is { } gpuHandle)
        {
            commandEncoder.handle->SetComputeRootDescriptorTable((uint)cbvIdx, gpuHandle);
        }

        if (mapping.SamplerRootParameterIndex is { } sampIdx && d3dGroup.SamplerGpuHandle is { } sampHandle)
        {
            commandEncoder.handle->SetComputeRootDescriptorTable((uint)sampIdx, sampHandle);
        }
    }

    public unsafe void SetPipeline(IComputePipeline pipeline)
    {
        ArgumentNullException.ThrowIfNull(pipeline);

#if DEBUG
        D3D12ComputePipeline d3dPipeline = (D3D12ComputePipeline)pipeline;
#else
        D3D12ComputePipeline d3dPipeline = Unsafe.As<D3D12ComputePipeline>(pipeline);
#endif
        _currentPipeline = d3dPipeline;

        ID3D12PipelineState* psoPtr = d3dPipeline.AddRefAndGet<ID3D12PipelineState>(out bool hasPsoRef);
        ID3D12RootSignature* rootSigPtr = d3dPipeline.RootSignature.AddRefAndGet<ID3D12RootSignature>(out bool hasRootRef);
        try
        {
            commandEncoder.handle->SetPipelineState(psoPtr);
            commandEncoder.handle->SetComputeRootSignature(rootSigPtr);
        }
        finally
        {
            d3dPipeline.RootSignature.Release(hasRootRef);
            d3dPipeline.Release(hasPsoRef);
        }
    }

    [StackTraceHidden, MethodImpl(MethodImplOptions.AggressiveInlining)]
    private readonly void ThrowIfNoPipelineIsSet()
    {
        if (_currentPipeline is null)
        {
            ThrowNoPipelineIsSet();
        }
    }

    [DoesNotReturn, MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowNoPipelineIsSet()
    {
        throw new InvalidOperationException($"{nameof(SetPipeline)} must be called before {nameof(SetBindGroup)}.");
    }
}