using Microsoft.Win32.SafeHandles;

namespace GameSharp.Interop;

internal sealed class HeapNodeSafeHandle : SafeHandleMinusOneIsInvalid
{
    private readonly Heap _heap;

    public HeapNodeSafeHandle(Heap heap, nint address) : base(ownsHandle: true)
    {
        _heap = heap;
        SetHandle(address);
    }

    protected override bool ReleaseHandle()
    {
        return _heap.Free((nuint)handle);
    }
}
