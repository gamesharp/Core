using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using TerraFX.Interop.DirectX;

namespace GameSharp.Rendering.DirectX12;

internal readonly struct D3D12CpuDescriptorHeap : IDisposable
{
    public required ComSafeHandle<ID3D12DescriptorHeap> Handle { get; init; }
    public required BlockingCollection<D3D12_CPU_DESCRIPTOR_HANDLE> AvailableDescriptors { get; init; }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose()
    {
        AvailableDescriptors.Dispose();
        Handle.Dispose();
    }
}
