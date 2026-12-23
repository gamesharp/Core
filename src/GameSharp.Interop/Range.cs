using System.Runtime.InteropServices;

namespace GameSharp.Interop;

[StructLayout(LayoutKind.Sequential)]
internal struct Range<T>(T start, T end)
{
    public T Start = start;
    public T End = end;
}
