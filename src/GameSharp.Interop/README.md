<h1 align="center">
	GameSharp.Interop<br/>
	<a href="https://www.nuget.org/packages/GameSharp.Interop"><img alt="NuGet Downloads" src="https://img.shields.io/nuget/dt/GameSharp.Interop"></a>
	<a href="https://www.nuget.org/packages/GameSharp.Interop"><img alt="NuGet Version" src="https://img.shields.io/nuget/v/GameSharp.Interop"></a>
	<a href="https://ko-fi.com/O5T4273KRI"><img alt="Buy Me a Coffee at ko-fi.com" src="https://img.shields.io/badge/ko--fi-buy_me_a_coffee-FF6433?logo=kofi"></a>
</h1>

A high-performance, thread-safe sub-allocator for contiguous, fixed-stride native or unmanaged memory regions in .NET 10. Designed for game engines, graphics backends (such as DirectX 12 descriptor or GPU heaps), and low-level interop scenarios where deterministic lifetime tracking and minimal contention matter.

## Features

- **Backing-Agnostic `Heap` Base Class**: Subclass `Heap` to manage any contiguous memory region (e.g., `NativeMemory`, GPU heaps, or custom unmanaged buffers) by supplying `Address`, `Stride`, `Capacity`, and `Dispose(bool)`.
- **`SafeHandle`-Based Lifetime Management**: `Alloc(int count)` returns a `SafeHandle` that frees its allocation back to the heap when disposed or finalized.
- **Deferred, Thread-Safe Disposal**: Calling `Dispose()` rejects new allocations with `ObjectDisposedException` and defers invoking `Dispose(bool)` until all outstanding handles have been released.
- **Fine-Grained Atomic Page Tracking**: Manages allocations in linked pages of up to 64 nodes (32 pairs), using atomic 64-bit state masks (`AllocMask` / `ClaimedMask`) for concurrent allocation and freeing, with synchronized fallback for page initialization, growth, retirement, and fallback lookups.
- **Automatic Page Retirement**: Empty non-head pages are reference-counted and unlinked once all in-flight operations complete.
- **SIMD-Accelerated Lookup**: Uses `AVX2`, `SSE2`, or ARM64 `AdvSimd` intrinsics (with scalar fallback) to scan page nodes for free slots and matching offsets, plus `BMI2` bit manipulation on x64 when available.
- **Critical Finalization**: Inherits from `CriticalFinalizerObject` to support reliable cleanup during finalization.

## Quick Start

Install [the NuGet package](https://www.nuget.org/packages/GameSharp.Interop):

```bash
dotnet add package GameSharp.Interop
```

### Implementing a Custom Heap

Subclass `Heap` and back it with any contiguous, fixed-stride memory region:

```csharp
using System.Runtime.InteropServices;
using GameSharp.Interop;

public sealed unsafe class NativeHeap : Heap
{
	private nuint _address;

	protected override nuint Address => _address;
	protected override uint Stride { get; }
	protected override uint Capacity { get; }

	public NativeHeap(uint capacity, uint stride)
	{
		_address = (nuint)NativeMemory.Alloc(capacity, stride);
		Capacity = capacity;
		Stride = stride;
	}

	protected override void Dispose(bool disposing)
	{
		nuint address = Interlocked.Exchange(ref _address, nuint.Zero);
		if (address != nuint.Zero)
		{
			NativeMemory.Free((void*)address);
		}
	}
}
```

### Allocating and Using Memory

```csharp
using System.Runtime.InteropServices;

using var heap = new NativeHeap(capacity: 1024, stride: 32);

// Allocate a contiguous block of 4 elements (4 * 32 = 128 bytes)
using SafeHandle handle = heap.Alloc(count: 4);

bool addedRef = false;
try
{
	handle.DangerousAddRef(ref addedRef);
	nint address = handle.DangerousGetHandle();
	// Use 'address' safely while holding the ref...
}
finally
{
	if (addedRef)
	{
		handle.DangerousRelease();
	}
}
```

> [!NOTE]
> Calling `heap.Dispose()` marks the heap as closing immediately—subsequent calls to `Alloc` throw `ObjectDisposedException`—but `Dispose(bool)` is only invoked once the last outstanding `SafeHandle` is released.

## API Summary

`GameSharp.Interop` exposes the abstract `Heap` base class (`GameSharp.Interop.Heap : CriticalFinalizerObject, IDisposable`):

| Member | Description |
| --- | --- |
| `protected abstract nuint Address` | Base address of the contiguous backing memory region. |
| `protected abstract uint Stride` | Byte distance between consecutive elements. |
| `protected abstract uint Capacity` | Maximum number of elements the heap can hold. |
| `public SafeHandle Alloc(int count)` | Reserves `count` contiguous elements (`1`–`65,535`) and returns a `SafeHandle` to the allocated address. |
| `public void Dispose()` | Requests heap disposal and releases the backing region immediately if empty, or once all active handles are freed. |
| `protected abstract void Dispose(bool disposing)` | Releases managed (`disposing == true`) and unmanaged backing resources once all allocations are freed. |

### Exceptions from `Alloc(int count)`

| Exception | Condition |
| --- | --- |
| `ArgumentOutOfRangeException` | `count` is `0`, negative, or greater than `65,535` (`ushort.MaxValue`). |
| `ObjectDisposedException` | `Dispose()` has already been called on the heap. |
| `OutOfMemoryException` | The heap does not have enough remaining capacity or contiguous space to satisfy the request. |

## License

This project is licensed under the **PolyForm Perimeter License 1.0.0**.

> **Summary:** You are free to use, modify, and distribute this software, provided you do not use it to build a product that competes with the software itself.

Please see the [LICENSE.md](https://github.com/gamesharp/Core/blob/master/LICENSE.md) file for the full legal text.
