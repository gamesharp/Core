namespace GameSharp.Rendering;

public interface IRenderPass
{
    string? Label { get; }

    ReadOnlySpan<RenderPassColorAttachment> ColorAttachments { get; }

    bool TryGetDepthStencilAttachment(out RenderPassDepthStencilAttachment attachment);

    void Prepare<T>(in TextureView surface, in FrameContext context, ref T encoder)
        where T : struct, IRenderPassEncoder, allows ref struct;
}
