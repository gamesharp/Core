namespace GameSharp.Rendering;

public enum TextureFormat : byte
{
    Undefined,

    // 8-bit single-channel
    R8Unorm,
    R8Snorm,
    R8Uint,
    R8Sint,

    // 16-bit single-channel & 8-bit dual-channel
    R16Uint,
    R16Sint,
    R16Float,
    Rg8Unorm,
    Rg8Snorm,
    Rg8Uint,
    Rg8Sint,

    // 32-bit single-channel, 16-bit dual-channel, & 8-bit RGBA
    R32Uint,
    R32Sint,
    R32Float,
    Rg16Uint,
    Rg16Sint,
    Rg16Float,
    Rgba8Unorm,
    Rgba8UnormSrgb,
    Rgba8Snorm,
    Rgba8Uint,
    Rgba8Sint,
    Bgra8Unorm,
    Bgra8UnormSrgb,

    // Packed 32-bit formats (HDR UI / Normal / Color)
    Rgb10a2Uint,
    Rgb10a2Unorm,
    Rg11b10Ufloat,

    // 64-bit (HDR Render Targets & 16-bit RGBA)
    Rg32Uint,
    Rg32Sint,
    Rg32Float,
    Rgba16Uint,
    Rgba16Sint,
    Rgba16Float,

    // 128-bit (Compute / High-precision buffers)
    Rgba32Uint,
    Rgba32Sint,
    Rgba32Float,

    // Depth / Stencil formats
    Depth16Unorm,
    Depth24PlusStencil8,   // Maps to DXGI_FORMAT_D24_UNORM_S8_UINT / VK_FORMAT_D24_UNORM_S8_UINT
    Depth32Float,
    Depth32FloatStencil8,  // Maps to DXGI_FORMAT_D32_FLOAT_S8X24_UINT / VK_FORMAT_D32_SFLOAT_S8_UINT

    // BC (Block Compression / DDS) formats — supported natively on Windows/Linux/macOS Desktop GPUs
    Bc1RgbaUnorm,
    Bc1RgbaUnormSrgb,
    Bc2RgbaUnorm,
    Bc2RgbaUnormSrgb,
    Bc3RgbaUnorm,
    Bc3RgbaUnormSrgb,
    Bc4RUnorm,
    Bc4RSnorm,
    Bc5RgUnorm,
    Bc5RgSnorm,
    Bc6hRgbUfloat,
    Bc6hRgbFloat,
    Bc7RgbaUnorm,
    Bc7RgbaUnormSrgb
}
