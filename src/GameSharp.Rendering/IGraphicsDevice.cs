using GameSharp.Mathematics;

namespace GameSharp.Rendering;

public interface IGraphicsDevice
{
    IBuffer<T> CreateBuffer<T>(int length,
        BufferUsage usage,
        string? label = null)
        where T : unmanaged;

    ITexture CreateTexture(in Int3 size,
        TextureFormat format,
        TextureUsage usage,
        int mipLevel,
        int sampleCount,
        ReadOnlySpan<TextureFormat> viewFormats,
        string? label = null);

    ISampler CreateSampler(in SamplerDescriptor descriptor, string? label = null);

    IBindGroupLayout CreateBindGroupLayout<TFactory>(scoped ref TFactory factory, string? label = null)
        where TFactory : struct, IBindGroupLayoutFactory, allows ref struct;

    IBindGroup CreateBindGroup<TFactory>(scoped ref TFactory factory, IBindGroupLayout layout, string? label = null)
        where TFactory : struct, IBindGroupFactory, allows ref struct;

    IComputePipeline CreateComputePipeline<TFactory>(scoped ref TFactory factory, string? label = null)
        where TFactory : struct, IComputePipelineFactory, allows ref struct;

    IRenderPipeline CreateRenderPipeline<TFactory>(scoped ref TFactory factory, string? label = null)
        where TFactory : struct, IRenderPipelineFactory, allows ref struct;

    void WriteBuffer<T>(IBuffer<T> destination, int destinationIndex, ReadOnlySpan<T> source)
        where T : unmanaged;

    void WriteTexture(TextureView destination,
        in Int3 copySize,
        ReadOnlySpan<byte> source,
        int sourceRowPitch,
        int sourceImagePitch);
}
