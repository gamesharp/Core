using System.Runtime.CompilerServices;
using TerraFX.Interop.DirectX;
using static TerraFX.Interop.DirectX.DXGI_FORMAT;

namespace GameSharp.Rendering.DirectX12;

internal static class DXGIFormatExtensions
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DXGI_FORMAT ToDxgiFormat(this TextureFormat format)
    {
        ReadOnlySpan<DXGI_FORMAT> dxgiFormats =
        [
            DXGI_FORMAT_UNKNOWN,                // Undefined
            DXGI_FORMAT_R8_UNORM,               // R8Unorm
            DXGI_FORMAT_R8_SNORM,               // R8Snorm
            DXGI_FORMAT_R8_UINT,                // R8Uint
            DXGI_FORMAT_R8_SINT,                // R8Sint
            DXGI_FORMAT_R16_UINT,               // R16Uint
            DXGI_FORMAT_R16_SINT,               // R16Sint
            DXGI_FORMAT_R16_FLOAT,              // R16Float
            DXGI_FORMAT_R8G8_UNORM,             // Rg8Unorm
            DXGI_FORMAT_R8G8_SNORM,             // Rg8Snorm
            DXGI_FORMAT_R8G8_UINT,              // Rg8Uint
            DXGI_FORMAT_R8G8_SINT,              // Rg8Sint
            DXGI_FORMAT_R32_UINT,               // R32Uint
            DXGI_FORMAT_R32_SINT,               // R32Sint
            DXGI_FORMAT_R32_FLOAT,              // R32Float
            DXGI_FORMAT_R16G16_UINT,            // Rg16Uint
            DXGI_FORMAT_R16G16_SINT,            // Rg16Sint
            DXGI_FORMAT_R16G16_FLOAT,           // Rg16Float
            DXGI_FORMAT_R8G8B8A8_UNORM,         // Rgba8Unorm
            DXGI_FORMAT_R8G8B8A8_UNORM_SRGB,    // Rgba8UnormSrgb
            DXGI_FORMAT_R8G8B8A8_SNORM,         // Rgba8Snorm
            DXGI_FORMAT_R8G8B8A8_UINT,          // Rgba8Uint
            DXGI_FORMAT_R8G8B8A8_SINT,          // Rgba8Sint
            DXGI_FORMAT_B8G8R8A8_UNORM,         // Bgra8Unorm
            DXGI_FORMAT_B8G8R8A8_UNORM_SRGB,    // Bgra8UnormSrgb
            DXGI_FORMAT_R10G10B10A2_UINT,       // Rgb10a2Uint
            DXGI_FORMAT_R10G10B10A2_UNORM,      // Rgb10a2Unorm
            DXGI_FORMAT_R11G11B10_FLOAT,        // Rg11b10Ufloat
            DXGI_FORMAT_R32G32_UINT,            // Rg32Uint
            DXGI_FORMAT_R32G32_SINT,            // Rg32Sint
            DXGI_FORMAT_R32G32_FLOAT,           // Rg32Float
            DXGI_FORMAT_R16G16B16A16_UINT,      // Rgba16Uint
            DXGI_FORMAT_R16G16B16A16_SINT,      // Rgba16Sint
            DXGI_FORMAT_R16G16B16A16_FLOAT,     // Rgba16Float
            DXGI_FORMAT_R32G32B32A32_UINT,      // Rgba32Uint
            DXGI_FORMAT_R32G32B32A32_SINT,      // Rgba32Sint
            DXGI_FORMAT_R32G32B32A32_FLOAT,     // Rgba32Float
            DXGI_FORMAT_D16_UNORM,              // Depth16Unorm
            DXGI_FORMAT_D24_UNORM_S8_UINT,      // Depth24PlusStencil8
            DXGI_FORMAT_D32_FLOAT,              // Depth32Float
            DXGI_FORMAT_D32_FLOAT_S8X24_UINT,   // Depth32FloatStencil8
            DXGI_FORMAT_BC1_UNORM,              // Bc1RgbaUnorm
            DXGI_FORMAT_BC1_UNORM_SRGB,         // Bc1RgbaUnormSrgb
            DXGI_FORMAT_BC2_UNORM,              // Bc2RgbaUnorm
            DXGI_FORMAT_BC2_UNORM_SRGB,         // Bc2RgbaUnormSrgb
            DXGI_FORMAT_BC3_UNORM,              // Bc3RgbaUnorm
            DXGI_FORMAT_BC3_UNORM_SRGB,         // Bc3RgbaUnormSrgb
            DXGI_FORMAT_BC4_UNORM,              // Bc4RUnorm
            DXGI_FORMAT_BC4_SNORM,              // Bc4RSnorm
            DXGI_FORMAT_BC5_UNORM,              // Bc5RgUnorm
            DXGI_FORMAT_BC5_SNORM,              // Bc5RgSnorm
            DXGI_FORMAT_BC6H_UF16,              // Bc6hRgbUfloat
            DXGI_FORMAT_BC6H_SF16,              // Bc6hRgbFloat
            DXGI_FORMAT_BC7_UNORM,              // Bc7RgbaUnorm
            DXGI_FORMAT_BC7_UNORM_SRGB,         // Bc7RgbaUnormSrgb
        ];
        return dxgiFormats[(int)format];
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsDepthStencil(this TextureFormat format) => format is TextureFormat.Depth16Unorm
        or TextureFormat.Depth24PlusStencil8
        or TextureFormat.Depth32Float
        or TextureFormat.Depth32FloatStencil8;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DXGI_FORMAT ToTypelessDxgiFormat(this TextureFormat format) => format switch
    {
        TextureFormat.Depth16Unorm => DXGI_FORMAT_R16_TYPELESS,
        TextureFormat.Depth24PlusStencil8 => DXGI_FORMAT_R24G8_TYPELESS,
        TextureFormat.Depth32Float => DXGI_FORMAT_R32_TYPELESS,
        TextureFormat.Depth32FloatStencil8 => DXGI_FORMAT_R32G8X24_TYPELESS,
        _ => format.ToDxgiFormat()
    };

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static DXGI_FORMAT ToDepthSrvDxgiFormat(this TextureFormat format) => format switch
    {
        TextureFormat.Depth16Unorm => DXGI_FORMAT_R16_UNORM,
        TextureFormat.Depth24PlusStencil8 => DXGI_FORMAT_R24_UNORM_X8_TYPELESS,
        TextureFormat.Depth32Float => DXGI_FORMAT_R32_FLOAT,
        TextureFormat.Depth32FloatStencil8 => DXGI_FORMAT_R32_FLOAT_X8X24_TYPELESS,
        _ => format.ToDxgiFormat()
    };
}
