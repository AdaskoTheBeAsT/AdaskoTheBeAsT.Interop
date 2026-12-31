# Reference: Complete String & Native Type Mapping Matrix

## 1. String Encoding × Direction Matrix

| Native String Type | Input (by value) | Caller-Allocated Output | Library-Owned Return Pointer | Fixed Struct Field |
| --- | --- | --- | --- | --- |
| **UTF-8 NUL-terminated** (`const char*`) | `[NativeUtf8] string` / `string?` (or `NativeUtf8Input.InvokeWithNullTerminated`) | `byte* buf, int cap` + `NativeUtf8View.FromNullTerminated((nint)buf, cap - 1).ToManagedString(false)` | `nint` + `NativeUtf8View.FromTrustedNullTerminated(ptr).ToStringOrNull(false)` | `fixed byte _f[N]` + `NativeByteString.WriteNullTerminatedUtf8` / `ReadNullTerminatedUtf8` |
| **UTF-8 `(ptr, len)` slice** (Rust/C) | `byte* ptr, nuint len` | `byte* buf, ref nuint len` + `NativeUtf8View.FromPointer(buf, len)` | `out nint ptr, out nuint len` + `NativeUtf8View.FromPointer(ptr, len)` | `nint Ptr; nuint Len;` |
| **UTF-16 NUL-terminated** (Windows `wchar_t*`, `LPCWSTR`, Delphi `PWideChar`) | `[NativeUtf16] string` / `string?` (zero-copy pinned; Windows 2-byte `wchar_t` only!) | `ref ushort buf, int maxChars` + `NativeByteString.ReadNullTerminatedUtf16((ReadOnlySpan<ushort>)buf)` | `nint` + `NativeByteString.ReadNullTerminatedUtf16(new ReadOnlySpan<ushort>((void*)ptr, maxChars))` | `fixed ushort _f[N]` + `WriteNullTerminatedUtf16` / `ReadNullTerminatedUtf16` |
| **Windows ANSI (`CP_ACP`)** (`PAnsiChar`, Win32 `*A`, `ASCIIZ`) | `[NativeAnsi] string` (`Strict = true` default; or `Strict = false`) | `ref byte buf, int cap` + `NativeByteString.ReadNullTerminatedAnsi((ReadOnlySpan<byte>)buf)` | `nint` + `NativeByteString.ReadNullTerminatedAnsi(ptr)` | `fixed byte _f[N]` + `WriteNullTerminatedAnsi` / `ReadNullTerminatedAnsi` |
| **Delphi in/out `var Text: PAnsiChar`** | `ref nint` via `NativeByteString.InvokeWithNullTerminatedAnsi(val, api, static (ptr, _, state) => ...)` | Read updated `ref nint` with `NativeByteString.ReadNullTerminatedAnsi(inOutPtr)` | Same (do not free DLL static buffer) | — |
| **7-bit ASCII** (`0x01..0x7F`) | `nint` via `NativeByteString.InvokeWithNullTerminatedAscii(val, state, static (ptr, len, s) => ...)` | `ref byte` + `NativeByteString.ReadNullTerminatedAscii` | `nint` -> `ReadOnlySpan<byte>` + `ReadNullTerminatedAscii` | `fixed byte _f[N]` + `WriteNullTerminatedAscii` / `ReadNullTerminatedAscii` |
| **ISO-8859-1 (Latin-1)** | `nint` via `NativeByteString.InvokeWithNullTerminatedLatin1` | `ref byte` + `NativeByteString.ReadNullTerminatedLatin1` | `nint` + `NativeByteString.ReadNullTerminatedLatin1(ptr, maxBytes)` | `fixed byte _f[N]` + `WriteNullTerminatedLatin1` / `ReadNullTerminatedLatin1` |
| **Delphi `ShortString` (`String[N]`)** | `ref byte` (`N + 1` bytes) via `WriteShortStringAscii` | `ref byte` (`N + 1` bytes) via `ReadShortStringAscii` | `ReadShortStringAscii` over `N + 1` span | `fixed byte _f[N + 1]` (byte 0 = length) |
| **Fortran `CHARACTER*N`** (space-padded, no NUL) | `ref byte` (+ hidden `int` len if ABI requires) via `WriteSpacePaddedAscii` | `ref byte` (+ hidden `int` len) via `ReadSpacePaddedAscii` | — | `fixed byte _f[N]` + `WriteSpacePaddedAscii` / `ReadSpacePaddedAscii` |
| **COM Unicode `BSTR`** (VB6 `String`, Delphi `WideString`, PowerBASIC `WSTRING`) | `nint` via `using var s = ScopedBStr.FromManaged(val);` | `out nint` -> `using var r = ScopedBStr.Attach(ptr);` | `nint` -> `using var r = ScopedBStr.Attach(ptr);` | `nint` |
| **COM / Delphi ANSI `BSTR`** (`AnsiBStr`, PowerBASIC `STRING`) | `nint` via `using var s = ScopedAnsiBStr.FromManaged(val, strict: true);` | `out nint` -> `using var r = ScopedAnsiBStr.Attach(ptr);` | `nint` -> `using var r = ScopedAnsiBStr.Attach(ptr);` | `nint` |
| **32-bit `VARIANT` buffer / `SAFEARRAY` (`Interop.COM`)** | `ComVariantBuffer.SetBstrString` / `SafeArrayMarshal.CreateOneBasedArray<T>` | `ComVariantBuffer.GetBstrString` + `FreeBstrStrings` | `SafeArrayMarshal.CopyBorrowedBstrArray` / `ConsumeOwnedBstrArray` | 16-byte slot via `ComVariantBuffer` |

### Exact callback parameter orders (do not swap!)

- `NativeUtf8Input.InvokeWithNullTerminated(string? value, TState state, NativeUtf8Callback<TState, TResult> callback)` -> `callback(nint utf8Ptr, int byteLength, TState state)`
- `NativeUtf8Input.InvokeWithNullTerminated(string? first, string? second, TState state, NativeUtf8PairCallback<TState, TResult> callback)` -> `callback(nint ptr1, int len1, nint ptr2, int len2, TState state)`
- `NativeByteString.InvokeWithNullTerminatedAnsi(string? value, TState state, NativeByteStringCallback<TState, TResult> callback, bool strict = true)` -> `callback(nint ansiPtr, int byteLength, TState state)`
- `NativeByteString.InvokeWithNullTerminatedAscii / Latin1(string? value, TState state, NativeByteStringCallback<TState, TResult> callback)` -> `callback(nint ptr, int byteLength, TState state)`
- `NativeByteString.InvokeWithNullTerminatedUtf16(string? value, TState state, NativeUtf16Callback<TState, TResult> callback)` -> `callback(nint utf16Ptr, int charLength, TState state)`

## 2. All Non-String Raw ABI Types

| Category | Supported in `[NativeExport]` | Rejected (and exact replacement) |
| --- | --- | --- |
| **Fixed integers** | `sbyte`, `byte`, `short`, `ushort`, `int`, `uint`, `long`, `ulong` | `Int128`, `UInt128` (`ATI0001`) -> explicit 16-byte sequential struct |
| **Floats** | `float`, `double` | `decimal`, `Half` (`ATI0001`) -> explicit native struct / `ushort` |
| **Pointer-sized ints** | `nint` (`IntPtr`), `nuint` (`UIntPtr`) | — |
| **Platform C `long`** | By-value `CLong`, `CULong` (`.NET 6+`, `#if NET` / `#else int`/`uint`) | `ref CLong` or `CLong` inside structs (`ATI0001`) |
| **Booleans** | `byte` (1 B: `_Bool`, Rust `bool`, `ByteBool`), `short` (2 B: `-1`/`0` for `VARIANT_BOOL`, `WordBool`), `int` (4 B: Win32 `BOOL`, `LongBool`, `LOGICAL*4`) | `bool` (`ATI0003`) -> integer width + inline `bool` wrapper |
| **Characters** | `byte` (ASCII/UTF-8), `ushort` (UTF-16), `uint` (UTF-32) | `char` (`ATI0001`) |
| **Enums & `Guid`** | Any `enum` with supported integer backing type; `System.Guid` | — |
| **Pointers & by-ref** | `void*`, `T*`, `ref`, `out`, `in`, `ref readonly` | `ref` returns (`ATI0001`); `ref`/`out`/`in` on `[NativeUtf8]`/`[NativeUtf16]`/`[NativeAnsi]` (`ATI0017`) |
| **Function pointers** | `delegate* unmanaged[Cdecl]<...>`, `delegate* unmanaged[Stdcall]<...>` (by-value/pointer params only), or `nint` | Managed `Delegate` (`ATI0015`); `ref`/`out` inside `delegate*` (`ATI0001`) |
| **Structs** | Non-generic, non-empty, non-`ref` `[StructLayout(LayoutKind.Sequential)]` (with `Pack = 1` if packed) or `[StructLayout(LayoutKind.Explicit, Size = ...)]`, recursively raw ABI fields (`unsafe fixed` buffers allowed) | `LayoutKind.Auto`, missing `[StructLayout]`, empty, generic, `ref struct`, `Nullable<T>`, `Span<T>`, `DateTime`, `TimeSpan`, `ValueTuple`, reference fields (`ATI0001`, `ATI0004`, `ATI0005`) |
| **Arrays & Handles** | `ref T` (`MemoryMarshal.GetReference`) or `T*`; `nint` wrapped in `SafeHandle` / `DependentSafeHandle.Create(...)` | `T[]`, `Span<T>`, `SafeHandle`, `CriticalHandle`, `HandleRef`, `[MarshalAs]`, `[In]`, `[Out]`, `[MarshalUsing]` (`ATI0015`) |

## 3. Language-Specific ABI Pitfalls

- **C/C++:** Check x86 stdcall `_Name@N` decoration; use `Optional = true` for version skew; use `ProcessPinnedLibrary<T>` for Qt/WebKit/embedded engines that crash on `FreeLibrary`.
- **Delphi/Pascal:** `packed record` requires `Pack = 1`; `Boolean` is `byte`, `WordBool` is `short` (`-1`/`0`), `LongBool` is `int` (`-1`/`0`); `register` convention is not C-ABI; ALWAYS guard with `NativeExecutionGuard.EnterFrame()` (Delphi RTL unmasks x87 exceptions).
- **VB6 / PowerBASIC:** VB6 `Integer` is 16-bit (`short`), `Long` is 32-bit (`int`), `Boolean` is 16-bit `VARIANT_BOOL` (`-1`/`0`), parameters default to `ByRef` (`ref`), `SAFEARRAY` is often **1-based** (`SafeArrayMarshal`), and OLEAUT32 decimal parsing requires Win32 thread locale `0x0409` (`ComAutomationLocaleScope.Enter()`).
- **Fortran:** Scalars pass by `ref` by default; `CHARACTER*N` is space-padded without NUL (`WriteSpacePaddedAscii` / `ReadSpacePaddedAscii`); verify x86 `@N` byte counts for hidden `int` string-length arguments; 2D arrays are column-major (`col * rows + row`); isolate `COMMON` blocks + runtime DLLs (`DFORRT.dll`) with `IsolatedLibrarySet`; reserve `MaxStackSize = 4 * 1024 * 1024`.
- **Rust `extern "C"`:** `bool` MUST be `0` or `1` (any other byte is UB); empty `std::slice::from_raw_parts(ptr, 0)` requires a **non-null aligned pointer**; use `DependentSafeHandle.Create(...)` for borrowed child handles (e.g. `Scanner` -> `Rules`); `NativeExecutionGuard.EnterFrame()` can be skipped on clean Rust hot paths.
