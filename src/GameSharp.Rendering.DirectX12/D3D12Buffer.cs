namespace GameSharp.Rendering.DirectX12;

internal sealed class D3D12Buffer<TItem>(int length) : D3D12Resource, IBuffer<TItem> where TItem : unmanaged
{
    public int Length { get; } = length;
}
