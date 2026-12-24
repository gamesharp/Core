using TerraFX.Interop.DirectX;

namespace GameSharp.Rendering.DirectX12;

internal unsafe ref struct D3D12RenderPassEncoder : IRenderPassEncoder
{
    public required ID3D12GraphicsCommandList4* commandList;

    public void BeginOcclusionQuery(int queryIndex)
    {
        throw new NotImplementedException();
    }

    public void Dispose()
    {
        if (commandList is not null)
        {
            commandList->EndRenderPass();
        }

        commandList = null;
    }

    public void Draw(int vertexCount, int instanceCount, int firstVertex, int firstInstance)
    {
        ObjectDisposedException.ThrowIf(commandList is null, nameof(D3D12RenderPassEncoder));
        ArgumentOutOfRangeException.ThrowIfNegative(vertexCount, nameof(vertexCount));
        ArgumentOutOfRangeException.ThrowIfNegative(instanceCount, nameof(instanceCount));
        ArgumentOutOfRangeException.ThrowIfNegative(firstVertex, nameof(firstVertex));
        ArgumentOutOfRangeException.ThrowIfNegative(firstInstance, nameof(firstInstance));
        commandList->DrawInstanced((uint)vertexCount, (uint)instanceCount, (uint)firstVertex, (uint)firstInstance);
    }

    public void DrawIndexed(int indexCount, int instanceCount, int firstIndex, int baseVertex, int firstInstance)
    {
        ObjectDisposedException.ThrowIf(commandList is null, nameof(D3D12RenderPassEncoder));
        ArgumentOutOfRangeException.ThrowIfNegative(indexCount, nameof(indexCount));
        ArgumentOutOfRangeException.ThrowIfNegative(instanceCount, nameof(instanceCount));
        ArgumentOutOfRangeException.ThrowIfNegative(firstIndex, nameof(firstIndex));
        ArgumentOutOfRangeException.ThrowIfNegative(firstInstance, nameof(firstInstance));
        commandList->DrawIndexedInstanced((uint)indexCount, (uint)instanceCount, (uint)firstIndex, baseVertex, (uint)firstInstance);
    }

    public void DrawIndexedIndirect<T>(IBuffer<T> indirectBuffer, int indirectOffset) where T : unmanaged
    {
        throw new NotImplementedException();
    }

    public void DrawIndirect<T>(IBuffer<T> indirectBuffer, int indirectOffset) where T : unmanaged
    {
        throw new NotImplementedException();
    }

    public void EndOcclusionQuery()
    {
        throw new NotImplementedException();
    }

    public void SetBindGroup(int groupIndex, IBindGroup bindGroup, ReadOnlySpan<uint> dynamicOffsets = default)
    {
        throw new NotImplementedException();
    }

    public void SetIndexBuffer(IBuffer<ushort> buffer, int offset = 0, int count = -1)
    {
        throw new NotImplementedException();
    }

    public void SetIndexBuffer(IBuffer<uint> buffer, int offset = 0, int count = -1)
    {
        throw new NotImplementedException();
    }

    public void SetPipeline(IRenderPipeline pipeline)
    {
        throw new NotImplementedException();
    }

    public void SetScissorRect(int x, int y, int width, int height)
    {
        throw new NotImplementedException();
    }

    public void SetVertexBuffer<T>(int slot, IBuffer<T> buffer, int offset = 0, int count = -1) where T : unmanaged
    {
        throw new NotImplementedException();
    }

    public void SetViewport(float x, float y, float width, float height, float minDepth = 0, float maxDepth = 1)
    {
        throw new NotImplementedException();
    }
}
