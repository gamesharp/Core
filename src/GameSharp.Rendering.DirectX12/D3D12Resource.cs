using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TerraFX.Interop.DirectX;

namespace GameSharp.Rendering.DirectX12;

internal class D3D12Resource : ComSafeHandle<ID3D12Resource>, IResource
{
    public string? Label
    {
        get;
        [SkipLocalsInit]
        set
        {
            if (field == value)
            {
                return;
            }

            this.SetName(value);
            field = value;
        }
    }
}
