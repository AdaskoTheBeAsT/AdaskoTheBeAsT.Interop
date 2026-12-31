# AdaskoTheBeAsT.Interop.Unmanaged.Generators — Source Generator & Native ABI Guide

> Compile-time, instance-bound native API bindings across **`.NET 11`**, **`.NET 10`**, and **`.NET Framework 4.7.2–4.8.1`** — with strict raw-ABI diagnostics (`ATI0001`–`ATI0019`) and zero runtime analyzer deployment.

`AdaskoTheBeAsT.Interop.Unmanaged.Generators` is a standalone, development-only Roslyn incremental source generator (`analyzers/dotnet/cs/`) that implements `[NativeApi]` / `[NativeExport]` bindings over an `UnmanagedLibrary` instance.

- **Modern .NET (`net10.0`, `net11.0`):** emits cached `delegate* unmanaged[Cdecl|Stdcall]` fields resolved once in the constructor — direct unmanaged dispatch, zero delegate allocations, NativeAOT and trimming safe.
- **`.NET Framework` (`net472`, `net48`, `net481`):** emits cached concrete `[UnmanagedFunctionPointer]` delegates bound via `Marshal.GetDelegateForFunctionPointer<TDelegate>` from the **exact same C# declaration**.
- **Strict by design:** rejects silent runtime marshaling pitfalls (`bool`, `char`, `LayoutKind.Auto`, `[MarshalAs]`, bare `string`, arrays, `SafeHandle`) at compile time so ABI mismatches fail during `dotnet build` instead of corrupting memory in production.

This guide captures the **real-world type mapping and architecture lessons learned** from migrating production **C/C++** (including [`WkHtmlToX`](https://github.com/AdaskoTheBeAsT/WkHtmlToX)), **Delphi / Object Pascal**, **Visual Basic 6 (VB6) / PowerBASIC / COM Automation**, **Fortran**, and **Rust C-ABI** (including [`AdaskoTheBeAsT.YaraX`](https://github.com/AdaskoTheBeAsT/AdaskoTheBeAsT.YaraX)) native libraries to `[NativeApi]`.

---

## Find your way

- [1. Setup and core `[NativeApi]` / `[NativeExport]` rules](#1-setup-and-core-nativeapi--nativeexport-rules)
- [2. Supported raw ABI type matrix](#2-supported-raw-abi-type-matrix)
- [3. Universal migration patterns](#3-universal-migration-patterns)
- [4. Lessons learned by native library technology](#4-lessons-learned-by-native-library-technology)
  - [4.1 C and C++ (MSVC, GCC, Clang, MinGW, Qt/WebKit)](#41-c-and-c-msvc-gcc-clang-mingw-qtwebkit)
  - [4.2 Delphi / Object Pascal / Borland Pascal](#42-delphi--object-pascal--borland-pascal)
  - [4.3 Visual Basic 6 (VB6) / PowerBASIC / COM Automation](#43-visual-basic-6-vb6--powerbasic--com-automation)
  - [4.4 Fortran (Compaq Visual Fortran, Intel Fortran, gfortran)](#44-fortran-compaq-visual-fortran-intel-fortran-gfortran)
  - [4.5 Rust C-ABI (`extern "C"`)](#45-rust-c-abi-extern-c)
- [5. Migration checklist: `[DllImport]` / delegates to `[NativeApi]`](#5-migration-checklist-dllimport--delegates-to-nativeapi)
- [6. Compile-time diagnostic cheat sheet (`ATI0001`–`ATI0019`)](#6-compile-time-diagnostic-cheat-sheet-ati0001ati0019)

---

## 1. Setup and core `[NativeApi]` / `[NativeExport]` rules

### Install and enable unsafe blocks

```shell
dotnet add package AdaskoTheBeAsT.Interop.Unmanaged
dotnet add package AdaskoTheBeAsT.Interop.Unmanaged.Generators
```

Enable unsafe blocks in the project that declares `[NativeApi]` classes (`ATI0019` fires otherwise because modern .NET bindings emit `delegate* unmanaged[...]` fields):

```xml
<PropertyGroup>
  <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
</PropertyGroup>
```

`AdaskoTheBeAsT.Interop.Unmanaged.Generators` is marked `DevelopmentDependency=true`; zero Roslyn or generator DLLs are copied to `bin/` or `publish/`.

### Class and method declaration rules

```csharp
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

[NativeApi(CallingConvention.Cdecl, SetLastError = false)]
internal sealed partial class SampleNativeApi
{
    // Export name defaults to the C# method name when omitted.
    [NativeExport]
    public partial int Initialize();

    // Explicit export symbol + fallback symbols tried in order.
    [NativeExport("engine_compute", AlternateNames = ["ENGINE_COMPUTE", "_engine_compute@12"])]
    public partial int Compute(double input, out double output);

    // Optional export: generates `public bool HasGetExtendedInfo { get; }` and throws
    // a descriptive EntryPointNotFoundException if invoked when absent.
    [NativeExport("engine_get_extended_info", Optional = true)]
    public partial int GetExtendedInfo();

    // Override calling convention or SetLastError on an individual export.
    [NativeExport("engine_win32_open", CallingConvention = CallingConvention.StdCall, SetLastError = true)]
    public partial nint OpenFile([NativeUtf16] string path);
}
```

Key declaration rules enforced at compile time:

- **`[NativeApi]` type shape (`ATI0016`):** must be a top-level (non-nested), non-generic, non-`file`, `sealed partial class`.
- **Explicit calling convention (`ATI0002`):** every export must resolve to `CallingConvention.Cdecl` or `CallingConvention.StdCall` (set on `[NativeApi(...)]` as the class default, on `[NativeExport(..., CallingConvention = ...)]` per method, or both). `CallingConvention.Winapi` is intentionally rejected so x86 ABI contracts stay explicit.
- **`[NativeExport]` method shape (`ATI0017`):** must be a non-static, non-generic defining `partial` method inside a `[NativeApi]` class, with a non-empty export name containing no NUL (`\0`) characters.
- **`Optional = true` and `Has<Method>` (`ATI0018`):** generates a `Has<Method>` capability property. Do not overload two `Optional = true` methods with the same C# method name or declare a conflicting `Has<Method>` member.
- **Custom constructors:**
  - If you do **not** declare a `(UnmanagedLibrary)` constructor, the generator emits `MyNativeApi(UnmanagedLibrary library)` with the same accessibility as the class. You can chain additional constructors to it (for example `public MyNativeApi(UnmanagedLibrary library, string loadedPath) : this(library)`).
  - If you **do** declare your own `(UnmanagedLibrary)` constructor, the generator avoids a collision and emits `private void InitializeNativeExports(UnmanagedLibrary library)` for you to call inside your constructor.
- **Atomic load-and-bind and lifetime:**
  - Use `UnmanagedLibrary.LoadAndBind(path, lib => new SampleNativeApi(lib))` so the `UnmanagedLibrary` is disposed automatically if any required export is missing.
  - Use `ProcessPinnedLibrary<SampleNativeApi>` for native engines that must remain loaded for the entire process lifetime (for example embedded Qt/WebKit or `wasmtime` runtimes).
  - Every generated method automatically calls `GC.KeepAlive(this.__library)` after invoking the native pointer, preventing premature GC collection of the `UnmanagedLibrary` during a call. You still remain responsible for not disposing the `UnmanagedLibrary` concurrently from another thread while calls are in flight or child handles exist.

---

## 2. Supported raw ABI type matrix

| Category | Supported in `[NativeExport]` | Rejected (and what to use instead) |
| --- | --- | --- |
| **Integers & floats** | `sbyte`, `byte`, `short`, `ushort`, `int`, `uint`, `long`, `ulong`, `float`, `double` | `decimal`, `Half`, `Int128`, `UInt128` (`ATI0001`) |
| **Pointer-sized integers** | `nint` (`IntPtr`), `nuint` (`UIntPtr`) | — |
| **Platform C `long`** | `CLong`, `CULong` (by-value parameters and return types on `.NET 6+`) | `ref CLong` / structs containing `CLong` — use `#if NET` `CLong` / `#else` `int` on `.NET Framework` |
| **Booleans** | Explicit integer width: `byte`, `short`, or `int` | `bool` (`ATI0003`) — native widths vary (1-byte `_Bool`/`ByteBool`, 2-byte `VARIANT_BOOL`, 4-byte Win32 `BOOL`/`LongBool`) |
| **Characters** | `byte` (ASCII/ANSI/UTF-8 code unit), `ushort` (UTF-16 code unit), `uint` (UTF-32) | `char` (`ATI0001`) — avoids implicit ANSI/Unicode marshaling ambiguity |
| **Enums** | Any `enum` whose underlying type is a supported integer primitive | — |
| **Pointers & by-ref** | `void*`, `T*` (for supported `T`), `ref`, `out`, `in`, `ref readonly` parameters | `ref` returns (`ATI0001`); `ref`/`out`/`in` on `[NativeUtf8]`/`[NativeUtf16]`/`[NativeAnsi]` strings (`ATI0017`) |
| **Function pointers** | `delegate* unmanaged[Cdecl]<...>` and `delegate* unmanaged[Stdcall]<...>` (by-value / pointer params only; or `nint`) | Managed `Delegate` types (`ATI0015`); `ref`/`out` parameters inside `delegate*` (`ATI0001`) — pin with `UnmanagedLibrary.PinConcreteDelegate` and pass `nint`, or use `[UnmanagedCallersOnly]` |
| **Strings (input)** | `[NativeUtf8] string`, `[NativeUtf16] string`, `[NativeAnsi(Strict = ...)] string` (by value only; nullable `string?` forwards `0`) | Bare `string`, `StringBuilder`, `[MarshalAs(UnmanagedType.LPStr)]` (`ATI0015`); conflicting or non-by-value string attributes (`ATI0017`) |
| **Structs & `Guid`** | `System.Guid` and non-generic, non-empty, non-`ref` structs with `[StructLayout(LayoutKind.Sequential)]` or `[StructLayout(LayoutKind.Explicit)]`, recursively composed of supported fields (including `unsafe fixed` buffers) | `LayoutKind.Auto`, empty structs, generic structs, `ref struct`, `Nullable<T>`, `Span<T>`, `ReadOnlySpan<T>`, structs with reference fields (`string`, arrays, classes), `DateTime`/`TimeSpan`/`ValueTuple` (`ATI0001`, `ATI0004`, `ATI0005`) |
| **Arrays & handles** | `ref T` / `T*` to first element (`MemoryMarshal.GetReference`), `nint` handles wrapped in `SafeHandle` / `DependentSafeHandle` at the managed boundary | Managed arrays (`byte[]`, `double[]`), `SafeHandle`, `CriticalHandle`, `HandleRef`, `[In]`, `[Out]`, `[MarshalAs]`, `[MarshalUsing]` (`ATI0015`) |

> **Need complete copy-paste samples for every string encoding and every native type?** See the dedicated [String & Native Type Mapping Cookbook](type-mapping-samples.md) covering UTF-8, UTF-16, Windows ANSI (`CP_ACP`), ASCII, Latin-1, Delphi `ShortString`, Fortran `CHARACTER*N`, COM `BSTR` / ANSI `BSTR`, `VARIANT` / `SAFEARRAY`, primitives, `CLong`, booleans, `Guid`, structs/unions, arrays, `DependentSafeHandle`, and zero-alloc callbacks.

---

## 3. Universal migration patterns

These seven patterns recurred across almost every native library migration regardless of language:

### 3.1 Replace `[MarshalAs(UnmanagedType.ByValTStr)]` and `ByValArray` with `unsafe fixed` buffers

Classic `[DllImport]` structs often relied on `[MarshalAs(UnmanagedType.ByValTStr, SizeConst = N)]` or `[MarshalAs(UnmanagedType.ByValArray, SizeConst = N)]`. Those attributes force runtime marshaling and trigger `ATI0004` / `ATI0015`. Replace them with `unsafe fixed` fields and thin managed accessor properties backed by `NativeByteString`:

```csharp
using System;
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal unsafe struct NativeRecord
{
    public int Mode;
    public double Airflow;
    private fixed byte _code[16];
    private fixed byte _message[151];

    public string Code
    {
        get
        {
            fixed (byte* ptr = _code)
            {
                return NativeByteString.ReadNullTerminatedAnsi(new ReadOnlySpan<byte>(ptr, 16));
            }
        }
        set
        {
            fixed (byte* ptr = _code)
            {
                NativeByteString.WriteNullTerminatedAnsi(value ?? string.Empty, new Span<byte>(ptr, 16));
            }
        }
    }

    public string Message
    {
        get
        {
            fixed (byte* ptr = _message)
            {
                return NativeByteString.ReadNullTerminatedAnsi(new ReadOnlySpan<byte>(ptr, 151));
            }
        }
    }
}
```

Always add a unit test asserting `Unsafe.SizeOf<NativeRecord>() == ExpectedByteSize` (and checking key `Marshal.OffsetOf` offsets) so struct packing regressions are caught immediately.

### 3.2 Pass arrays and `Span<T>` without marshaling via `ref T`

Declare native buffer parameters as `ref byte`, `ref double`, `ref float`, or `ref ushort` (never `byte[]` or `double[]`). Validate the buffer length on the managed side, then pass the first element via `MemoryMarshal.GetReference` (for `Span<T>` / `stackalloc`) or `MemoryMarshal.GetArrayDataReference` (for arrays):

```csharp
[NativeExport("calc_curve")]
public partial int CalcCurve(int index, ref int count, ref double x, ref double y);

// Caller (zero marshaling allocation; works with stackalloc or pooled arrays):
Span<double> xValues = stackalloc double[64];
Span<double> yValues = stackalloc double[64];
int count = xValues.Length;
int status = api.CalcCurve(
    index,
    ref count,
    ref MemoryMarshal.GetReference(xValues),
    ref MemoryMarshal.GetReference(yValues));
```

If an array or span may be empty and the native routine allows a null pointer, declare a `T*` or `nint` overload instead of `ref T` (because `MemoryMarshal.GetReference` on an empty span must never be dereferenced).

### 3.3 Wrap explicit boolean widths right inside the `[NativeApi]` partial class

Because `bool` is rejected by `ATI0003`, keep the raw `[NativeExport]` `private` with the exact native integer width (`byte`, `short`, or `int`) and expose an inlined `bool` wrapper on the same partial class:

```csharp
[MethodImpl(MethodImplOptions.AggressiveInlining)]
public int SetFastMode(nint handle, bool enabled) =>
    SetFastModeNative(handle, enabled ? (byte)1 : (byte)0);

[NativeExport("engine_set_fast_mode")]
private partial int SetFastModeNative(nint handle, byte enabled);
```

### 3.4 Same-symbol overloads vs splitting `[NativeApi]` classes (`ATI0012`)

- **Compatible overloads are allowed:** two `[NativeExport]` methods in the same `[NativeApi]` class may target the same native symbol when they lower to the **same raw ABI**. For example, exposing both `byte*` (for raw caller-pinned UTF-8 bytes) and `[NativeUtf8] string` (for managed strings) on `wkhtmltopdf_add_object` compiles cleanly because both lower to `byte*`.
- **Conflicting struct ABIs must be split:** if two DLLs in a vendor suite export the same symbol name (for example `CoilCalculation`) taking **different** struct types (`WaterRecord` vs `SteamRecord`), putting both in one `[NativeApi]` class triggers `ATI0012`. Create one small `[NativeApi]` class per DLL/record layout (for example `WaterEngineNativeApi` and `SteamEngineNativeApi`).

### 3.5 Cross-TFM `CLong` / `CULong` declarations

`System.Runtime.InteropServices.CLong` and `CULong` exist on `.NET 6+` (where Windows uses 32-bit `long` and Linux/macOS LP64 use 64-bit `long`), whereas `.NET Framework` runs only on Windows LLP64 (always 32-bit `long`). Multi-targeted bindings handle C `long` cleanly with a two-line conditional:

```csharp
[NativeExport("engine_get_output")]
#if NET
internal partial CLong GetOutput(nint converter, out nint data);
#else
internal partial int GetOutput(nint converter, out nint data);
#endif
```

### 3.6 Isolate static-analyzer `unsafe` suppressions to the binding class

When repositories run strict analyzers (such as Sonar `S6640` flagging `unsafe`), keep `[NativeApi]` declarations in a dedicated thin `NativeApi.cs` file with a local `#pragma warning disable S6640` / `restore` (or `[SuppressMessage]`) and keep business logic safe and pointer-free.

### 3.7 Guard legacy native calls with zero-allocation `NativeExecutionGuard.EnterFrame()`

Legacy 32-bit and 64-bit C, C++, Delphi, VB6/PowerBASIC, and Fortran DLLs can unmask x87/SSE floating-point exceptions (`#ZE`, `#OE`, `#IE`) or trigger modal Win32 error dialogs. Prefer the stack-bound `ref struct` **`NativeExecutionGuard.EnterFrame()`** (0 B heap allocation) over the class-based `EnterScope()` on synchronous hot paths:

```csharp
using (NativeExecutionGuard.EnterFrame())
{
    status = api.Calculate(ref input, ref output);
}
```

---

## 4. Lessons learned by native library technology

### 4.1 C and C++ (MSVC, GCC, Clang, MinGW, Qt/WebKit)

Representative open-source reference: [`WkHtmlToX`](https://github.com/AdaskoTheBeAsT/WkHtmlToX) (`WkHtmlToXNativeApi.cs`, `NativeLibraryBinding.cs`, `ProcessorBase.cs`).

#### Type and convention mapping

| Native C / C++ construct | `[NativeExport]` mapping | Notes |
| --- | --- | --- |
| `extern "C"` (Linux/macOS/MSVC default) | `CallingConvention.Cdecl` | Default for almost all cross-platform C/C++ libraries. |
| `__stdcall` / `WINAPI` (Win32 x86) | `CallingConvention.StdCall` | On x86, check `dumpbin /exports` for `_Name@N` decoration and use the exact exported name (or `AlternateNames`). |
| `const char*` (UTF-8) | `[NativeUtf8] string` or `[NativeUtf8] string?` | Stackalloc-with-pool-fallback; validates no embedded NUL or broken UTF-16 surrogates; `null` forwards `0`, `""` forwards valid `"\0"`. |
| `const char*` (Windows ANSI / `CP_ACP`) | `[NativeAnsi] string` (or `[NativeAnsi(Strict = false)]`) | Defaults to `Strict = true` (rejects silent `?` best-fit replacement). |
| `const wchar_t*` / `LPCWSTR` (Windows) | `[NativeUtf16] string` | Zero-copy pinned UTF-16 pointer on Windows (`wchar_t` is 2 bytes). Do **not** use `[NativeUtf16]` for Linux/macOS `wchar_t*` (4-byte UTF-32). |
| `char* buf, int bufSize` (caller-allocated UTF-8 output) | `byte* buf, int bufSize` (or `ref byte`) | Allocate `stackalloc byte[N]` or `UnmanagedScratchBuffer`; read with `NativeUtf8View.FromNullTerminated((nint)buf, N - 1)`. |
| `const char*` return (library-owned NUL-terminated UTF-8) | `nint` | Decode with `NativeUtf8View.FromTrustedNullTerminated(ptr).ToManagedString(throwOnInvalidBytes: false)`. |
| `long` / `unsigned long` | `CLong` / `CULong` (`#if NET`, else `int` / `uint`) | Avoids silent 32-bit vs 64-bit truncation between Windows LLP64 and Linux/macOS LP64. |
| `size_t` / `ptrdiff_t` / `intptr_t` | `nuint` / `nint` | Exact pointer width on x86, x64, and ARM64. |
| `_Bool` / C++ `bool` (1 byte) vs Win32 `BOOL` (4 bytes) | `byte` vs `int` | Never use C# `bool` (`ATI0003`). |
| Opaque handle `foo_t*` / `HANDLE` | `nint` | Wrap in `SafeHandle` or `DependentSafeHandle` at the managed service layer. |
| C `union` / padded structs | `[StructLayout(LayoutKind.Explicit, Size = ...)]` or `[StructLayout(LayoutKind.Sequential)]` | Verify exact byte offsets across x86 vs x64 (`nint` alignment shifts following fields). |
| C function-pointer callback | `nint` (or `delegate* unmanaged[Cdecl]<...>`) | Never let managed exceptions escape into C/C++ stack frames. |
| Win32 `GetLastError` / POSIX `errno` | `SetLastError = true` on `[NativeApi]` or `[NativeExport]` | Read immediately via `Marshal.GetLastWin32Error()` / `Marshal.GetLastPInvokeError()`. |

#### Key C / C++ lessons learned

1. **Optional exports for version skew:** Older builds of a C library (such as older Qt/WebKit builds of `wkhtmltox`) may omit newer symbols. Mark them `[NativeExport("...", Optional = true)]` and check `api.Has<Method>` instead of catching `EntryPointNotFoundException` in control flow.
2. **Process-pinned runtimes (`ProcessPinnedLibrary<TBinding>`):** C++ engines embedding global UI/graphics/runtime state (like Qt/WebKit) crash if unloaded via `FreeLibrary`/`dlclose` before process exit. Bind them once through `ProcessPinnedLibrary<TBinding>.GetOrLoad(...)` so a failed bind unloads cleanly while a successful bind stays pinned for the process lifetime and rejects conflicting library paths.
3. **Zero-allocation reverse-interop callbacks (`WkHtmlToX` lesson):** Replacing per-invocation closure delegates + `GCHandle` allocations with a single pinned static callback (`PinConcreteDelegate` or `[UnmanagedCallersOnly]`), `NativeCallbackStatePool<TState>.RentLease(static s => s.Reset())`, `NativeCallbackStateSlot<TState>`, `NativeCallbackExceptionBoundary`, and `NativeCallbackShutdownCoordinator` cut steady-state conversion allocations by **1.2–1.8 KB per call** while preventing teardown races and native crashes from escaped managed exceptions:

```csharp
using var stateLease = NativeCallbackStatePool<RenderCallbackState>.RentLease(static s => s.Reset());
stateLease.State.Target = collector;

using (ActiveCallbackSlot.Push(stateLease.State))
using (NativeExecutionGuard.EnterFrame())
{
    api.Convert(converter);
}

stateLease.State.Boundary.ThrowIfFaulted();
```

4. **Read bounded C output buffers safely:** When a C API writes into a caller-provided fixed buffer (`byte* value, int valueSize`), decode with `NativeUtf8View.FromNullTerminated((nint)buffer, bufferLength - 1)` rather than scanning unbounded memory in case native code failed to NUL-terminate on truncation.

---

### 4.2 Delphi / Object Pascal / Borland Pascal

Legacy engineering, scientific, and desktop-derived Windows DLLs built with Borland/Embarcadero Delphi (Delphi 5/7 through modern Delphi) expose several ABI quirks that regularly break naive `[DllImport]` definitions.

#### Type and convention mapping

| Delphi / Pascal type or construct | `[NativeExport]` mapping | Notes |
| --- | --- | --- |
| Calling convention (`stdcall;` / `cdecl;`) | `CallingConvention.StdCall` (most common) or `CallingConvention.Cdecl` | Delphi's default `register` convention is **not** callable via standard C-ABI; exported DLL functions must be `stdcall` or `cdecl`. |
| `PAnsiChar` / pre-2009 `PChar` (input only) | `[NativeAnsi] string` | Encodes with Windows `CP_ACP`; zero-alloc stackalloc for short strings. Use `Strict = false` only when legacy non-ASCII fallback behavior is explicitly required. |
| `PAnsiChar` / `PChar` (caller-allocated output or in/out buffer) | `ref byte` or `byte*` | Encode/decode with `NativeByteString.WriteNullTerminatedAnsi` / `ReadNullTerminatedAnsi` or `NativeByteString.InvokeWithNullTerminatedAnsi`. |
| `var Buffer: PAnsiChar` (pointer-to-pointer output / in-out) | `ref nint` or `out nint` | Pass a buffer pointer (e.g. from `NativeByteString.InvokeWithNullTerminatedAnsi` or `UnmanagedScratchBuffer`); read the returned pointer with `NativeByteString.ReadNullTerminatedAnsi(ptr)`. Do **not** free DLL-owned static buffers! |
| `PWideChar` / Delphi 2009+ `PChar` (input) | `[NativeUtf16] string` | Zero-copy UTF-16 pinning. |
| `PWideChar` (caller-allocated output buffer) | `ref ushort` | Allocate `stackalloc ushort[N]` or `ushort[]`; read with `NativeByteString.ReadNullTerminatedUtf16`. |
| `WideString` (COM `BSTR`) | `nint` / `ref nint` / `out nint` | Own with `ScopedBStr.FromManaged(...)` (input) or `ScopedBStr.Attach(ptr)` (returned `BSTR`). Deterministically calls `SysFreeString`. |
| ANSI `BSTR` (`UnmanagedType.AnsiBStr` bridge) | `nint` / `ref nint` | Own with `ScopedAnsiBStr.FromManaged(...)` / `ScopedAnsiBStr.Attach(ptr)` (`oleaut32!SysAllocStringByteLen` / `SysFreeString`). |
| `ShortString` / `String[N]` (`N <= 255`) | `fixed byte _field[N + 1]` | Byte 0 is the length byte, followed by `N` ANSI/ASCII bytes (`N + 1` bytes total). Use `NativeByteString.WriteShortStringAscii` / `ReadShortStringAscii`. |
| `array[0..N] of AnsiChar` inside a record | `fixed byte _field[N + 1]` | Replaces `[MarshalAs(UnmanagedType.ByValTStr, SizeConst = N + 1)]`. Use `NativeByteString.WriteNullTerminatedAnsi` / `ReadNullTerminatedAnsi` (or `Latin1` when fixed ISO-8859-1 is specified). |
| `packed record` | `[StructLayout(LayoutKind.Sequential, Pack = 1)]` | **Critical:** without `Pack = 1`, .NET aligns `double` fields on 8-byte boundaries and shifts every subsequent field! |
| Variant record (`case Tag of ...`) or sparse large record | `[StructLayout(LayoutKind.Explicit, Size = ExactBytes)]` | Map only verified `[FieldOffset(...)]` fields and preserve the exact total `Size`. |
| `Boolean` / `ByteBool` (1 byte) | `byte` | `0` = `False`, `1` (or non-zero for `ByteBool`) = `True`. |
| `WordBool` (2 bytes) / `LongBool` (4 bytes) | `short` / `int` | Delphi `WordBool`/`LongBool` use `-1` (`0xFFFF` / `0xFFFFFFFF`) for `True`, `0` for `False`. |
| `ShortInt`, `Byte`, `SmallInt`, `Word`, `Integer`/`LongInt`, `Cardinal`/`LongWord`, `Int64`, `Single`, `Double` | `sbyte`, `byte`, `short`, `ushort`, `int`, `uint`, `long`, `float`, `double` | Match exact bit width. |
| `var X: T` / `out X: T` | `ref T` / `out T` | Matches Delphi by-reference parameters cleanly. |

#### Key Delphi / Pascal lessons learned

1. **Always wrap Delphi calls in `NativeExecutionGuard.EnterFrame()`:** Delphi's RTL (`System.pas`, `Math.pas`, `DllMain`) is notorious for unmasking x87 floating-point exceptions (`#ZE`, `#OE`, `#IE`) and altering the x87 precision control word. Without `NativeExecutionGuard.EnterFrame()`, subsequent managed `double` math (`1.0 / 0.0`, `double.NaN`) on the same thread crashes with an unhandled hardware exception.
2. **Never trust runtime `AnsiBStr` / `BSTR` marshaling on hot paths:** Switching a legacy Delphi/OLE worker binding from `[MarshalAs(UnmanagedType.AnsiBStr)]` delegates to `[NativeApi]` + `ScopedAnsiBStr` + `NativeByteString` reduced worker allocations by **97.6%** (`92 KB` down to `2.2 KB` per call) in real-world benchmarks.
3. **Split `[NativeApi]` classes per record ABI (`ATI0012`):** Delphi libraries split across multiple DLLs often export the same procedure name (for example `Calculate`) with different `packed record` parameter types. Define a separate `[NativeApi]` class per DLL/record layout:

```csharp
[NativeApi(CallingConvention.StdCall)]
internal sealed partial class ModeANativeApi
{
    [NativeExport("Calculate")]
    public partial nint Calculate(ref ModeARecord data);
}

[NativeApi(CallingConvention.StdCall)]
internal sealed partial class ModeBNativeApi
{
    [NativeExport("Calculate")]
    public partial nint Calculate(ref ModeBRecord data);
}
```

4. **Check `Pack = 1` and exact record byte size:** Delphi `packed record` structures often have odd byte sizes (for example 1,087 bytes because of `array[0..10]` / `array[0..150]` fields). Explicitly verify `Unsafe.SizeOf<TTransferRec>()` in unit tests.
5. **Isolate unit-level global variables across parallel workers:** Delphi DLLs frequently keep calculation state, catalog handles, or file paths in unit-level `var` sections (`.data`/`.bss`) and load adjacent companion DLLs or `.ini` files. Pair `[NativeApi]` with `IsolatedLibrarySet` so each worker owns an isolated DLL graph and companion directory.
6. **In/out `var ptr: PAnsiChar` pattern:** When a Delphi export accepts `var Text: PAnsiChar` and writes back a pointer to a DLL-internal buffer, pass a local `nint` seeded from `NativeByteString.InvokeWithNullTerminatedAnsi`:

```csharp
var (status, response) = NativeByteString.InvokeWithNullTerminatedAnsi(
    requestText,
    api,
    static (nativeInputPtr, _, state) =>
    {
        nint inOutPtr = nativeInputPtr;
        int code = state.Calculate(ref inOutPtr);
        string text = inOutPtr != 0
            ? NativeByteString.ReadNullTerminatedAnsi(inOutPtr)
            : string.Empty;
        return (code, text);
    });
```

---

### 4.3 Visual Basic 6 (VB6) / PowerBASIC / COM Automation

Native DLLs written in PowerBASIC (commonly used as high-speed calculation engines paired with VB6/COM hosts) or VB6-compatible C/COM Automation DLLs follow Win32 Automation (`oleaut32`) conventions.

#### Type and convention mapping

| VB6 / PowerBASIC / Automation construct | `[NativeExport]` mapping | Notes |
| --- | --- | --- |
| Calling convention | `CallingConvention.StdCall` | Standard across VB6, PowerBASIC `STDCALL`, and COM Automation. |
| Unicode `BSTR` (VB6 `String`, PowerBASIC `WSTRING`) | `nint` / `ref nint` / `out nint` | Manage lifetime with `ScopedBStr`: `using var input = ScopedBStr.FromManaged(s); using var output = ScopedBStr.Attach(api.Compute(input.Pointer));`. |
| ANSI `BSTR` (PowerBASIC dynamic `STRING`, `UnmanagedType.AnsiBStr`) | `nint` / `ref nint` / `out nint` | Manage lifetime with `ScopedAnsiBStr` (`SysAllocStringByteLen` / `SysFreeString`). |
| `ASCIIZ` (`BYVAL s AS ASCIIZ PTR`) | `[NativeAnsi] string` | Zero-alloc `CP_ACP` NUL-terminated marshaling. |
| Fixed-length string (`STRING * N`) | `ref byte` (or `fixed byte _s[N]` in a UDT) | Read/write with `NativeByteString` (check whether the DLL expects NUL-terminated or space-padded bytes). |
| `Boolean` (`VARIANT_BOOL`) | `short` | **`-1` = `True`, `0` = `False`**. Never pass `1` for `True` — VB6 bitwise `Not` and comparisons expect `-1` (`0xFFFF`). |
| `Byte`, `Integer` (16-bit!), `Long` (32-bit!), `Single`, `Double` | `byte`, `short`, `int`, `float`, `double` | Watch out: VB6 `Integer` is **16-bit (`short`)**, and VB6 `Long` is **32-bit (`int`)**! |
| `ByRef` parameter (default in VB6 & PowerBASIC!) | `ref` / `out` | Omitting `ref` passes the value as a pointer address and causes an access violation. |
| `SAFEARRAY` (often **1-based** in VB6!) | `nint` / `ref nint` | Convert safely using `SafeArrayMarshal` in `AdaskoTheBeAsT.Interop.COM` (preserves lower bounds). |
| `USER-DEFINED TYPE` (`TYPE ... END TYPE`) | `[StructLayout(LayoutKind.Sequential, Pack = ...)]` | Verify alignment (`Pack = 1` vs `Pack = 4`) and embedded fixed strings with a size/offset unit test. |

#### Key VB6 / PowerBASIC / Automation lessons learned

1. **Deterministic `BSTR` ownership with `ScopedBStr` and `ScopedAnsiBStr`:** Returning a `BSTR` or `AnsiBStr` as `nint` and immediately wrapping it in `using var result = ScopedBStr.Attach(ptr);` (or `ScopedAnsiBStr.Attach(ptr)`) guarantees `SysFreeString` runs even if parsing throws, with zero runtime COM marshaler overhead:

```csharp
[NativeApi(CallingConvention.StdCall, SetLastError = true)]
internal sealed partial class AutomationCalcNativeApi
{
    [NativeExport("Calculate")]
    public partial nint Calculate(nint inputBstr);
}

// Call site:
using var input = ScopedBStr.FromManaged(xmlPayload);
using var output = ScopedBStr.Attach(api.Calculate(input.Pointer));
string resultXml = output.ToManagedString() ?? string.Empty;
```

2. **Enforce Win32 thread locale `0x0409` (`en-US`):** VB6 and OLEAUT32 string-to-number routines (`CDbl`, `CStr`, `Val`, `VarR8FromStr`) read the **Win32 thread locale**, not just `CultureInfo.CurrentCulture`. On European OS locales (`,` decimal separator), decimal strings like `"12.34"` silently misparse unless you wrap calls in `ComAutomationLocaleScope.Enter()` (from `AdaskoTheBeAsT.Interop.COM`) or set `WindowsThreadLocaleId = 0x0409` on `SingleThreadedApartmentTaskSchedulerOptions` / `ThreadCultureScope.Enter(...)`.
3. **Resetting mutable globals / TLS scratch state between calls:** Some PowerBASIC and legacy Automation DLLs retain mutable globals or TLS pointers inside `.data`/`.bss` across calls and require short ASCII worker paths. Combine `[NativeApi]` with:
   - `IsolatedLibrarySet` (`RequireAsciiWorkerPaths = true`, `MaxWorkerFilePathLength = 240`, `VerifiedBytePatches` when patching worker suffixes).
   - `LoadedModuleMemory.ClearWritableBytesAtRva(...)` (after `LoadedModuleMemory.VerifyIdentity(...)`) when a reusable worker must wipe leaked `.data`/`.bss` scratch bytes between sessions.
   - `NativeExecutionGuard.EnterFrame()` to shield managed threads from x87/SSE control-word mutations and modal error popups.
4. **Registration-free VB6 ActiveX COM DLLs:** When the library is an ActiveX COM DLL (`DllGetClassObject` + `.manifest`) rather than flat C exports, host it through `AdaskoTheBeAsT.Interop.COM` (`ComExecutor` / `ScopedComInstance<T>` + `ComManifestRewriter` + `ComErrorDiagnostics`) on an STA worker thread (`ExecutionWorkerPool<TSession>` with `UseStaThread: true`).

---

### 4.4 Fortran (Compaq Visual Fortran, Intel Fortran, gfortran)

Scientific and thermodynamic Fortran DLLs (Compaq/Digital Visual Fortran, Intel Fortran, gfortran) have a distinct ABI that becomes completely predictable once mapped explicitly with `[NativeApi]`.

#### Type and convention mapping

| Fortran construct | `[NativeExport]` mapping | Notes |
| --- | --- | --- |
| Calling convention | `CallingConvention.StdCall` (classic Win32 CVF/Intel) or `CallingConvention.Cdecl` (`BIND(C)` / gfortran) | Always confirm with `dumpbin /exports` (look for `@N` stack byte counts on x86). |
| Export symbol mangling | Exact `[NativeExport("_CALC@12")]` or `AlternateNames = ["CALC", "calc_"]` | Compilers vary between `UPPERCASE`, `lowercase_`, and x86 stdcall `_UPPER@N`. |
| `INTEGER*2`, `INTEGER*4`, `INTEGER*8` | `ref short`, `ref int`, `ref long` | **Fortran passes scalars by reference by default!** |
| `REAL*4`, `REAL*8` / `DOUBLE PRECISION` | `ref float`, `ref double` | Pass by `ref` unless the Fortran routine explicitly uses `!DEC$ ATTRIBUTES VALUE` or `BIND(C), VALUE`. |
| `LOGICAL*4` | `ref int` | Check whether the compiler uses `1`/`0` or `-1`/`0` for `.TRUE.` / `.FALSE.`. |
| `DOUBLE PRECISION ARR(N)` / `REAL*4 ARR(N)` | `ref double` / `ref float` | Pass `ref MemoryMarshal.GetArrayDataReference(arr)` (or `ref MemoryMarshal.GetReference(span)`). Multi-dimensional arrays are **column-major** (`A(row, col)` -> `index = col * rows + row`). |
| `CHARACTER*N` (space-padded, no NUL!) | `ref byte` (plus hidden `int` length if required by the compiler ABI!) | Encode/decode with `NativeByteString.WriteSpacePaddedAscii` / `ReadSpacePaddedAscii`. |
| Unused / legacy reserved pointer parameters | `nint reserved` (pass `0`) | Common in legacy Fortran DLL wrappers; verify via disassembly whether the DLL ever dereferences the slot (if so, pass a dummy `ref int`). |

#### Key Fortran lessons learned

1. **Decode x86 `@N` byte counts to catch hidden string lengths:** In x86 `stdcall`, every `ref` parameter adds **4 bytes** to `@N` (pointer size, even for `ref double`!). If a Fortran routine takes three `DOUBLE PRECISION` arguments and exports `_H_PTX@12`, `12 / 4 = 3` pointer arguments — no hidden arguments:

```csharp
[NativeApi(CallingConvention.StdCall)]
internal sealed partial class ThermoFortranNativeApi
{
    [NativeExport("_H_PTX@12", AlternateNames = ["H_PTX", "h_ptx_"])]
    public partial double Enthalpy(ref double pressure, ref double temperature, ref double quality);

    [NativeExport("GET_MODEL_DATA")]
    public partial void GetModelData(
        ref byte modelCode16,       // CHARACTER*16 (space-padded ASCII)
        nint reserved1,
        nint reserved2,
        ref double output32);       // DOUBLE PRECISION(32)
}

// Call site using NativeByteString space-padded ASCII + stackalloc:
Span<byte> modelBuffer = stackalloc byte[16];
NativeByteString.WriteSpacePaddedAscii(modelCode, modelBuffer);
Span<double> output = stackalloc double[32];

using (NativeExecutionGuard.EnterFrame())
{
    api.GetModelData(
        ref MemoryMarshal.GetReference(modelBuffer),
        0,
        0,
        ref MemoryMarshal.GetReference(output));
}
```

If `@N` is larger than `4 * visibleParams`, the extra 4-byte slots are almost always **hidden `int` string-length arguments** for `CHARACTER*N` parameters (placed either right after each `CHARACTER` argument in classic CVF/Intel `STDCALL` or at the end of the parameter list in gfortran/`REFERENCE` ABIs). Declare those `int` length parameters explicitly on `[NativeExport]`.
2. **Isolate `COMMON` blocks and companion Fortran runtimes (`DFORRT.dll`):** Fortran `COMMON` blocks and `SAVE` variables live in `.data`/`.bss` — two threads calling the same loaded module will corrupt each other's intermediate results! Even worse, copying only the calculation DLL still shares the Fortran runtime DLL (`DFORRT.dll`, which holds Fortran I/O unit tables `UNIT=10`!). Use `IsolatedLibrarySet` to rename and rewrite **both** the calculation DLL and its companion runtime DLL (`AlwaysRenameWithWorkerSuffix = true`, `RewriteExportModuleName = true`), plus stage adjacent `.ini`/table `CompanionFiles` before `DllMain` runs.
3. **Reserve larger dedicated thread stacks (`MaxStackSize`):** Fortran routines frequently allocate large arrays on the call stack, risking `StackOverflowException` on the default 1 MiB Windows thread stack. When hosting inside `ExecutionWorker<TSession>` / `ExecutionWorkerPool<TSession>`, configure `ExecutionWorkerOptions.MaxStackSize` (for example `4 * 1024 * 1024`).
4. **Always guard with `NativeExecutionGuard.EnterFrame()`:** Fortran runtimes commonly unmask x87 exceptions or leave sticky status bits set after convergence loops.

---

### 4.5 Rust C-ABI (`extern "C"`)

Representative open-source reference: [`AdaskoTheBeAsT.YaraX`](https://github.com/AdaskoTheBeAsT/AdaskoTheBeAsT.YaraX) (`YaraXNativeApi.cs`, `YaraXCallbackContext.cs`, `YaraXCallbackMarshal.cs`).

#### Type and convention mapping

| Rust `extern "C"` construct | `[NativeExport]` mapping | Notes |
| --- | --- | --- |
| `extern "C" fn` | `CallingConvention.Cdecl` | Uniform across Windows, Linux, and macOS. |
| `usize` / `isize` | `nuint` / `nint` | Exact pointer width across 32-bit and 64-bit targets. |
| `u8..u64`, `i8..i64`, `f32`, `f64` | `byte..ulong`, `sbyte..long`, `float`, `double` | Direct 1:1 raw ABI match. |
| `bool` (1 byte, **strictly `0` or `1`**) | `byte` (`value ? (byte)1 : (byte)0`) | Passing any byte other than `0` or `1` to Rust `bool` is undefined behavior. Wrap in a thin `AggressiveInlining` method on the `[NativeApi]` class. |
| `*const c_char` (UTF-8 NUL-terminated input) | `[NativeUtf8] string` / `[NativeUtf8] string?` | Rejects embedded `\0` and invalid surrogates before entering Rust (`NativeUtf8Input`). |
| `(*const u8, usize)` (borrowed output slice) | `out nint data, out nuint length` | Decode with `NativeUtf8View.FromPointer(data, length).ToManagedString(throwOnInvalidBytes: false)` or `.ToArray()`. |
| `*const c_char` return (thread-local error string) | `nint` | Decode with `NativeUtf8View.FromTrustedNullTerminated(ptr).ToStringOrNull(throwOnInvalidBytes: false)`. |
| `#[repr(C)]` enum | `enum MyStatus : int` (or `: uint`) | Supported directly as return/parameter type in `[NativeExport]`. |
| `#[repr(C)]` buffer struct (`*mut YrxBuffer`) | `out nint bufferPtr` + `Unsafe.ReadUnaligned<NativeBuffer>` | Copy bytes out and call the Rust `*_destroy(bufferPtr)` export in `finally`. |
| Opaque Rust Box handle (`*mut YrxRules`, `*mut YrxScanner`) | `nint` / `out nint` | Wrap in `SafeHandle` or `DependentSafeHandle` (e.g. `Scanner` depends on `Rules`). |
| Callback + `*mut c_void` user data | `nint callback, nint userData` (or `delegate* unmanaged[Cdecl]<...>`) | Pair with `NativeCallbackStatePool<T>` + `NativeCallbackStateSlot<T>` or `NativeCallbackTokenTable<T>`. |

#### Key Rust C-ABI lessons learned

1. **Preserve null vs non-null empty slice semantics:** Rust's `std::slice::from_raw_parts(ptr, 0)` requires a **non-null aligned pointer** even when `length == 0`. Never collapse an empty managed buffer to `nint.Zero` if the Rust C-ABI requires a non-null pointer; check `NativeMemoryValidation` and pin a valid non-null address (or follow the crate's documented nullability contract).
2. **Enforce parent-child Rust handle lifetimes with `DependentSafeHandle`:** Rust C-ABIs often return child objects borrowing a parent (for example a `Scanner` borrowing compiled `Rules`). Inherit child handles from `DependentSafeHandle` so the parent handle (and owning `UnmanagedLibrary`) cannot be finalized or disposed until every child handle finishes teardown.
3. **Zero-allocation scanning callbacks (`YaraX` lesson):** Using `[NativeApi]` with static unmanaged callbacks, `NativeCallbackStatePool<T>`, `NativeCallbackStateSlot<T>` (or `NativeCallbackTokenTable<T>` when passing an opaque `user_data` token), and `NativeCallbackExceptionBoundary` kept steady-state scanning at **0 B managed heap allocation per call**:

```csharp
var context = NativeCallbackStatePool<ScanCallbackContext>.Rent();
try
{
    context.Reset(matches);
    using (MatchSlot.Push(context))
    {
        var rc = api.RulesIter(rulesHandle, MatchCallbackPtr, 0);
        api.ThrowIfFailed(rc, "yrx_rules_iter");
    }

    context.Boundary.ThrowIfFaulted();
}
finally
{
    context.Clear();
    NativeCallbackStatePool<ScanCallbackContext>.Return(context);
}
```

4. **Cross-platform RID discovery + process-pinned WASM engines:** Combine `NativeLibraryPathResolver` (handling `win-x64`, `linux-x64`, `linux-musl-x64`, `osx-arm64`, plus `ConfiguredPath` / `ConfiguredDirectory` overrides) with `ProcessPinnedLibrary<TBinding>` when the Rust library embeds a process-global engine (such as `wasmtime`) that should never be unloaded mid-process.
5. **Know when to skip `NativeExecutionGuard.EnterFrame()`:** Unlike legacy Delphi/VB6/Fortran/C++ DLLs, clean Rust C-ABI libraries do not unmask x87 exceptions or pop Win32 error dialogs. On sub-microsecond hot paths, omitting `NativeExecutionGuard.EnterFrame()` avoids unnecessary FPU control-word syscalls while keeping full safety on legacy libraries.

---

## 5. Migration checklist: `[DllImport]` / delegates to `[NativeApi]`

1. **Install packages & enable unsafe:** add `AdaskoTheBeAsT.Interop.Unmanaged` + `AdaskoTheBeAsT.Interop.Unmanaged.Generators` and `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>`.
2. **Choose the binding class boundary:** create one top-level `sealed partial class <Name>NativeApi` per native DLL (or per record ABI if multiple DLLs reuse an export name with conflicting struct signatures — `ATI0012`).
3. **Set explicit calling convention:** put `[NativeApi(CallingConvention.Cdecl)]` or `[NativeApi(CallingConvention.StdCall)]` on the class (plus `SetLastError = true` if callers read `Marshal.GetLastWin32Error()`).
4. **Convert signatures to raw ABI:**
   - Replace `bool` with `byte` / `short` / `int` + inline wrapper methods.
   - Replace `[MarshalAs(UnmanagedType.LPStr/LPUTF8Str/LPWStr)] string` inputs with `[NativeAnsi]`, `[NativeUtf8]`, or `[NativeUtf16]`.
   - Replace `[MarshalAs(UnmanagedType.BStr/AnsiBStr)]` with `nint` / `ref nint` + `ScopedBStr` / `ScopedAnsiBStr`.
   - Replace `ByValTStr` / `ByValArray` struct fields with `unsafe fixed` buffers + `NativeByteString` properties.
   - Replace array parameters with `ref T` + `MemoryMarshal.GetReference` / `MemoryMarshal.GetArrayDataReference`.
   - Replace `GetUnmanagedFunction` optional probes with `[NativeExport(..., Optional = true)]` + `api.Has<Method>`.
5. **Bind atomically:** replace manual `GetRequiredUnmanagedFunction` loops with `UnmanagedLibrary.LoadAndBind(path, lib => new MyNativeApi(lib))` (or `ProcessPinnedLibrary<MyNativeApi>` / `IsolatedLibrarySet`).
6. **Verify layout & behavior:** assert `Unsafe.SizeOf<TStruct>()` and critical field offsets in unit tests, wrap legacy C/C++/Delphi/VB6/Fortran calls with `NativeExecutionGuard.EnterFrame()`, and benchmark before/after allocations.

---

## 6. Compile-time diagnostic cheat sheet (`ATI0001`–`ATI0019`)

Every diagnostic below has default severity **Error** so ABI mistakes fail at compile time.

| ID | Title | Typical cause | Fix |
| --- | --- | --- | --- |
| **`ATI0001`** | Unsupported raw ABI type | Using `char`, `decimal`, `DateTime`, `TimeSpan`, `ValueTuple`, `Half`, `Int128`, `ref` return, `__arglist`, or an unsupported function-pointer convention. | Replace with exact fixed-width primitive (`byte`, `ushort`, `int`, `long`, `nint`, `nuint`), unmanaged struct, pointer, or `delegate* unmanaged[Cdecl\|Stdcall]<...>`. |
| **`ATI0002`** | Missing effective calling convention | Neither `[NativeApi]` nor `[NativeExport]` specifies `CallingConvention.Cdecl` or `CallingConvention.StdCall` (or `Winapi`/`FastCall` was used). | Specify `CallingConvention.Cdecl` or `CallingConvention.StdCall` explicitly on `[NativeApi(...)]` or `[NativeExport(..., CallingConvention = ...)]`. |
| **`ATI0003`** | Implicit Boolean representation | Parameter, return type, or struct field uses `System.Boolean` (`bool`). | Declare the native header's exact integer width: `byte` (C99 `_Bool`, Rust `bool`, Delphi `ByteBool`), `short` (VB6 `VARIANT_BOOL`, Delphi `WordBool`), or `int` (Win32 `BOOL`, Delphi `LongBool`), and add an inline `bool` wrapper method if desired. |
| **`ATI0004`** | Nested managed field in raw struct | A struct used in a `[NativeExport]` contains (directly or transitively) a managed reference field (`string`, `byte[]`, `object`, class). | Replace with `unsafe fixed byte _buf[N];` (or `nint` pointer) plus `NativeByteString` accessor properties. |
| **`ATI0005`** | Unsupported or automatic native layout | A struct lacks explicit `[StructLayout(LayoutKind.Sequential)]` / `[StructLayout(LayoutKind.Explicit)]`, is empty, is generic, or is a `ref struct`. | Add `[StructLayout(LayoutKind.Sequential)]` (with `Pack = 1` for packed records) or `[StructLayout(LayoutKind.Explicit, Size = ...)]` on a non-empty, non-generic struct. |
| **`ATI0012`** | Same export with conflicting ABI declarations | Two `[NativeExport]` methods in the same `[NativeApi]` class reference the same export name with different calling conventions, return types, or lowered parameter ABIs (for example two different struct types). | Reconcile the signatures, or split conflicting DLL/record layouts into separate `[NativeApi]` classes. |
| **`ATI0015`** | Raw binding requests automatic marshalling | Bare `string` (without `[NativeUtf8]`/`[NativeUtf16]`/`[NativeAnsi]`), `StringBuilder`, managed array, managed `Delegate`, `SafeHandle`/`CriticalHandle`/`HandleRef`, `[MarshalAs]`, `[In]`, `[Out]`, `[MarshalUsing]`, `[DllImport]`, `[LibraryImport]`, or `[PreserveSig]`. | Use `[NativeUtf8]` / `[NativeUtf16]` / `[NativeAnsi]` for input strings, `ref T` / `T*` for buffers, `nint` for handles/callbacks/BSTRs, and remove all marshaling attributes. |
| **`ATI0016`** | Invalid `[NativeApi]` type declaration | Class is not `sealed`, not `partial`, is generic, is `file`-scoped, or is nested inside another type. | Declare `[NativeApi]` on a top-level, non-generic `sealed partial class`. |
| **`ATI0017`** | Invalid `[NativeExport]` method declaration | Method is `static`, generic, not a defining `partial` method, placed outside a `[NativeApi]` class, has an invalid/empty/NUL export name, combines multiple string attributes, or applies `[NativeUtf8]`/`[NativeUtf16]`/`[NativeAnsi]` to a non-by-value or non-`string` parameter. | Declare an instance, non-generic `partial` method inside a `[NativeApi]` class with a valid export symbol name and at most one native string attribute on a by-value `string` parameter. |
| **`ATI0018`** | Generated member name collision | Two `Optional = true` overloads share the same C# method name, or a user-declared member collides with generated `Has<Method>` or `InitializeNativeExports`. | Rename one of the optional methods or the colliding member. |
| **`ATI0019`** | Unsafe code required | Project declaring `[NativeApi]` does not have `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>` enabled. | Add `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>` to the `.csproj` (required for `delegate* unmanaged[...]` emission). |

---

## See also

- [String & Native Type Mapping Cookbook](type-mapping-samples.md) — complete copy-paste samples for every string encoding/direction and every raw ABI type category.
- [Windows Nano Server 2025 Cooperation Guide](../nanoserver.md) — running `[NativeApi]`, isolated native DLLs, STA worker pools, and registration-free COM in Windows Nano Server containers.
- [Unmanaged Family Guide](README.md) — `UnmanagedLibrary`, `IsolatedLibrarySet`, `PeImageEditor`, `LoadedModuleMemory`, `NativeByteString`, `NativeExecutionGuard`, and callback lifecycle APIs.
- [ADR 0011: Shared native memory and callback lifecycle contracts](adr/0011-shared-native-memory-and-callback-lifecycle-contracts.md)
- [ADR 0012: Instance-bound native API source generator and raw-ABI diagnostics](adr/0012-instance-bound-native-api-source-generator.md)
- [ADR 0015: Runtime ownership, rollback cleanup, pinned libraries, and extended native API generation](adr/0015-runtime-ownership-cleanup-pinned-libraries-and-extended-native-api-generation.md)
- [AI Coding Assistant Skills](../../.agents/skills/README.md) — reusable `SKILL.md` guides for Factory Droid, Claude Code, Codex, Copilot, and Cursor.
- [Repository Overview](../../README.md)
