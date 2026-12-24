using TerraFX.Interop.DirectX;

namespace GameSharp.Rendering.DirectX12;

internal sealed class D3D12ComputePipeline : ComSafeHandle<ID3D12PipelineState>, IComputePipeline;