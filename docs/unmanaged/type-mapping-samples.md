# String & Native Type Mapping Cookbook (`[NativeApi]` / `Unmanaged` / `COM`)

> Complete, copy-pasteable C# examples for **every native string encoding and direction** and **every raw ABI type category** supported by `AdaskoTheBeAsT.Interop.Unmanaged`, `AdaskoTheBeAsT.Interop.Unmanaged.Generators`, and `AdaskoTheBeAsT.Interop.COM` across **`.NET 11`**, **`.NET 10`**, and **`.NET Framework 4.7.2–4.8.1`**.

---

## Find your way

- [Part 1 — Complete String Mapping Matrix & Samples](#part-1--complete-string-mapping-matrix--samples)
  - [1.1 Master string encoding × direction decision table](#11-master-string-encoding--direction-decision-table)
  - [1.2 UTF-8 (`const char*` — C, C++, Rust, Linux/macOS)](#12-utf-8-const-char--c-c-rust-linuxmacos)
  - [1.3 UTF-16 (`const wchar_t*` / `LPCWSTR` — Windows C/C++, Delphi 2009+)](#13-utf-16-const-wchar_t--lpcwstr--windows-cc-delphi-2009)
  - [1.4 Windows System ANSI (`CP_ACP` — `PAnsiChar`, Win32 `A` APIs, legacy C/Delphi/VB6)](#14-windows-system-ansi-cp_acp--pansichar-win32-a-apis-legacy-cdelphivb6)
  - [1.5 7-bit ASCII and ISO-8859-1 (Latin-1)](#15-7-bit-ascii-and-iso-8859-1-latin-1)
  - [1.6 Delphi `ShortString` (`String[N]`)](#16-delphi-shortstring-stringn)
  - [1.7 Fortran space-padded `CHARACTER*N` (and hidden length parameters)](#17-fortran-space-padded-charactern-and-hidden-length-parameters)
  - [1.8 COM Unicode `BSTR` (`ScopedBStr`) & ANSI `BSTR` (`ScopedAnsiBStr`)](#18-com-unicode-bstr-scopedbstr--ansi-bstr-scopedansibstr)
  - [1.9 Raw 32-bit `VARIANT` buffers (`ComVariantBuffer`) & `SAFEARRAY` of `BSTR`/`VARIANT` (`SafeArrayMarshal`)](#19-raw-32-bit-variant-buffers-comvariantbuffer--safearray-of-bstrvariant-safearraymarshal)
- [Part 2 — Every Native Type Mapping Sample](#part-2--every-native-type-mapping-sample)
  - [2.1 Fixed-width integers, floats, and pointer-sized integers (`nint`/`nuint`)](#21-fixed-width-integers-floats-and-pointer-sized-integers-nintnuint)
  - [2.2 Platform C `long` / `unsigned long` (`CLong` / `CULong`)](#22-platform-c-long--unsigned-long-clong--culong)
  - [2.3 Booleans of every native width (1-byte, 2-byte, 4-byte)](#23-booleans-of-every-native-width-1-byte-2-byte-4-byte)
  - [2.4 Characters (`byte`, `ushort`, `uint` — never C# `char`)](#24-characters-byte-ushort-uint--never-c-char)
  - [2.5 Enums and `Guid`](#25-enums-and-guid)
  - [2.6 Pointers and by-reference modifiers (`void*`, `T*`, `ref`, `out`, `in`, `ref readonly`)](#26-pointers-and-by-reference-modifiers-void-t-ref-out-in-ref-readonly)
  - [2.7 Structs: `Sequential`, `Pack = 1`, `Explicit` unions, and layout tests](#27-structs-sequential-pack--1-explicit-unions-and-layout-tests)
  - [2.8 Arrays, `Span<T>`, 2D column-major buffers, and empty-span / Rust non-null empty slices](#28-arrays-spant-2d-column-major-buffers-and-empty-span--rust-non-null-empty-slices)
  - [2.9 Opaque native handles (`nint` -> `SafeHandle` / `DependentSafeHandle`)](#29-opaque-native-handles-nint---safehandle--dependentsafehandle)
  - [2.10 Reverse-interop callbacks and function pointers (0 B steady-state pooling)](#210-reverse-interop-callbacks-and-function-pointers-0-b-steady-state-pooling)
  - [2.11 `SetLastError`, `Optional = true` (`Has<Method>`), and `AlternateNames`](#211-setlasterror-optional--true-hasmethod-and-alternatenames)
  - [2.12 Rejected managed types and their exact replacements](#212-rejected-managed-types-and-their-exact-replacements)

---

## Part 1 — Complete String Mapping Matrix & Samples

`[NativeApi]` rejects bare `string`, `StringBuilder`, and `[MarshalAs(...)]` (`ATI0015`) because native libraries disagree on encoding, NUL termination, padding, and ownership. Pick the exact row from the matrix below and copy the corresponding sample.

### 1.1 Master string encoding × direction decision table

| Native String Representation | Input Parameter (by value) | Caller-Allocated Output Buffer | Library-Owned Returned Pointer | Fixed-Size Field Inside a Struct |
| --- | --- | --- | --- | --- |
| **UTF-8 NUL-terminated** (`const char*`) | `[NativeUtf8] string` / `string?` (or `NativeUtf8Input.InvokeWithNullTerminated` / `RentNullTerminated`) | `byte* buf, int cap` (or `ref byte`) + `NativeUtf8View.FromNullTerminated((nint)buf, cap - 1)` | `nint` + `NativeUtf8View.FromTrustedNullTerminated(ptr).ToStringOrNull(throwOnInvalidBytes: false)` | `fixed byte _f[N]` + `NativeByteString.WriteNullTerminatedUtf8` / `ReadNullTerminatedUtf8` |
| **UTF-8 borrowed slice** (`const uint8_t* ptr, size_t len`, Rust/C) | `byte* ptr, nuint len` (pin UTF-8 bytes or `NativeUtf8Input.RentNullTerminated`) | `byte* buf, ref nuint len` + `NativeUtf8View.FromPointer(buf, len)` | `out nint ptr, out nuint len` + `NativeUtf8View.FromPointer(ptr, len).ToManagedString(...)` | `nint Ptr; nuint Len;` + `NativeUtf8View.FromPointer(Ptr, Len)` |
| **UTF-16 NUL-terminated** (Windows `const wchar_t*`, `LPCWSTR`, Delphi 2009+ `PWideChar`) | `[NativeUtf16] string` / `string?` (zero-copy pinned; or `NativeByteString.InvokeWithNullTerminatedUtf16`) | `ref ushort buf, int charCap` (or `ushort*`) + `NativeByteString.ReadNullTerminatedUtf16` | `nint` + `NativeByteString.ReadNullTerminatedUtf16(new ReadOnlySpan<ushort>((void*)ptr, maxChars))` (or `Marshal.PtrToStringUni(ptr)` when trusted) | `fixed ushort _f[N]` + `NativeByteString.WriteNullTerminatedUtf16` / `ReadNullTerminatedUtf16` |
| **Windows ANSI (`CP_ACP`)** (`PAnsiChar`, Win32 `*A`, legacy C/Delphi/VB6 `ASCIIZ`) | `[NativeAnsi] string` (default `Strict = true`; or `[NativeAnsi(Strict = false)]`; or `NativeByteString.InvokeWithNullTerminatedAnsi`) | `ref byte buf, int cap` (or `byte*`) + `NativeByteString.ReadNullTerminatedAnsi` | `nint` + `NativeByteString.ReadNullTerminatedAnsi(ptr)` (do **not** free static DLL buffers!) | `fixed byte _f[N]` + `NativeByteString.WriteNullTerminatedAnsi` / `ReadNullTerminatedAnsi` |
| **In/out `var Text: PAnsiChar`** (Delphi `char**`) | `ref nint` seeded via `NativeByteString.InvokeWithNullTerminatedAnsi` | `ref nint` -> read returned `nint` via `NativeByteString.ReadNullTerminatedAnsi(outPtr)` | Same | — |
| **7-bit ASCII** (`0x01..0x7F`) | `nint` via `NativeByteString.InvokeWithNullTerminatedAscii` | `ref byte buf` + `NativeByteString.ReadNullTerminatedAscii` | `nint` -> `ReadOnlySpan<byte>` + `NativeByteString.ReadNullTerminatedAscii` | `fixed byte _f[N]` + `NativeByteString.WriteNullTerminatedAscii` / `ReadNullTerminatedAscii` |
| **ISO-8859-1 (Latin-1)** (`0x01..0xFF`) | `nint` via `NativeByteString.InvokeWithNullTerminatedLatin1` (or `AllocateNullTerminatedLatin1`) | `ref byte buf` + `NativeByteString.ReadNullTerminatedLatin1` | `nint` + `NativeByteString.ReadNullTerminatedLatin1(ptr, maxBytes)` | `fixed byte _f[N]` + `NativeByteString.WriteNullTerminatedLatin1` / `ReadNullTerminatedLatin1` |
| **Delphi `ShortString` (`String[N]`, `N <= 255`)** | `ref byte` to `N + 1` buffer (`NativeByteString.WriteShortStringAscii`) | `ref byte` to `N + 1` buffer (`NativeByteString.ReadShortStringAscii`) | `nint` -> copy/read `N + 1` span via `ReadShortStringAscii` | `fixed byte _f[N + 1]` (byte 0 = length) + `WriteShortStringAscii` / `ReadShortStringAscii` |
| **Fortran `CHARACTER*N`** (space-padded, no NUL) | `ref byte` (+ hidden `int` length if ABI requires it) via `NativeByteString.WriteSpacePaddedAscii` | `ref byte` (+ hidden `int` length) via `NativeByteString.ReadSpacePaddedAscii` | — | `fixed byte _f[N]` + `WriteSpacePaddedAscii` / `ReadSpacePaddedAscii` |
| **COM Unicode `BSTR`** (VB6 `String`, Delphi `WideString`, PowerBASIC `WSTRING`) | `nint` via `using var s = ScopedBStr.FromManaged(value);` | `out nint` -> `using var r = ScopedBStr.Attach(ptr);` | `nint` -> `using var r = ScopedBStr.Attach(ptr);` | `nint` (caller must honor COM ownership / `SysFreeString`) |
| **COM / Delphi ANSI `BSTR`** (`UnmanagedType.AnsiBStr`, PowerBASIC `STRING`) | `nint` via `using var s = ScopedAnsiBStr.FromManaged(value);` | `out nint` -> `using var r = ScopedAnsiBStr.Attach(ptr);` | `nint` -> `using var r = ScopedAnsiBStr.Attach(ptr);` | `nint` (caller must honor `SysFreeString` ownership) |
| **Raw 32-bit `VARIANT` buffer / `SAFEARRAY` of `BSTR`** (`Interop.COM`) | `ComVariantBuffer.SetBstrString` / `SafeArrayMarshal.CreateOneBasedArray<T>` | `ComVariantBuffer.GetBstrString` + `FreeBstrStrings` | `SafeArrayMarshal.CopyBorrowedBstrArray` / `ConsumeOwnedBstrArray` | 16-byte slot in `byte[]` / `Span<byte>` via `ComVariantBuffer` |

> **Null vs. Empty rule for `[NativeUtf8]`, `[NativeUtf16]`, `[NativeAnsi]`:**
> Passing `null` forwards native pointer `0`; passing `""` forwards a valid pointer to a NUL terminator (`"\0"`); strings containing embedded `\0` (or invalid UTF-16 surrogates for UTF-8, or unmappable characters for strict ANSI) throw **before** invoking native code.

---

### 1.2 UTF-8 (`const char*` — C, C++, Rust, Linux/macOS)

```csharp
using System;
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

[NativeApi(CallingConvention.Cdecl)]
internal sealed unsafe partial class Utf8NativeApi
{
    // 1. Input string (stackalloc <= 256 B, ArrayPool fallback > 256 B; nullable forwards 0).
    [NativeExport("engine_set_option")]
    public partial int SetOption([NativeUtf8] string key, [NativeUtf8] string? value);

    // 2. Compatible same-symbol overload accepting raw pre-encoded UTF-8 bytes (0 B copy).
    [NativeExport("engine_set_option")]
    public partial int SetOptionRaw(byte* keyUtf8, byte* valueUtf8);

    // 3. Caller-allocated UTF-8 output buffer.
    [NativeExport("engine_get_option")]
    public partial int GetOption([NativeUtf8] string key, byte* buffer, int bufferBytes);

    // 4. Library-owned NUL-terminated UTF-8 return pointer (e.g. thread-local last error).
    [NativeExport("engine_last_error")]
    public partial nint GetLastErrorPtr();

    // 5. Borrowed (pointer, length) UTF-8 slice (typical Rust extern "C" output).
    [NativeExport("engine_get_name")]
    public partial int GetNameSlice(nint handle, out nint utf8Ptr, out nuint utf8Length);
}

internal static unsafe class Utf8Examples
{
    public static void Run(Utf8NativeApi api, nint handle)
    {
        // (a) Direct [NativeUtf8] attribute call:
        _ = api.SetOption("mode", "fast");
        _ = api.SetOption("optional_tag", null); // Passes NULL (0) to native code

        // (b) Two-string manual scope (when calling a raw byte* export without [NativeUtf8]):
        _ = NativeUtf8Input.InvokeWithNullTerminated(
            "mode",
            "fast",
            api,
            static (keyPtr, _, valPtr, _, state) => state.SetOptionRaw((byte*)keyPtr, (byte*)valPtr));

        // (c) Caller-allocated bounded output buffer (safe even if native omits NUL on truncation):
        Span<byte> stackBuf = stackalloc byte[256];
        fixed (byte* ptr = stackBuf)
        {
            if (api.GetOption("mode", ptr, stackBuf.Length) != 0)
            {
                string value = NativeUtf8View
                    .FromNullTerminated((nint)ptr, maxScanBytes: stackBuf.Length - 1)
                    .ToManagedString(throwOnInvalidBytes: false);
                Console.WriteLine(value);
            }
        }

        // (d) Library-owned NUL-terminated return pointer:
        nint errPtr = api.GetLastErrorPtr();
        string? error = NativeUtf8View
            .FromTrustedNullTerminated(errPtr)
            .ToStringOrNull(throwOnInvalidBytes: false);

        // (e) Borrowed (ptr, len) slice (distinguishes null vs non-null empty on ==; SequenceEqual compares bytes):
        if (api.GetNameSlice(handle, out nint namePtr, out nuint nameLen) == 0)
        {
            var view = NativeUtf8View.FromPointer(namePtr, nameLen);
            string name = view.ToManagedString(throwOnInvalidBytes: false);
            Console.WriteLine($"{name} (err={error})");
        }

        // (f) Long-lived heap-allocated NUL-terminated UTF-8 buffer (when native retains pointer beyond call):
        using UnmanagedScratchBuffer persistent = NativeUtf8Input.AllocateNullTerminated("/etc/engine.conf");
        _ = persistent.Pointer;
    }
}
```

---

### 1.3 UTF-16 (`const wchar_t*` / `LPCWSTR` — Windows C/C++, Delphi 2009+)

> **Platform warning:** `wchar_t` is 2-byte UTF-16 on **Windows**, and 4-byte UTF-32 on **Linux/macOS**. Only use `[NativeUtf16]` for APIs whose ABI is explicitly 2-byte UTF-16 (`LPCWSTR`, `char16_t*`, Windows `wchar_t*`, Delphi `PWideChar`).

```csharp
using System;
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

[NativeApi(CallingConvention.StdCall)]
internal sealed partial class Utf16NativeApi
{
    // Zero-copy pinned managed string pointer (validates no embedded '\0').
    [NativeExport("OpenProjectW")]
    public partial nint OpenProject([NativeUtf16] string path);

    // Caller-allocated UTF-16 output buffer (length in UTF-16 code units).
    [NativeExport("GetProjectTitleW")]
    public partial int GetProjectTitle(nint handle, ref ushort buffer, int maxChars);

    // Library-owned UTF-16 return pointer.
    [NativeExport("GetVersionStringW")]
    public partial nint GetVersionPtr();
}

internal static unsafe class Utf16Examples
{
    public static string ReadTitle(Utf16NativeApi api, string path)
    {
        nint handle = api.OpenProject(path);

        // Caller-allocated UTF-16 buffer via stackalloc ushort[]:
        Span<ushort> buf = stackalloc ushort[260];
        _ = api.GetProjectTitle(handle, ref MemoryMarshal.GetReference(buf), buf.Length);
        string title = NativeByteString.ReadNullTerminatedUtf16((ReadOnlySpan<ushort>)buf);

        // Bounded read from library-owned UTF-16 pointer (or Marshal.PtrToStringUni(versionPtr) for trusted NUL-terminated):
        nint versionPtr = api.GetVersionPtr();
        string version = versionPtr != 0
            ? NativeByteString.ReadNullTerminatedUtf16(new ReadOnlySpan<ushort>((void*)versionPtr, 128))
            : string.Empty;

        return $"{title} ({version})";
    }
}
```

---

### 1.4 Windows System ANSI (`CP_ACP` — `PAnsiChar`, Win32 `A` APIs, legacy C/Delphi/VB6)

```csharp
using System;
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

[NativeApi(CallingConvention.StdCall)]
internal sealed partial class AnsiNativeApi
{
    // Strict CP_ACP input (default Strict = true rejects silent '?' best-fit replacement).
    [NativeExport("LoadCatalogA")]
    public partial int LoadCatalog([NativeAnsi] string directoryPath);

    // Non-strict CP_ACP input (only when legacy best-fit substitution is intentionally required).
    [NativeExport("WriteLegacyNoteA")]
    public partial int WriteLegacyNote([NativeAnsi(Strict = false)] string note);

    // Caller-allocated ANSI output buffer.
    [NativeExport("GetLastMessageA")]
    public partial int GetLastMessage(ref byte buffer, int bufferBytes);

    // Delphi `var Text: PAnsiChar` (in/out pointer-to-pointer).
    [NativeExport("TransformText")]
    public partial int TransformText(ref nint ansiTextPtr);
}

internal static class AnsiExamples
{
    public static (int Status, string Output) Run(AnsiNativeApi api, string request)
    {
        _ = api.LoadCatalog(@"C:\Data\Catalog");

        // Caller-allocated ANSI output buffer:
        Span<byte> msgBuf = stackalloc byte[256];
        _ = api.GetLastMessage(ref MemoryMarshal.GetReference(msgBuf), msgBuf.Length);
        string lastMsg = NativeByteString.ReadNullTerminatedAnsi((ReadOnlySpan<byte>)msgBuf);
        _ = lastMsg;

        // Delphi `var Text: PAnsiChar` in/out pattern (note exact parameter order: value, state, callback):
        return NativeByteString.InvokeWithNullTerminatedAnsi(
            request,
            api,
            static (nativeInputPtr, _, state) =>
            {
                nint inOutPtr = nativeInputPtr;
                int code = state.TransformText(ref inOutPtr);
                // Read returned DLL-owned static buffer; do NOT free it unless the DLL documents caller ownership.
                string response = inOutPtr != 0
                    ? NativeByteString.ReadNullTerminatedAnsi(inOutPtr)
                    : string.Empty;
                return (code, response);
            });
    }
}
```

---

### 1.5 7-bit ASCII and ISO-8859-1 (Latin-1)

Use ASCII or Latin-1 helpers when the native protocol specifies fixed single-byte encoding independent of the machine's Windows `CP_ACP`:

```csharp
using System;
using AdaskoTheBeAsT.Interop.Unmanaged;

internal static class AsciiAndLatin1Examples
{
    public static int SendAscii(Func<nint, int, int> nativeSend, string token) =>
        NativeByteString.InvokeWithNullTerminatedAscii(
            token,
            nativeSend,
            static (ptr, byteLen, fn) => fn(ptr, byteLen));

    public static int SendLatin1(Func<nint, int, int> nativeSend, string label) =>
        NativeByteString.InvokeWithNullTerminatedLatin1(
            label,
            nativeSend,
            static (ptr, byteLen, fn) => fn(ptr, byteLen));

    public static string RoundTripFixedBuffer(string input)
    {
        Span<byte> fixedField = stackalloc byte[64];
        _ = NativeByteString.WriteNullTerminatedLatin1(input, fixedField, truncate: false);
        return NativeByteString.ReadNullTerminatedLatin1((ReadOnlySpan<byte>)fixedField);
    }
}
```

---

### 1.6 Delphi `ShortString` (`String[N]`)

Delphi `String[N]` (`N <= 255`) occupies **`N + 1` bytes**: byte `0` stores the length (`0..N`), followed by `N` character bytes (no NUL terminator):

```csharp
using System;
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal unsafe struct DelphiProductRecord
{
    public int Id;
    private fixed byte _sku[17]; // Delphi `Sku: String[16];` -> 1 length byte + 16 payload bytes

    public string Sku
    {
        get
        {
            fixed (byte* ptr = _sku)
            {
                return NativeByteString.ReadShortStringAscii(new ReadOnlySpan<byte>(ptr, 17));
            }
        }
        set
        {
            fixed (byte* ptr = _sku)
            {
                NativeByteString.WriteShortStringAscii(value ?? string.Empty, new Span<byte>(ptr, 17));
            }
        }
    }
}
```

---

### 1.7 Fortran space-padded `CHARACTER*N` (and hidden length parameters)

Fortran `CHARACTER*N` strings are **right-padded with ASCII spaces (`0x20`) and have no NUL terminator**. Depending on the Fortran compiler and calling convention, the ABI may also pass a hidden `int` (or `nint` on LP64) length argument per `CHARACTER` parameter:

```csharp
using System;
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

[NativeApi(CallingConvention.StdCall)]
internal sealed partial class FortranStringNativeApi
{
    // Variant A: Compaq/Intel Visual Fortran STDCALL with hidden length immediately following each CHARACTER arg
    // (confirm with `dumpbin /exports`: `_LOOKUP@16` = 4 bytes ptr + 4 bytes len + 4 bytes ptr + 4 bytes len).
    [NativeExport("_LOOKUP@16", AlternateNames = ["LOOKUP"])]
    public partial int LookupWithHiddenLengths(
        ref byte inputCode16,
        int inputCodeLength,
        ref byte outputDesc64,
        int outputDescLength);

    // Variant B: Fortran wrapper with fixed-width buffers and NO hidden lengths (`_LOOKUP_FIXED@8`).
    [NativeExport("_LOOKUP_FIXED@8")]
    public partial int LookupFixed(ref byte inputCode16, ref byte outputDesc64);
}

internal static class FortranStringExamples
{
    public static string Lookup(FortranStringNativeApi api, string code)
    {
        Span<byte> inBuf = stackalloc byte[16];
        Span<byte> outBuf = stackalloc byte[64];
        NativeByteString.WriteSpacePaddedAscii(code, inBuf);
        outBuf.Fill((byte)' ');

        using (NativeExecutionGuard.EnterFrame())
        {
            _ = api.LookupWithHiddenLengths(
                ref MemoryMarshal.GetReference(inBuf),
                inBuf.Length,
                ref MemoryMarshal.GetReference(outBuf),
                outBuf.Length);
        }

        // Trims trailing ASCII spaces cleanly.
        return NativeByteString.ReadSpacePaddedAscii((ReadOnlySpan<byte>)outBuf);
    }
}
```

---

### 1.8 COM Unicode `BSTR` (`ScopedBStr`) & ANSI `BSTR` (`ScopedAnsiBStr`)

Never use `[MarshalAs(UnmanagedType.BStr)]` or `[MarshalAs(UnmanagedType.AnsiBStr)]` inside `[NativeApi]`. Declare `nint` / `ref nint` / `out nint` and wrap every owned pointer in `ScopedBStr` or `ScopedAnsiBStr` so `SysFreeString` runs deterministically even on exceptions:

```csharp
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

[NativeApi(CallingConvention.StdCall)]
internal sealed partial class BstrNativeApi
{
    // Unicode BSTR (VB6 String, Delphi WideString, PowerBASIC WSTRING, OLE Automation).
    [NativeExport("EvaluateXmlW")]
    public partial nint EvaluateXml(nint inputBstr);

    // ANSI BSTR (PowerBASIC dynamic STRING, legacy Delphi/COM UnmanagedType.AnsiBStr).
    [NativeExport("EvaluateLegacyA")]
    public partial int EvaluateLegacy(nint inputAnsiBstr, out nint outputAnsiBstr);
}

internal static class BstrExamples
{
    public static string CallUnicodeBstr(BstrNativeApi api, string xml)
    {
        using var input = ScopedBStr.FromManaged(xml);
        using var output = ScopedBStr.Attach(api.EvaluateXml(input.Pointer));
        return output.ToManagedString() ?? string.Empty;
    }

    public static (int Status, string Result) CallAnsiBstr(BstrNativeApi api, string payload)
    {
        using var input = ScopedAnsiBStr.FromManaged(payload, strict: true);
        int status = api.EvaluateLegacy(input.Pointer, out nint rawOutput);
        using var output = ScopedAnsiBStr.Attach(rawOutput);
        return (status, output.ToManagedString() ?? string.Empty);
    }
}
```

---

### 1.9 Raw 32-bit `VARIANT` buffers (`ComVariantBuffer`) & `SAFEARRAY` of `BSTR`/`VARIANT` (`SafeArrayMarshal`)

When legacy 32-bit COM / VB6 / Delphi DLLs exchange packed arrays of 16-byte `VARIANT` slots or `SAFEARRAY*` pointers (including 1-based VB6 arrays or Borland Delphi arrays omitting `FADF_HAVEVARTYPE`), use `ComVariantBuffer` and `SafeArrayMarshal` from `AdaskoTheBeAsT.Interop.COM`:

```csharp
using System;
using AdaskoTheBeAsT.Interop.COM;

internal static class ComStringContainerExamples
{
    public static string ReadAndWriteVariantSlot()
    {
        // 4 x 16-byte 32-bit VARIANT slots
        byte[] variantArray = new byte[4 * ComVariantBuffer.Variant32ByteSize];
        try
        {
            ComVariantBuffer.SetDouble(variantArray, index: 0, value: 42.5);
            ComVariantBuffer.SetBstrString(variantArray, index: 1, value: "Unit-A1");
            return ComVariantBuffer.GetBstrString(variantArray, index: 1);
        }
        finally
        {
            // Deterministically frees every VT_BSTR slot in the raw buffer.
            ComVariantBuffer.FreeBstrStrings(variantArray);
        }
    }

    public static (string?[] Borrowed, string?[] Owned, Array OneBased) HandleSafeArrays(
        IntPtr borrowedBstrSafeArray,
        IntPtr ownedBstrSafeArray)
    {
        // Borrowed SAFEARRAY* (callee owns memory — do NOT destroy):
        string?[] borrowed = SafeArrayMarshal.CopyBorrowedBstrArray(borrowedBstrSafeArray);

        // Caller-owned SAFEARRAY* (reads and destroys via SafeArrayDestroy in finally):
        string?[] owned = SafeArrayMarshal.ConsumeOwnedBstrArray(ownedBstrSafeArray);

        // Create a VB6-style 1-based array to pass to a COM method expecting LBound == 1:
        Array oneBased = SafeArrayMarshal.CreateOneBasedArray<string>(["First", "Second"]);
        return (borrowed, owned, oneBased);
    }
}
```

---

## Part 2 — Every Native Type Mapping Sample

### 2.1 Fixed-width integers, floats, and pointer-sized integers (`nint`/`nuint`)

| Native C / C++ / Rust / Delphi / VB6 / Fortran | C# `[NativeExport]` Type | Width |
| --- | --- | --- |
| `int8_t`, `signed char`, Rust `i8`, Delphi `ShortInt` | `sbyte` | 1 B |
| `uint8_t`, `unsigned char`, Rust `u8`, Delphi/VB6 `Byte` | `byte` | 1 B |
| `int16_t`, `short`, Rust `i16`, Delphi `SmallInt`, VB6 `Integer`, Fortran `INTEGER*2` | `short` | 2 B |
| `uint16_t`, `unsigned short`, `WORD`, Rust `u16`, Delphi `Word` | `ushort` | 2 B |
| `int32_t`, `int`, `LONG` (Win32), Rust `i32`, Delphi `Integer`, VB6 `Long`, Fortran `INTEGER*4` | `int` | 4 B |
| `uint32_t`, `unsigned int`, `DWORD`, Rust `u32`, Delphi `Cardinal` | `uint` | 4 B |
| `int64_t`, `long long`, Rust `i64`, Delphi `Int64`, Fortran `INTEGER*8` | `long` | 8 B |
| `uint64_t`, `unsigned long long`, Rust `u64`, Delphi `UInt64` | `ulong` | 8 B |
| `float`, Rust `f32`, Delphi/VB6 `Single`, Fortran `REAL*4` | `float` | 4 B |
| `double`, Rust `f64`, Delphi/VB6 `Double`, Fortran `REAL*8` / `DOUBLE PRECISION` | `double` | 8 B |
| `intptr_t`, `ptrdiff_t`, `ssize_t`, `HANDLE`, `void*`, Rust `isize` | `nint` (`IntPtr`) | 4 B (x86) / 8 B (x64/ARM64) |
| `uintptr_t`, `size_t`, Rust `usize` | `nuint` (`UIntPtr`) | 4 B (x86) / 8 B (x64/ARM64) |

```csharp
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

[NativeApi(CallingConvention.Cdecl)]
internal sealed partial class PrimitivesNativeApi
{
    [NativeExport("calc_primitives")]
    public partial double Compute(
        sbyte i8,
        byte u8,
        short i16,
        ushort u16,
        int i32,
        uint u32,
        long i64,
        ulong u64,
        float f32,
        double f64,
        nint signedPtr,
        nuint byteCount);
}
```

---

### 2.2 Platform C `long` / `unsigned long` (`CLong` / `CULong`)

On Windows (LLP64), C `long` is **32-bit**; on 64-bit Linux/macOS (LP64), C `long` is **64-bit**. `CLong` and `CULong` are supported **by value** on parameters, return values, and `delegate*` signatures on `.NET 6+` (not `ref CLong` and not inside structs). Multi-target with `#if NET`:

```csharp
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

[NativeApi(CallingConvention.Cdecl)]
internal sealed partial class PlatformLongNativeApi
{
    [NativeExport("engine_get_bytes")]
#if NET
    public partial CLong GetBytes(nint handle, CULong flags, out nint dataPtr);
#else
    public partial int GetBytes(nint handle, uint flags, out nint dataPtr);
#endif
}
```

---

### 2.3 Booleans of every native width (1-byte, 2-byte, 4-byte)

`bool` is intentionally rejected (`ATI0003`). Declare the private `[NativeExport]` with the exact native integer width and expose a clean `bool` wrapper on the same `partial` class:

```csharp
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

[NativeApi(CallingConvention.Cdecl)]
internal sealed partial class BooleanWidthsNativeApi
{
    // 1-byte: C99 _Bool, C++ bool, Rust bool (MUST be strictly 0 or 1!), Delphi Boolean/ByteBool
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool SetC99Flag(nint handle, bool enabled) =>
        SetC99FlagNative(handle, enabled ? (byte)1 : (byte)0) != 0;

    [NativeExport("set_c99_flag")]
    private partial byte SetC99FlagNative(nint handle, byte enabled);

    // 2-byte: COM/VB6 VARIANT_BOOL, Delphi WordBool (-1 == True, 0 == False)
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool SetVariantFlag(nint handle, bool enabled) =>
        SetVariantFlagNative(handle, enabled ? (short)-1 : (short)0) != 0;

    [NativeExport("set_variant_flag", CallingConvention = CallingConvention.StdCall)]
    private partial short SetVariantFlagNative(nint handle, short enabled);

    // 4-byte: Win32 BOOL, Delphi LongBool, Fortran LOGICAL*4
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool SetWin32Flag(nint handle, bool enabled) =>
        SetWin32FlagNative(handle, enabled ? 1 : 0) != 0;

    [NativeExport("set_win32_flag", CallingConvention = CallingConvention.StdCall)]
    private partial int SetWin32FlagNative(nint handle, int enabled);
}
```

---

### 2.4 Characters (`byte`, `ushort`, `uint` — never C# `char`)

C# `char` is rejected (`ATI0001`) because classic P/Invoke silently narrowed `char` to ANSI `byte` unless `CharSet.Unicode` was set. Map characters explicitly by code-unit width:

```csharp
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

[NativeApi(CallingConvention.Cdecl)]
internal sealed partial class CharCodeUnitNativeApi
{
    [NativeExport("classify_ascii")]
    public partial int ClassifyAscii(byte ch);          // C `char` (1 byte)

    [NativeExport("classify_utf16")]
    public partial int ClassifyUtf16(ushort codeUnit);  // Windows `wchar_t` / `char16_t` (2 bytes)

    [NativeExport("classify_utf32")]
    public partial int ClassifyUtf32(uint codePoint);   // Linux/macOS `wchar_t` / `char32_t` / Rust `char` (4 bytes)
}
```

---

### 2.5 Enums and `Guid`

Any `enum` whose underlying type is a supported integer primitive (`sbyte`, `byte`, `short`, `ushort`, `int`, `uint`, `long`, `ulong`) and `System.Guid` (verified `LayoutKind.Sequential`, 16 bytes) are supported directly:

```csharp
using System;
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

internal enum EngineStatus : int
{
    Ok = 0,
    InvalidArgument = 1,
    BufferTooSmall = 2,
}

[NativeApi(CallingConvention.Cdecl)]
internal sealed partial class EnumAndGuidNativeApi
{
    [NativeExport("engine_lookup_by_id")]
    public partial EngineStatus LookupById(in Guid id, out Guid resolvedId);
}
```

---

### 2.6 Pointers and by-reference modifiers (`void*`, `T*`, `ref`, `out`, `in`, `ref readonly`)

```csharp
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

[NativeApi(CallingConvention.Cdecl)]
internal sealed unsafe partial class PointerAndByRefNativeApi
{
    [NativeExport("engine_transform")]
    public partial int Transform(
        in NativeVector3 input,            // const Vector3* (read-only by-ref)
        ref readonly NativeVector3 offset, // const Vector3* (C# 12+ ref readonly)
        ref NativeVector3 accumulator,     // Vector3* (in/out)
        out NativeVector3 result);         // Vector3* (out)

    // Use pointer T* / void* when NULL is a valid optional argument.
    [NativeExport("engine_copy_raw")]
    public partial nuint CopyRaw(void* destination, void* source, nuint byteLength);
}

[StructLayout(LayoutKind.Sequential)]
internal struct NativeVector3
{
    public double X;
    public double Y;
    public double Z;
}
```

---

### 2.7 Structs: `Sequential`, `Pack = 1`, `Explicit` unions, and layout tests

Every struct crossing `[NativeExport]` must be non-generic, non-empty, non-`ref`, have explicit `[StructLayout(LayoutKind.Sequential)]` or `[StructLayout(LayoutKind.Explicit)]`, and contain only supported raw ABI fields (`ATI0004`, `ATI0005`):

```csharp
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

// 1. Standard C struct (natural alignment):
[StructLayout(LayoutKind.Sequential)]
internal struct NativeRange
{
    public int Start;
    public int Length;
    public double Scale;
}

// 2. Packed record (Delphi `packed record`, C `#pragma pack(push, 1)`):
[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal unsafe struct PackedSensorRecord
{
    public byte Enabled;             // 1-byte boolean
    public double Pressure;          // Offset 1 (would be 8 without Pack = 1!)
    public fixed double Curve[8];    // 64 bytes inline (replaces [MarshalAs(ByValArray)])
    private fixed byte _tag[32];     // 32 bytes inline (replaces [MarshalAs(ByValTStr)])

    public string Tag
    {
        get
        {
            fixed (byte* p = _tag)
            {
                return NativeByteString.ReadNullTerminatedAnsi(new ReadOnlySpan<byte>(p, 32));
            }
        }
        set
        {
            fixed (byte* p = _tag)
            {
                NativeByteString.WriteNullTerminatedAnsi(value ?? string.Empty, new Span<byte>(p, 32));
            }
        }
    }
}

// 3. C union / Delphi variant record / sparse large struct:
[StructLayout(LayoutKind.Explicit, Size = 16)]
internal struct NativeTaggedValue
{
    [FieldOffset(0)]
    public int Kind;

    [FieldOffset(8)]
    public long Int64Value;

    [FieldOffset(8)]
    public double DoubleValue;

    [FieldOffset(8)]
    public nint PointerValue;
}

// 4. Mandatory layout unit test (catch packing/offset regressions at build/test time):
internal static class StructLayoutChecks
{
    public static void AssertLayouts()
    {
        if (Unsafe.SizeOf<PackedSensorRecord>() != 1 + 8 + 64 + 32)
        {
            throw new InvalidOperationException("PackedSensorRecord size mismatch.");
        }

        if (Marshal.OffsetOf<PackedSensorRecord>(nameof(PackedSensorRecord.Pressure)) != 1)
        {
            throw new InvalidOperationException("PackedSensorRecord.Pressure offset mismatch.");
        }

        if (Unsafe.SizeOf<NativeTaggedValue>() != 16)
        {
            throw new InvalidOperationException("NativeTaggedValue union size mismatch.");
        }
    }
}
```

---

### 2.8 Arrays, `Span<T>`, 2D column-major buffers, and empty-span / Rust non-null empty slices

Managed arrays (`byte[]`, `double[]`) and `Span<T>` are rejected (`ATI0015` / `ATI0001`). Pass `ref T` (when non-empty) or `T*` (when nullable or empty):

```csharp
using System;
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

[NativeApi(CallingConvention.Cdecl)]
internal sealed unsafe partial class BufferNativeApi
{
    [NativeExport("sum_doubles")]
    public partial double SumDoubles(ref double firstElement, int count);

    [NativeExport("rust_scan_bytes")]
    public partial int ScanBytes(byte* data, nuint length);
}

internal static unsafe class BufferExamples
{
    public static double Sum(BufferNativeApi api, ReadOnlySpan<double> values)
    {
        if (values.IsEmpty)
        {
            return 0.0;
        }

        // Works for stackalloc, arrays, or sliced Span<double> with zero copy:
        return api.SumDoubles(ref MemoryMarshal.GetReference(values), values.Length);
    }

    public static int ScanRustSlice(BufferNativeApi api, ReadOnlySpan<byte> payload)
    {
        // Rust std::slice::from_raw_parts(ptr, 0) requires a NON-NULL aligned pointer even when length == 0!
        if (payload.IsEmpty)
        {
            byte nonNullSentinel = 0;
            return api.ScanBytes(&nonNullSentinel, 0);
        }

        fixed (byte* ptr = payload)
        {
            return api.ScanBytes(ptr, (nuint)payload.Length);
        }
    }

    // Fortran 2D column-major matrix indexing: A(row, col) -> index = col * rowCount + row (0-based).
    public static int ColumnMajorIndex(int row, int col, int rowCount) => (col * rowCount) + row;
}
```

---

### 2.9 Opaque native handles (`nint` -> `SafeHandle` / `DependentSafeHandle`)

`SafeHandle` is rejected directly in `[NativeExport]` (`ATI0015`). Keep `[NativeExport]` raw (`nint` / `out nint`) and wrap handles in `SafeHandle` (for root objects) and **`DependentSafeHandle`** (for child objects borrowing a parent — guaranteeing child release always completes before parent disposal/finalization):

```csharp
using System;
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

[NativeApi(CallingConvention.Cdecl)]
internal sealed partial class HandleNativeApi
{
    [NativeExport("rules_compile")]
    public partial int CompileRules([NativeUtf8] string source, out nint rulesHandle);

    [NativeExport("rules_destroy")]
    public partial void DestroyRules(nint rulesHandle);

    [NativeExport("scanner_create")]
    public partial int CreateScanner(nint rulesHandle, out nint scannerHandle);

    [NativeExport("scanner_destroy")]
    public partial void DestroyScanner(nint scannerHandle);
}

internal sealed class RulesSafeHandle : SafeHandle
{
    private readonly HandleNativeApi _api;

    public RulesSafeHandle(HandleNativeApi api, nint handle)
        : base(IntPtr.Zero, ownsHandle: true)
    {
        _api = api;
        SetHandle(handle);
    }

    public override bool IsInvalid => handle == IntPtr.Zero;

    protected override bool ReleaseHandle()
    {
        _api.DestroyRules(handle);
        return true;
    }
}

// DependentSafeHandle acquires a reference on parentRules before native creation, unwinds on failure,
// keeps api alive through teardown, and releases parentRules only AFTER ReleaseChildHandle runs.
internal sealed class ScannerSafeHandle : DependentSafeHandle
{
    private readonly HandleNativeApi _api;

    private ScannerSafeHandle(HandleNativeApi api)
    {
        _api = api;
    }

    public static ScannerSafeHandle CreateForRules(HandleNativeApi api, RulesSafeHandle parentRules) =>
        DependentSafeHandle.Create(
            parent: parentRules,
            apiKeepAlive: api,
            createChildHandle: parentRaw =>
            {
                int rc = api.CreateScanner(parentRaw, out nint scannerRaw);
                return rc == 0 ? scannerRaw : 0;
            },
            destroyChildHandle: api.DestroyScanner,
            createWrapper: () => new ScannerSafeHandle(api));

    protected override bool ReleaseChildHandle()
    {
        _api.DestroyScanner(handle);
        return true;
    }
}
```

---

### 2.10 Reverse-interop callbacks and function pointers (0 B steady-state pooling)

Managed `Delegate` parameters are rejected (`ATI0015`). Declare `delegate* unmanaged[Cdecl|Stdcall]<...>` (note: parameters inside `delegate*` must be by-value or pointer `T*`, never `ref`/`out`) or `nint`.

- **Modern .NET (`net10.0+`):** use `[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]` (or `CallConvStdcall`).
- **`.NET Framework` (`net472–net481`):** pin a single static concrete `[UnmanagedFunctionPointer]` delegate with `UnmanagedLibrary.PinConcreteDelegate`.
- **Always catch managed exceptions before returning to native code** via `NativeCallbackExceptionBoundary`, pass per-call state via `NativeCallbackStatePool<T>` + `NativeCallbackStateSlot<T>` (same-thread callbacks) or `NativeCallbackTokenTable<T>` (callbacks receiving a `void* userData` token, even across native threads), and coordinate async teardown with `NativeCallbackShutdownCoordinator`:

```csharp
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

[NativeApi(CallingConvention.Cdecl)]
internal sealed unsafe partial class CallbackNativeApi
{
    [NativeExport("engine_iterate")]
    public partial int Iterate(
        nint handle,
        delegate* unmanaged[Cdecl]<byte*, nuint, nint, void> onItem,
        nint userData);
}

internal sealed class CollectState
{
    public List<string>? Items { get; set; }
    public NativeCallbackExceptionBoundary Boundary { get; } = new();

    public void Reset()
    {
        Items = null;
        Boundary.Reset();
    }
}

internal static unsafe class CallbackExample
{
    private static readonly NativeCallbackTokenTable<CollectState> Tokens = new();

    public static List<string> CollectAll(CallbackNativeApi api, nint handle)
    {
        var results = new List<string>();
        using var poolLease = NativeCallbackStatePool<CollectState>.RentLease(static s => s.Reset());
        poolLease.State.Items = results;

        var token = Tokens.Register(poolLease.State);
        try
        {
            api.Iterate(handle, &OnItemNative, token.ToIntPtr());
        }
        finally
        {
            Tokens.Release(token);
        }

        // Re-throw any managed exception captured inside the native callback cleanly on the managed stack.
        poolLease.State.Boundary.ThrowIfFaulted();
        return results;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnItemNative(byte* utf8Ptr, nuint length, nint rawToken)
    {
        var token = NativeCallbackToken.FromIntPtr(rawToken);
        if (!Tokens.TryEnterCallback(token, out var cbLease))
        {
            return;
        }

        using (cbLease)
        {
            cbLease.State.Boundary.Invoke(
                (Ptr: (nint)utf8Ptr, Len: length, State: cbLease.State),
                static ctx =>
                {
                    string item = NativeUtf8View
                        .FromPointer(ctx.Ptr, ctx.Len)
                        .ToManagedString(throwOnInvalidBytes: false);
                    ctx.State.Items?.Add(item);
                });
        }
    }
}
```

---

### 2.11 `SetLastError`, `Optional = true` (`Has<Method>`), and `AlternateNames`

```csharp
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

[NativeApi(CallingConvention.StdCall, SetLastError = true)]
internal sealed partial class VersionedNativeApi
{
    // Defaults export name to C# method name ("OpenSession"); captures Win32 GetLastError / POSIX errno.
    [NativeExport]
    public partial nint OpenSession([NativeUtf16] string name);

    // Tries primary name, then each AlternateName in order.
    [NativeExport("engine_compute_v2", AlternateNames = ["ENGINE_COMPUTE_V2", "_engine_compute_v2@16"])]
    public partial int Compute(double a, double b);

    // Optional capability: emits `public bool HasGetMetrics { get; }` and throws EntryPointNotFoundException if absent.
    [NativeExport("engine_get_metrics", Optional = true, SetLastError = false)]
    public partial int GetMetrics(out long totalCalls);
}
```

Read the captured OS error immediately after calling a `SetLastError = true` export via `Marshal.GetLastWin32Error()` (all TFMs) or `Marshal.GetLastPInvokeError()` (`.NET 6+`).

---

### 2.12 Rejected managed types and their exact replacements

| Rejected Type / Attribute | Diagnostic | Exact Raw-ABI Replacement |
| --- | --- | --- |
| `bool` | `ATI0003` | `byte` (1 B), `short` (2 B, `-1`/`0`), or `int` (4 B) + inline `bool` wrapper method |
| `char` | `ATI0001` | `byte` (ASCII/UTF-8), `ushort` (UTF-16), or `uint` (UTF-32) |
| Bare `string` / `StringBuilder` | `ATI0015` | Input: `[NativeUtf8]` / `[NativeUtf16]` / `[NativeAnsi]` `string`; Output: `byte*` / `ref byte` / `ref ushort` + `NativeUtf8View` / `NativeByteString`; Return: `nint` |
| `[MarshalAs]`, `[In]`, `[Out]`, `[MarshalUsing]` | `ATI0015` | Remove attribute; use explicit raw ABI types, `unsafe fixed` buffers, `ScopedBStr` / `ScopedAnsiBStr` |
| `T[]`, `Span<T>`, `ReadOnlySpan<T>` | `ATI0015` / `ATI0001` | `ref T` (`MemoryMarshal.GetReference`) or `T*` + explicit length parameter |
| `Delegate` (`Action`, `Func`, custom delegate) | `ATI0015` | `delegate* unmanaged[Cdecl\|Stdcall]<...>` or `nint` (`[UnmanagedCallersOnly]` / `PinConcreteDelegate`) |
| `SafeHandle`, `CriticalHandle`, `HandleRef` | `ATI0015` | `nint` in `[NativeExport]`, wrapped in `SafeHandle` / `DependentSafeHandle` at the managed boundary |
| `decimal`, `Half`, `Int128`, `UInt128`, `DateTime`, `TimeSpan`, `ValueTuple`, `Nullable<T>` | `ATI0001` / `ATI0005` | Explicit native struct (e.g. Win32 `SYSTEMTIME`, `FILETIME`, `DECIMAL`, `CY`, or `long` epoch/ticks) |
| `ref CLong` or `CLong` inside a struct | `ATI0001` | By-value `CLong`/`CULong` on method parameters/returns; or explicit platform struct |
| `ref` return or `__arglist` | `ATI0001` | Return `T*` / `nint`; use explicit fixed-arity overloads |
| `LayoutKind.Auto` / missing `[StructLayout]` / empty / generic / `ref struct` | `ATI0005` | Non-empty, non-generic `[StructLayout(LayoutKind.Sequential)]` (or `Pack = 1`) / `[StructLayout(LayoutKind.Explicit, Size = ...)]` |
| Struct containing `string`, `T[]`, or class field | `ATI0004` | `unsafe fixed byte _buf[N];` (or `nint`) + `NativeByteString` accessor properties |
| Conflicting string attributes or `[NativeUtf8]` on `ref string` | `ATI0017` | Single string attribute on by-value `string` only; use `ref nint` or `ref byte` for in/out strings |

---

## See also

- [Source Generator & Native ABI Guide](generators.md) — setup, technology lessons (C/C++, Delphi, VB6/PowerBASIC, Fortran, Rust), migration checklist, and `ATI0001`–`ATI0019`
- [Windows Nano Server 2025 Cooperation Guide](../nanoserver.md) — end-to-end Nano Server + COM + STA + Isolated Native Worker Pools
- [Unmanaged Family Guide](README.md)
- [COM Family Guide](../com/README.md)
