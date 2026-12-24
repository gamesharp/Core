using System.Runtime.InteropServices;
using TerraFX.Interop.DirectX;

namespace GameSharp.Rendering.DirectX12;

internal sealed class D3D12Texture(int width, int height, TextureFormat format, DXGI_FORMAT nativeFormat) : ITexture
{
    public ComSafeHandle<ID3D12Resource> Resource { get; }
    public SafeHandle RtvDescriptor { get; }

    public TextureFormat Format { get; } = format;
    public DXGI_FORMAT NativeFormat { get; } = nativeFormat;

    public int Width { get; } = width;
    long ITexture.Width => Width;

    public int Height { get; } = height;
    long ITexture.Height => Height;

    public string? Label
    {
        get;
        set
        {
            Resource.SetName(value);
            field = value;
        }
    }

    public void Dispose()
    {
        Resource.Dispose();
        RtvDescriptor.Dispose();
    }
}
