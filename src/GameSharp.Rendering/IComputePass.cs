namespace GameSharp.Rendering;

public interface IComputePass
{
    string? Label { get; }

    bool TryGetTimestampWrites(out PassTimestampWrites timestampWrites);

    void Prepare<T>(in TextureView surface, in FrameContext context, ref T encoder)
        where T : struct, IComputePassEncoder, allows ref struct;
}