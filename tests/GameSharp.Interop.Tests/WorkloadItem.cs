using System.Runtime.InteropServices;

namespace GameSharp.Interop.Tests;

internal readonly record struct WorkloadItem(SafeHandle Handle, uint AllocID, nuint ByteLength);
