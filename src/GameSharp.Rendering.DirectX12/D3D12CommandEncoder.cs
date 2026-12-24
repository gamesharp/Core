using GameSharp.Mathematics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TerraFX.Interop.DirectX;
using static TerraFX.Interop.Windows.Windows;

namespace GameSharp.Rendering.DirectX12;

internal unsafe ref struct D3D12CommandEncoder : ICommandEncoder
{
    internal ID3D12GraphicsCommandList4* handle;

    public string? Label
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }

            fixed (char* valuePtr = value)
            {
                Marshal.ThrowExceptionForHR(handle->SetName(valuePtr));
            }

            field = value;
        }
    }

    public readonly void Clear<T>(IBuffer<T> buffer, int startIndex, int count) where T : unmanaged
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ThrowHelpers.ThrowIfIndexOutOfRange(startIndex, buffer.Length);
        ThrowHelpers.ThrowIfDestinationTooSmall(count, buffer.Length - startIndex);
        ID3D12Resource* bufPtr = buffer.Handle.AddRefAndGet<ID3D12Resource>(out bool hasRef);
        try
        {
            void* mappedData = null;
            D3D12_RANGE readRange = new(0, 0);
            Marshal.ThrowExceptionForHR(bufPtr->Map(0, &readRange, &mappedData));
            NativeMemory.Clear((byte*)mappedData + (nuint)startIndex * (nuint)sizeof(T), (nuint)count * (nuint)sizeof(T));
            D3D12_RANGE writtenRange = new((nuint)startIndex * (nuint)sizeof(T), (nuint)(startIndex + count) * (nuint)sizeof(T));
            bufPtr->Unmap(0, &writtenRange);
        }
        finally
        {
            buffer.Handle.Release(hasRef);
        }
    }

    public void CopyBufferToBuffer<T>(IBuffer<T> source, 
        IBuffer<T> destination, 
        int sourceIndex, 
        int destinationIndex, 
        int count) 
        where T : unmanaged
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);

        int srcLength = source.Length;
        int dstLength = destination.Length;
        ThrowHelpers.ThrowIfIndexOutOfRange(sourceIndex, srcLength);
        ThrowHelpers.ThrowIfIndexOutOfRange(destinationIndex, dstLength);
        ThrowHelpers.ThrowIfDestinationTooSmall(count, dstLength - destinationIndex);

        bool srcSuccess = false;
        source.Handle.DangerousAddRef(ref srcSuccess);
        ID3D12Resource* srcPtr = (ID3D12Resource*)source.Handle.DangerousGetHandle();

        try
        {
            bool dstSuccess = false;
            destination.Handle.DangerousAddRef(ref dstSuccess);
            ID3D12Resource* dstPtr = (ID3D12Resource*)destination.Handle.DangerousGetHandle();

            ulong size = (ulong)sizeof(T);
            handle->CopyBufferRegion(dstPtr, (ulong)destinationIndex * size, srcPtr, (ulong)sourceIndex * size, (ulong)count * size);
            if (dstSuccess)
            {
                destination.Handle.DangerousRelease();
            }
        }
        finally
        {
            if (srcSuccess)
            {
                source.Handle.DangerousRelease();
            }
        }
    }

    public void CopyTextureToBuffer<T>(in TextureView source, IBuffer<T> destination, in Int3 count) where T : unmanaged
    {
        ID3D12Resource* srcPtr = source.Texture.Handle.AddRefAndGet<ID3D12Resource>(out bool srcRef);
        ID3D12Resource* dstPtr = destination.Handle.AddRefAndGet<ID3D12Resource>(out bool dstRef);
        try
        {
            D3D12_PLACED_SUBRESOURCE_FOOTPRINT footprint = GetFootprints(dstPtr, mipLevel: 0u);
            D3D12_TEXTURE_COPY_LOCATION srcLoc = new(srcPtr, (uint)source.MipLevel);
            D3D12_TEXTURE_COPY_LOCATION dstLoc = new(dstPtr, in footprint);
            Int3 extents = source.Origin + count;
            D3D12_BOX srcBox = new(source.Origin.X, source.Origin.Y, source.Origin.Z, extents.X, extents.Y, extents.Z);
            handle->CopyTextureRegion(&dstLoc, DstX: 0, DstY: 0, DstZ: 0, &srcLoc, &srcBox);
        }
        finally
        {
            destination.Handle.Release(dstRef);
            source.Texture.Handle.Release(srcRef);
        }
    }

    public void CopyTextureToTexture(in TextureView source, in TextureView destination, in Int3 count)
    {
        ID3D12Resource* srcPtr = source.Texture.Handle.AddRefAndGet<ID3D12Resource>(out bool srcRef);
        ID3D12Resource* dstPtr = destination.Texture.Handle.AddRefAndGet<ID3D12Resource>(out bool dstRef);
        try
        {
            D3D12_TEXTURE_COPY_LOCATION srcLoc = new(srcPtr, (uint)source.MipLevel);
            D3D12_TEXTURE_COPY_LOCATION dstLoc = new(dstPtr, (uint)destination.MipLevel);
            Int3 extent = source.Origin + count;
            D3D12_BOX srcBox = new(source.Origin.X, source.Origin.Y, source.Origin.Z, extent.X, extent.Y, extent.Z);
            handle->CopyTextureRegion(&dstLoc, (uint)destination.Origin.X, (uint)destination.Origin.Y, (uint)destination.Origin.Z, &srcLoc, &srcBox);
        }
        finally
        {
            destination.Texture.Handle.Release(dstRef);
            source.Texture.Handle.Release(srcRef);
        }
    }

    public void CopyBufferToTexture<T>(IBuffer<T> source, in TextureView destination, in Int3 count) where T : unmanaged
    {
        ID3D12Resource* srcPtr = source.Handle.AddRefAndGet<ID3D12Resource>(out bool srcRef);
        ID3D12Resource* dstPtr = destination.Texture.Handle.AddRefAndGet<ID3D12Resource>(out bool dstRef);
        try
        {
            D3D12_PLACED_SUBRESOURCE_FOOTPRINT footprint = GetFootprints(dstPtr, (uint)destination.MipLevel);
            D3D12_TEXTURE_COPY_LOCATION srcLoc = new(srcPtr, in footprint);
            D3D12_TEXTURE_COPY_LOCATION dstLoc = new(dstPtr, (uint)destination.MipLevel);
            D3D12_BOX srcBox = new(0, 0, 0, count.X, count.Y, count.Z);
            handle->CopyTextureRegion(&dstLoc, (uint)destination.Origin.X, (uint)destination.Origin.Y, (uint)destination.Origin.Z, &srcLoc, &srcBox);
        }
        finally
        {
            destination.Texture.Handle.Release(dstRef);
            source.Handle.Release(srcRef);
        }
    }

    [SkipLocalsInit]
    private static D3D12_PLACED_SUBRESOURCE_FOOTPRINT GetFootprints(ID3D12Resource* resource, uint mipLevel)
    {
        D3D12_RESOURCE_DESC desc = resource->GetDesc();
        D3D12_PLACED_SUBRESOURCE_FOOTPRINT footprint;
        ID3D12Device* device;
        resource->GetDevice(__uuidof<ID3D12Device>(), (void**)&device);
        device->GetCopyableFootprints(&desc, mipLevel, 1, 0, &footprint, pNumRows: null, pRowSizeInBytes: null, pTotalBytes: null);
        device->Release();
        return footprint;
    }
}
