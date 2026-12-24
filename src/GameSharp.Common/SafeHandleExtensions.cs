using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace GameSharp;

internal static class SafeHandleExtensions
{
    extension(SafeHandle safeHandle)
    {
        [StackTraceHidden, MethodImpl(MethodImplOptions.AggressiveInlining)]
        public unsafe TPointer* AddRefAndGet<TPointer>(out bool hasRef) where TPointer : unmanaged
        {
            return (TPointer*)AddRefAndGet(safeHandle, out hasRef);
        }

        [StackTraceHidden, MethodImpl(MethodImplOptions.AggressiveInlining)]
        public nint AddRefAndGet(out bool hasRef)
        {
            hasRef = false;
            safeHandle.DangerousAddRef(ref hasRef);
            return safeHandle.DangerousGetHandle();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Release(bool hasRef)
        {
            if (hasRef)
            {
                safeHandle.DangerousRelease();
            }
        }
    }

    extension<THandle>(THandle) where THandle : SafeHandle, new()
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static unsafe THandle WithPtr<TPointer>(TPointer* handle) where TPointer : unmanaged
        {
            THandle safeHandle = new();
            Marshal.InitHandle(safeHandle, (nint)handle);
            return safeHandle;
        }
    }
}
