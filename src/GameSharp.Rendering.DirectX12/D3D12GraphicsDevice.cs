using GameSharp.Mathematics;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TerraFX.Interop.DirectX;
using TerraFX.Interop.Windows;
using static TerraFX.Interop.Windows.Windows;

namespace GameSharp.Rendering.DirectX12;

internal sealed class D3D12GraphicsDevice : IGraphicsDevice, IDisposable
{
    public D3D12GraphicsCommandList4Pool<ID3D12Device10> CommandListPool { get; }
    public ComSafeHandle<ID3D12Device10> Handle { get; }
    public D3D12Heap RtvDescriptorHeap { get; }
    public D3D12Heap DsvDescriptorHeap { get; }

    [SkipLocalsInit]
    public unsafe D3D12GraphicsDevice()
    {
        ID3D12Device10* devicePtr;
        HRESULT hr = DirectX.D3D12CreateDevice(pAdapter: null,
            D3D_FEATURE_LEVEL.D3D_FEATURE_LEVEL_12_0,
            __uuidof<ID3D12Device10>(),
            (void**)&devicePtr);
        Marshal.ThrowExceptionForHR(hr);       
        try
        {
            RtvDescriptorHeap = new D3D12Heap((ID3D12Device*)devicePtr,
                D3D12_DESCRIPTOR_HEAP_TYPE.D3D12_DESCRIPTOR_HEAP_TYPE_RTV,
                capacity: 256);
            DsvDescriptorHeap = new D3D12Heap((ID3D12Device*)devicePtr,
                D3D12_DESCRIPTOR_HEAP_TYPE.D3D12_DESCRIPTOR_HEAP_TYPE_DSV,
                capacity: 64);
        }
        catch
        {
            RtvDescriptorHeap?.Dispose();
            DsvDescriptorHeap?.Dispose();
            devicePtr->Release();
            throw;
        }

        Handle = ComSafeHandle<ID3D12Device10>.WithPtr(devicePtr);
        CommandListPool = new D3D12GraphicsCommandList4Pool<ID3D12Device10>(Handle);
    }

    public IBindGroup CreateBindGroup<TFactory>(scoped ref TFactory factory, IBindGroupLayout layout, string? label = null) where TFactory : struct, IBindGroupFactory, allows ref struct
    {
        throw new NotImplementedException();
    }

    public IBindGroupLayout CreateBindGroupLayout<TFactory>(scoped ref TFactory factory, string? label = null) where TFactory : struct, IBindGroupLayoutFactory, allows ref struct
    {
        throw new NotImplementedException();
    }

    public unsafe IBuffer<T> CreateBuffer<T>(int length, BufferUsage usage, string? label = null) where T : unmanaged
    {
        ulong byteSize = (ulong)length * (ulong)sizeof(T);
        if ((usage & BufferUsage.Uniform) != 0)
        {
            byteSize = (byteSize + 255UL) & ~255UL;
        }

        D3D12_HEAP_TYPE heapType;
        D3D12_RESOURCE_STATES initialState;
        if ((usage & BufferUsage.MapWrite) != 0)
        {
            heapType = D3D12_HEAP_TYPE.D3D12_HEAP_TYPE_UPLOAD;
            initialState = D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_GENERIC_READ;
        }
        else if ((usage & BufferUsage.MapRead) != 0)
        {
            heapType = D3D12_HEAP_TYPE.D3D12_HEAP_TYPE_READBACK;
            initialState = D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_COPY_DEST;
        }
        else
        {
            heapType = D3D12_HEAP_TYPE.D3D12_HEAP_TYPE_DEFAULT;
            initialState = D3D12_RESOURCE_STATES.D3D12_RESOURCE_STATE_COMMON;
        }

        D3D12_RESOURCE_FLAGS resourceFlags = (usage & BufferUsage.Storage) != 0
            ? D3D12_RESOURCE_FLAGS.D3D12_RESOURCE_FLAG_ALLOW_UNORDERED_ACCESS
            : D3D12_RESOURCE_FLAGS.D3D12_RESOURCE_FLAG_NONE;
        D3D12_HEAP_PROPERTIES heapProps = new(heapType);
        D3D12_RESOURCE_DESC resourceDesc = D3D12_RESOURCE_DESC.Buffer(byteSize, resourceFlags);
        D3D12Buffer<T> buffer = new(length);    
        try
        {
            Handle.CreateCommittedResource(&heapProps,
                D3D12_HEAP_FLAGS.D3D12_HEAP_FLAG_NONE,
                &resourceDesc,
                initialState,
                optimizedClearValue: null,
                buffer);
            buffer.SetName(label);
            return buffer;
        }
        catch
        {
            buffer.Dispose();
            throw;
        }
    }

    public IComputePipeline CreateComputePipeline<TFactory>(scoped ref TFactory factory, string? label = null) where TFactory : struct, IComputePipelineFactory, allows ref struct
    {
        throw new NotImplementedException();
    }

    public IRenderPipeline CreateRenderPipeline<TFactory>(scoped ref TFactory factory, string? label = null) where TFactory : struct, IRenderPipelineFactory, allows ref struct
    {
        throw new NotImplementedException();
    }

    public ISampler CreateSampler(in SamplerDescriptor descriptor, string? label = null)
    {
        throw new NotImplementedException();
    }

    public unsafe ITexture CreateTexture(in Int3 size, 
        TextureFormat format, 
        TextureUsage usage, 
        int mipLevel, 
        int sampleCount, 
        ReadOnlySpan<TextureFormat> viewFormats, 
        string? label = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqualAny(size, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(size.Z, ushort.MaxValue);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)mipLevel, ushort.MaxValue);
        ArgumentOutOfRangeException.ThrowIfEqual(mipLevel, 0);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleCount);
        DXGI_FORMAT nativeFormat = format.ToDxgiFormat();
        bool isDepth = format.IsDepthStencil();
        D3D12_RESOURCE_FLAGS flags = D3D12_RESOURCE_FLAGS.D3D12_RESOURCE_FLAG_NONE;
        D3D12_BARRIER_LAYOUT initialLayout;
        D3D12_CLEAR_VALUE clearValue;
        D3D12_CLEAR_VALUE* pClearValue = null;
        if ((usage & TextureUsage.RenderAttachment) != 0)
        {
            if (isDepth)
            {
                flags |= D3D12_RESOURCE_FLAGS.D3D12_RESOURCE_FLAG_ALLOW_DEPTH_STENCIL;
                initialLayout = D3D12_BARRIER_LAYOUT.D3D12_BARRIER_LAYOUT_DEPTH_STENCIL_WRITE;
                clearValue.Format = nativeFormat;
                clearValue.Anonymous.DepthStencil = new D3D12_DEPTH_STENCIL_VALUE { Depth = 1.0f, Stencil = 0 };

                if ((usage & TextureUsage.TextureBinding) == 0)
                {
                    flags |= D3D12_RESOURCE_FLAGS.D3D12_RESOURCE_FLAG_DENY_SHADER_RESOURCE;
                }
            }
            else
            {
                flags |= D3D12_RESOURCE_FLAGS.D3D12_RESOURCE_FLAG_ALLOW_RENDER_TARGET;
                initialLayout = D3D12_BARRIER_LAYOUT.D3D12_BARRIER_LAYOUT_RENDER_TARGET;
                clearValue.Format = nativeFormat;
            }

            pClearValue = &clearValue;
        }
        else if ((usage & TextureUsage.StorageBinding) != 0)
        {
            flags |= D3D12_RESOURCE_FLAGS.D3D12_RESOURCE_FLAG_ALLOW_UNORDERED_ACCESS;
            initialLayout = D3D12_BARRIER_LAYOUT.D3D12_BARRIER_LAYOUT_UNORDERED_ACCESS;
        }
        else
        {
            initialLayout = D3D12_BARRIER_LAYOUT.D3D12_BARRIER_LAYOUT_COMMON;
        }

        Span<DXGI_FORMAT> castableViewFormats = stackalloc DXGI_FORMAT[viewFormats.Length + 1];
        castableViewFormats[0] = isDepth && (usage & TextureUsage.TextureBinding) != 0
            ? format.ToDepthSrvDxgiFormat()
            : nativeFormat;
        if (!viewFormats.IsEmpty)
        {
            ref TextureFormat currFormat = ref MemoryMarshal.GetReference(viewFormats);
            foreach (ref DXGI_FORMAT currCastableFormat in castableViewFormats[1..])
            {
                currCastableFormat = currFormat.ToDxgiFormat();
                currFormat = ref Unsafe.Add(ref currFormat, 1);
            }
        }

        D3D12_RESOURCE_DESC1 desc = new()
        {
            Dimension = D3D12_RESOURCE_DIMENSION.D3D12_RESOURCE_DIMENSION_TEXTURE2D,
            Alignment = 0,
            Width = (ulong)size.X,
            Height = (uint)size.Y,
            DepthOrArraySize = (ushort)size.Z,
            MipLevels = (ushort)mipLevel,
            Format = nativeFormat,
            SampleDesc = new DXGI_SAMPLE_DESC((uint)sampleCount, 0),
            Layout = D3D12_TEXTURE_LAYOUT.D3D12_TEXTURE_LAYOUT_UNKNOWN,
            Flags = flags
        };

        D3D12_HEAP_PROPERTIES heapProps = new(D3D12_HEAP_TYPE.D3D12_HEAP_TYPE_DEFAULT);
        DXGI_FORMAT* pCastableFormats = (DXGI_FORMAT*)Unsafe.AsPointer(ref MemoryMarshal.GetReference(castableViewFormats));
        D3D12Texture texture = new(size.X, size.Y, format, nativeFormat);        
        try
        {
            Handle.CreateCommittedResource3(&heapProps,
                D3D12_HEAP_FLAGS.D3D12_HEAP_FLAG_NONE,
                &desc,
                initialLayout,
                pClearValue,
                pProtectedSession: null,
                (uint)castableViewFormats.Length,
                pCastableFormats,
                texture);
            texture.SetName(label);
            return texture;
        }
        catch
        {
            texture.Dispose();
            throw;
        }
    }

    [SkipLocalsInit]
    public unsafe void WriteBuffer<T>(IBuffer<T> destination, int destinationIndex, ReadOnlySpan<T> source) where T : unmanaged
    {
        ArgumentNullException.ThrowIfNull(destination);
        ThrowHelpers.ThrowIfIndexOutOfRange(destinationIndex, destination.Length);
        ThrowHelpers.ThrowIfDestinationTooSmall(source.Length, destination.Length - destinationIndex);
        Debug.Assert(destination is D3D12Buffer<T>, "Destination must be a DirectX 12 buffer.");
        D3D12Buffer<T> d3d12Buffer = Unsafe.As<D3D12Buffer<T>>(destination);
        ID3D12Resource* dstPtr = d3d12Buffer.AddRefAndGet<ID3D12Resource>(out bool hasRef);
        nuint byteOffset = (nuint)destinationIndex * (nuint)sizeof(T);
        nuint byteLength = (nuint)source.Length * (nuint)sizeof(T);
        void* mappedPtr;
        d3d12Buffer.ReleaseAndThrowIfFailed(dstPtr->Map(Subresource: 0, pReadRange: null, &mappedPtr), hasRef);
        fixed (void* sourcePtr = source)
        {
            Buffer.MemoryCopy(sourcePtr, (byte*)mappedPtr + byteOffset, byteLength, byteLength);
        }
        
        D3D12_RANGE writtenRange = new(byteOffset, byteOffset + byteLength);
        dstPtr->Unmap(0, &writtenRange);
        d3d12Buffer.Release(hasRef);
    }

    [SkipLocalsInit]
    public unsafe void WriteTexture(TextureView destination, in Int3 copySize, ReadOnlySpan<byte> source, int sourceRowPitch, int sourceImagePitch)
    {
        Debug.Assert(destination.Texture is D3D12Texture, "Destination must be a DirectX 12 texture.");
        D3D12Texture d3d12Texture = Unsafe.As<D3D12Texture>(destination.Texture);
        ID3D12Resource* dstPtr = d3d12Texture.AddRefAndGet<ID3D12Resource>(out bool hasRef);
        Int3 dstExtent = destination.Origin + copySize;
        D3D12_BOX dstBox = new(destination.Origin.X, destination.Origin.Y, destination.Origin.Z, dstExtent.X, dstExtent.Y, dstExtent.Z);
        HRESULT hr;
        fixed (byte* sourcePtr = source)
        {
            hr = dstPtr->WriteToSubresource((uint)destination.MipLevel, 
                &dstBox, 
                sourcePtr, 
                (uint)sourceRowPitch, 
                (uint)sourceImagePitch);
        }

        d3d12Texture.Release(hasRef);
        Marshal.ThrowExceptionForHR(hr);
    }

    public unsafe D3D12_CPU_DESCRIPTOR_HANDLE RentRenderTargetViewHandle(D3D12Texture texture, in D3D12_RENDER_TARGET_VIEW_DESC rtvDesc)
    {
        BlockingCollection<D3D12_CPU_DESCRIPTOR_HANDLE> availableDescriptors = _rtvDescHeap.AvailableDescriptors;
        D3D12_CPU_DESCRIPTOR_HANDLE cpuDescHandle = availableDescriptors.Take();
        try
        {
            fixed (D3D12_RENDER_TARGET_VIEW_DESC* pRtvDesc = &rtvDesc)
            {
                Handle.CreateRenderTargetView(texture, texture.NativeFormat, pRtvDesc, cpuDescHandle);
                return cpuDescHandle;
            }
        }
        catch
        {
            availableDescriptors.TryAdd(cpuDescHandle);
            throw;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ReturnRenderTargetViewHandle(D3D12_CPU_DESCRIPTOR_HANDLE cpuDescHandle)
    {
        _rtvDescHeap.AvailableDescriptors.TryAdd(cpuDescHandle);
    }

    public void Dispose()
    {
        Handle.Dispose();
        CommandListPool.Dispose();
        _rtvDescHeap.Dispose();
        _dsvDescHeap.Dispose();
    }

    [SkipLocalsInit]
    private static unsafe D3D12CpuDescriptorHeap InitHeap(ID3D12Device10* devicePtr, D3D12_DESCRIPTOR_HEAP_TYPE type, int capacity)
    {
        D3D12_DESCRIPTOR_HEAP_DESC desc = new()
        {
            Type = type,
            NumDescriptors = (uint)capacity,
            Flags = D3D12_DESCRIPTOR_HEAP_FLAGS.D3D12_DESCRIPTOR_HEAP_FLAG_NONE,
            NodeMask = 0
        };

        ID3D12DescriptorHeap* heapPtr;
        HRESULT hr = devicePtr->CreateDescriptorHeap(&desc, __uuidof<ID3D12DescriptorHeap>(), (void**)&heapPtr);
        Marshal.ThrowExceptionForHR(hr);
        uint incrementSize = devicePtr->GetDescriptorHandleIncrementSize(type);
        nuint startAddr = heapPtr->GetCPUDescriptorHandleForHeapStart().ptr;
        BlockingCollection<D3D12_CPU_DESCRIPTOR_HANDLE> availableDesc = [with(capacity)];
        for (; availableDesc.TryAdd(Unsafe.BitCast<nuint, D3D12_CPU_DESCRIPTOR_HANDLE>(startAddr)); startAddr += incrementSize) ;
        return new D3D12CpuDescriptorHeap
        {
            Handle = ComSafeHandle<ID3D12DescriptorHeap>.WithPtr(heapPtr),
            AvailableDescriptors = availableDesc
        };
    }
}
