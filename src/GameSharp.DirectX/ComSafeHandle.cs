using Microsoft.Win32.SafeHandles;
using TerraFX.Interop.Windows;

namespace GameSharp;

public class ComSafeHandle<T>() : SafeHandleZeroOrMinusOneIsInvalid(ownsHandle: true) 
    where T : unmanaged, IUnknown.Interface
{
    protected unsafe override bool ReleaseHandle()
    {
        ((T*)handle)->Release();
        return true;
    }
}
