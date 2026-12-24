namespace GameSharp.Rendering;

public interface ICommandList
{
    void Render<T>(ref T renderPass) where T : struct, IRenderPass, allows ref struct;

    void Compute<T>(ref T computePass) where T : struct, IComputePass, allows ref struct;
}
