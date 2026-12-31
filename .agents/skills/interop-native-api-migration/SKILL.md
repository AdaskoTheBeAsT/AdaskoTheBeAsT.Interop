---
name: interop-native-api-migration
description: Design or migrate .NET native interop bindings to AdaskoTheBeAsT.Interop.Unmanaged ([NativeApi]/[NativeExport] source generator), mapping every native string encoding and raw ABI type across C/C++, Delphi, VB6/PowerBASIC, Fortran, and Rust, implementing zero-allocation callbacks, and fixing ATI0001-ATI0019 diagnostics. Use when converting [DllImport]/[LibraryImport]/[UnmanagedFunctionPointer] code or writing new native bindings.
user-invocable: true
disable-model-invocation: false
license: MIT
---

# `[NativeApi]` / `[NativeExport]` Migration & Raw ABI Mapping

## Goal

Replace static `[DllImport]` / `[LibraryImport]` declarations and hand-rolled `GetRequiredUnmanagedFunction<T>` / `[UnmanagedFunctionPointer]` boilerplate with compile-time, instance-bound `[NativeApi]` / `[NativeExport]` classes powered by `AdaskoTheBeAsT.Interop.Unmanaged` + `AdaskoTheBeAsT.Interop.Unmanaged.Generators` across `net11.0`, `net10.0`, and `net472`–`net481`.

## Supporting references (read when needed)

- `references/type-and-string-mapping.md` — Master matrix and exact C# snippets for **every string encoding × direction** (UTF-8, UTF-16, Windows ANSI `CP_ACP`, ASCII, Latin-1, Delphi `ShortString`, Fortran `CHARACTER*N`, Unicode `BSTR`, ANSI `BSTR`, `VARIANT`, `SAFEARRAY`) and **every raw ABI type** (primitives, `CLong`/`CULong`, 1/2/4-byte booleans, `char` replacements, enums, `Guid`, pointers/by-ref, `Sequential`/`Pack = 1`/`Explicit` structs, arrays/`Span<T>`, `SafeHandle`/`DependentSafeHandle`, callbacks).
- `references/diagnostics.md` — Exact causes and fixes for every compile-time diagnostic `ATI0001`–`ATI0019`.

## Workflow

### 1. Discover existing interop surface
1. Search the target project for `[DllImport`, `[LibraryImport`, `[UnmanagedFunctionPointer`, `GetRequiredUnmanagedFunction`, `GetUnmanagedFunction`, `GetDelegateForFunctionPointer`, and `[MarshalAs`.
2. Identify the native library technology (**C/C++**, **Delphi/Object Pascal**, **VB6/PowerBASIC/COM Automation**, **Fortran**, or **Rust `extern "C"`**), target architecture (`x86`, `x64`, `arm64`), and exact exported symbol names (confirm x86 stdcall `@N` decoration via `dumpbin /exports` or `nm -D` when headers are unclear).
3. Check the project's `<TargetFrameworks>` (`net11.0`, `net10.0`, `net472`–`net481`) and static analyzers (e.g. Sonar `S6640`).

### 2. Install packages and enable unsafe blocks
1. Ensure the project references both:
   - `AdaskoTheBeAsT.Interop.Unmanaged` (`6.0.0+`)
   - `AdaskoTheBeAsT.Interop.Unmanaged.Generators` (`6.0.0+`, dev-only analyzer, zero runtime deployment)
2. Ensure `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>` is enabled in the declaring `.csproj` (`ATI0019` otherwise).
3. Isolate `#pragma warning disable S6640` (if Sonar is enabled) to the thin `*NativeApi.cs` binding file so domain logic stays safe and pointer-free.

### 3. Declare the `[NativeApi]` binding class
1. Create one top-level (non-nested), non-generic, non-`file`, `sealed partial class <Library>NativeApi` per native DLL (or per conflicting record ABI — see `ATI0012`).
2. Put an explicit calling convention on `[NativeApi(CallingConvention.Cdecl)]` or `[NativeApi(CallingConvention.StdCall)]` (never `CallingConvention.Winapi` — `ATI0002`). Set `SetLastError = true` only when callers inspect `Marshal.GetLastWin32Error()` / `Marshal.GetLastPInvokeError()`.
3. Declare each export as a non-static, non-generic `partial` method with `[NativeExport("symbol")]` (or parameterless `[NativeExport]` when the C# method name matches the export):
   - Use `AlternateNames = [...]` for compiler mangling fallbacks (`_CALC@12`, `CALC`, `calc_`).
   - Use `Optional = true` for version-skewed exports; check the generated `api.Has<Method>` property instead of catching `EntryPointNotFoundException`.
   - If you define a custom `(UnmanagedLibrary)` constructor, call the generated `InitializeNativeExports(library)` inside it.

### 4. Map every string and type to strict raw ABI
Consult `references/type-and-string-mapping.md` and enforce every rule:
- **Strings (input by value):** annotate with `[NativeUtf8]`, `[NativeUtf16]` (2-byte Windows `wchar_t` only — never Linux 4-byte `wchar_t`!), or `[NativeAnsi]` (`CP_ACP`, `Strict = true` default). For 7-bit ASCII or Latin-1, use `NativeByteString.InvokeWithNullTerminatedAscii` / `Latin1`.
- **Strings (output / returned / in-out / fixed struct / BSTR):**
  - Caller-allocated buffer -> `byte*` / `ref byte` / `ref ushort` + `NativeUtf8View.FromNullTerminated` or `NativeByteString.ReadNullTerminated*`.
  - Borrowed `(ptr, len)` UTF-8 slice -> `out nint, out nuint` + `NativeUtf8View.FromPointer`.
  - Library-owned return pointer -> `nint` + `NativeUtf8View.FromTrustedNullTerminated` or `NativeByteString.ReadNullTerminatedAnsi` (never free static DLL buffers).
  - Delphi `var Text: PAnsiChar` -> `ref nint` + `NativeByteString.InvokeWithNullTerminatedAnsi(value, api, static (ptr, _, state) => ...)`.
  - Fixed struct string field -> `unsafe fixed byte _f[N]` (or `fixed ushort`) + `NativeByteString` accessor properties (`WriteNullTerminated*`, `WriteShortStringAscii`, `WriteSpacePaddedAscii`).
  - COM `BSTR` / ANSI `BSTR` -> `nint` / `out nint` + `using var s = ScopedBStr.FromManaged(...)` / `ScopedBStr.Attach(ptr)` (or `ScopedAnsiBStr`).
- **Booleans (`ATI0003`):** replace `bool` with `byte` (`_Bool`/Rust `bool`/`ByteBool`), `short` (`-1`/`0` for VB6 `VARIANT_BOOL`/`WordBool`), or `int` (Win32 `BOOL`/`LongBool`/`LOGICAL*4`), and expose an `[MethodImpl(MethodImplOptions.AggressiveInlining)]` `bool` wrapper on the same `partial` class.
- **Platform C `long`:** use `#if NET CLong / CULong #else int / uint #endif` (by value on method parameters/returns only).
- **Characters (`ATI0001`):** use `byte` (ASCII/UTF-8), `ushort` (UTF-16), or `uint` (UTF-32), never C# `char`.
- **Structs (`ATI0004`, `ATI0005`):** require explicit `[StructLayout(LayoutKind.Sequential)]` (with `Pack = 1` for Delphi `packed record` / `#pragma pack(1)`) or `[StructLayout(LayoutKind.Explicit, Size = ...)]` for unions. Replace `[MarshalAs(ByValTStr/ByValArray)]` with `unsafe fixed` buffers.
- **Arrays & spans (`ATI0015`):** pass `ref T` (`MemoryMarshal.GetReference`) when non-empty, or `T*` when nullable/empty. For Rust `std::slice::from_raw_parts(ptr, 0)`, pass a non-null aligned sentinel address when `length == 0`.
- **Handles (`ATI0015`):** use `nint` in `[NativeExport]` and wrap in `SafeHandle` or `DependentSafeHandle.Create(...)` for parent-child native lifetimes.
- **Callbacks (`ATI0015`):** use `delegate* unmanaged[Cdecl|Stdcall]<...>` (by-value / pointer params only) or `nint` with `[UnmanagedCallersOnly]` (modern .NET) / `UnmanagedLibrary.PinConcreteDelegate` (`.NET Framework`). Pair with `NativeCallbackStatePool<T>`, `NativeCallbackStateSlot<T>` or `NativeCallbackTokenTable<T>`, `NativeCallbackExceptionBoundary` (`Invoke` + `ThrowIfFaulted()`), and `NativeCallbackShutdownCoordinator`.

### 5. Bind safely and guard execution
1. Resolve library paths via `NativeLibraryPathResolver.Resolve(...)`.
2. Bind atomically with `UnmanagedLibrary.LoadAndBind(path, lib => new MyNativeApi(lib))`, or `ProcessPinnedLibrary<MyNativeApi>.GetOrLoad(...)` for runtimes that must never unload (Qt/WebKit, `wasmtime`), or `IsolatedLibrarySet` for stateful legacy DLLs.
3. Wrap legacy C/C++/Delphi/VB6/Fortran calls in zero-allocation `using (NativeExecutionGuard.EnterFrame())` to protect x87/SSE FPU control words and suppress Win32 error dialogs (skip on clean Rust C-ABI sub-microsecond hot paths).
4. For VB6 / OLEAUT32 / Delphi decimal formatting, pin Win32 locale `0x0409` (`en-US`) via `ComAutomationLocaleScope.Enter()` or `ThreadCultureScope`.

### 6. Verify
1. Add unit tests asserting `Unsafe.SizeOf<TStruct>()` and critical `Marshal.OffsetOf<TStruct>()` offsets for every native struct.
2. Build all target frameworks with warnings as errors (`dotnet build -p:TreatWarningsAsErrors=true`) and confirm zero `ATI0001`–`ATI0019` diagnostics.
3. Run unit/integration tests covering string round-trips (empty, null, non-ASCII, boundary lengths), optional exports, callback exception propagation, and teardown.

## Guardrails

- Never suppress `ATI0001`–`ATI0019`; fix the ABI declaration instead.
- Never let a managed exception escape an unmanaged callback into native code — always wrap in `NativeCallbackExceptionBoundary` and call `ThrowIfFaulted()` after the native export returns.
- Never call `Marshal.FreeBSTR` or `FreeLibrary` on DLL-owned static buffers; distinguish borrowed vs. owned pointers explicitly.
- On Delphi/Fortran/VB6 `stdcall` x86 exports, always verify `@N` byte counts to catch missing `ref` modifiers or hidden Fortran string-length `int` parameters.
