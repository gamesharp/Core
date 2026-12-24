using GameSharp.Interop;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TerraFX.Interop.DirectX;
using static TerraFX.Interop.Windows.Windows;

namespace GameSharp.Rendering.DirectX12;

internal sealed unsafe class D3D12Heap : Heap
{
    private nint _heapPtr;
    protected override nuint Address { get; }
    protected override uint Capacity { get; }
    protected override uint Stride { get; }

    [SkipLocalsInit]
    public D3D12Heap(ID3D12Device* devicePtr, 
        D3D12_DESCRIPTOR_HEAP_TYPE type, 
        uint capacity, 
        D3D12_DESCRIPTOR_HEAP_FLAGS flags = D3D12_DESCRIPTOR_HEAP_FLAGS.D3D12_DESCRIPTOR_HEAP_FLAG_NONE)
    {
        D3D12_DESCRIPTOR_HEAP_DESC desc = new()
        {
            Type = type,
            NumDescriptors = capacity,
            Flags = flags,
            NodeMask = 0
        };

        fixed (nint* ptrToHeapPtr = &_heapPtr)
        {
            Marshal.ThrowExceptionForHR(devicePtr->CreateDescriptorHeap(&desc, __uuidof<ID3D12DescriptorHeap>(), (void**)ptrToHeapPtr));
        }
        
        try
        {
            Stride = devicePtr->GetDescriptorHandleIncrementSize(type);
            Address = ((ID3D12DescriptorHeap*)_heapPtr)->GetCPUDescriptorHandleForHeapStart().ptr;
            Capacity = capacity;
        }
        catch
        {
            ((ID3D12DescriptorHeap*)_heapPtr)->Release();
            throw;
        }
    }

    protected override void Dispose(bool disposing)
    {
        ID3D12DescriptorHeap* heapPtr = (ID3D12DescriptorHeap*)Interlocked.Exchange(ref _heapPtr, nint.Zero);
        if (heapPtr != null)
        {
            heapPtr->Release();
        }
    }
}
