using GameSharp.Mathematics;

namespace GameSharp.Rendering;

public interface IComputePassEncoder : ICommandEncoder
{
    string? Label { get; set; }

    void DispatchWorkgroups(Int3 count);

    void DispatchWorkgroupsIndirect<T>(IBuffer<T> indirectBuffer, int startIndex) where T : unmanaged;

    void SetPipeline(IComputePipeline pipeline);

    void SetBindGroup(int groupIndex, IBindGroup bindGroup, ReadOnlySpan<uint> dynamicOffsets = default);

    void InsertDebugMarker(string markerLabel);

    void PushDebugGroup(string groupLabel);

    void PopDebugGroup();
}