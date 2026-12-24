using GameSharp.Mathematics;

namespace GameSharp.Rendering;

public interface ISurface
{
    Int2 Size { get; set; }

    IGraphicsDevice Device { get; }

    ValueTask ExecuteAsync<TCompute, TRender>(ref TCompute computePass, ref TRender renderPass, CancellationToken cancellationToken) 
        where TCompute : struct, IComputePass, allows ref struct
        where TRender : struct, IRenderPass, allows ref struct;
}
