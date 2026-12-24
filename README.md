<h1 align="center">
    GameSharp<br/>
    <a href="https://dotnet.microsoft.com/"><img alt=".NET" src="https://img.shields.io/badge/.NET-10_%7C_11-512BD4?logo=dotnet&logoColor=white"></a>
    <a href="https://github.com/gamesharp/Core/blob/master/LICENSE.md"><img alt="License: PolyForm Perimeter 1.0.0" src="https://img.shields.io/badge/License-PolyForm_Perimeter_1.0.0-blue"></a>
    <a href="https://github.com/gamesharp/Core/commits"><img alt="GitHub Last Commit" src="https://img.shields.io/github/last-commit/gamesharp/Core"></a>
    <a href="https://github.com/gamesharp/Core/stargazers"><img alt="GitHub Stars" src="https://img.shields.io/github/stars/gamesharp/Core"></a>
    <a href="https://ko-fi.com/O5T4273KRI"><img alt="Buy Me a Coffee at ko-fi.com" src="https://img.shields.io/badge/ko--fi-buy_me_a_coffee-FF6433?logo=kofi"></a>
</h1>

A modular, high-performance, Native AOT-friendly game engine built for modern .NET. GameSharp is structured as a collection of focused libraries designed to be used largely independently of each other—covering collections, mathematics, PRNG, unmanaged memory allocation, rendering, and core engine systems.

## Roadmap

- [x] Core foundation libraries (`GameSharp.Collections`, `GameSharp.Interop`, `GameSharp.Random`, and `GameSharp.Mathematics` alpha)
- [ ] Agnostic rendering API (`GameSharp.Rendering`) with backends:
  1. DirectX _(in progress)_
  2. Vulkan
  3. Metal
- [ ] Entity Component System (ECS)
- [ ] Serialization
- [ ] Audio
- [ ] Physics _(external library — TBD)_
- [ ] UI
- [ ] Editor _(first application to be built with the engine itself)_

## Source Projects

| Project                                                            | Target / Type                 | Description                                                                                                                                                     |
| ------------------------------------------------------------------ | ----------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| [GameSharp](src/GameSharp)                                         | `net10.0`                     | Core runtime primitives including asynchronous lifecycle, workers, task scheduler/synchronization context, and object/`CancellationTokenSource` pooling.        |
| [GameSharp.Collections](src/GameSharp.Collections/README.md)       | `net10.0` (NuGet)             | Native AOT-compatible, SIMD-accelerated collection library featuring cache-aware type lookups (`TypeLookup`, `ConcurrentTypeLookup`, `ImmutableTypeLookup`).    |
| [GameSharp.Common](src/GameSharp.Common)                           | Shared (`.shproj`)            | Shared helper utilities (`SafeHandleExtensions`, `ThrowHelpers`).                                                                                               |
| [GameSharp.DirectX](src/GameSharp.DirectX)                         | Shared (`.shproj`)            | Shared DirectX interop helpers (`ComSafeHandle`).                                                                                                               |
| [GameSharp.Engine](src/GameSharp.Engine)                           | `net10.0`                     | Game engine layer with entity, hierarchy, and component services, scene management, update dispatching, serialization, rendering hooks, and windowing services. |
| [GameSharp.Interop](src/GameSharp.Interop/README.md)               | `net10.0` (NuGet)             | Thread-safe, SIMD-accelerated sub-allocator for contiguous, fixed-stride native or unmanaged memory with `SafeHandle`-based lifetime management.                |
| [GameSharp.Mathematics](src/GameSharp.Mathematics/README.md)       | `net10.0` (NuGet)             | High-performance, SIMD-accelerated mathematics library for game development and real-time graphics.                                                             |
| [GameSharp.Random](src/GameSharp.Random/README.md)                 | `net11.0` (NuGet)             | High-performance, thread-safe PRNG library with deterministic seeds, vector/quaternion sampling, Gaussian and biased distributions, and collection helpers.     |
| [GameSharp.Rendering](src/GameSharp.Rendering)                     | `net10.0`                     | Graphics-API-agnostic rendering abstractions for devices, buffers, textures, pipelines, bind groups, command encoders, render/compute passes, and surfaces.     |
| [GameSharp.Rendering.DirectX12](src/GameSharp.Rendering.DirectX12) | `net10.0-windows10.0.17763.0` | DirectX 12 backend implementation of `GameSharp.Rendering` built on `TerraFX.Interop.Windows`.                                                                  |

## Benchmarks

| Project                                                                         | Target    | Description                                                         |
| ------------------------------------------------------------------------------- | --------- | ------------------------------------------------------------------- |
| [GameSharp.Collections.Benchmarks](benchmarks/GameSharp.Collections.Benchmarks) | `net10.0` | BenchmarkDotNet performance benchmarks for `GameSharp.Collections`. |

## Tests

| Project                                                          | Target    | Description                                                 |
| ---------------------------------------------------------------- | --------- | ----------------------------------------------------------- |
| [GameSharp.Collections.Tests](tests/GameSharp.Collections.Tests) | `net10.0` | xUnit tests for `GameSharp.Collections`.                    |
| [GameSharp.Interop.Tests](tests/GameSharp.Interop.Tests)         | `net11.0` | xUnit tests for `GameSharp.Interop` and `GameSharp.Random`. |

## Getting Started

### Prerequisites

- .NET 10 SDK (and .NET 11 SDK for `GameSharp.Random` and `GameSharp.Interop.Tests`; remaining .NET 10 projects will be upgraded to .NET 11 in due course)
- Windows 10 SDK (`10.0.17763.0` or later) for `GameSharp.Rendering.DirectX12`

### Build & Test

```bash
dotnet build GameSharp.slnx
dotnet test GameSharp.slnx
```

## License

This project is licensed under the **PolyForm Perimeter License 1.0.0**.

> **Summary:** You are free to use, modify, and distribute this software, provided you do not use it to build a product that competes with the software itself.

Please see the [LICENSE.md](https://github.com/gamesharp/Core/blob/master/LICENSE.md) file for the full legal text.
