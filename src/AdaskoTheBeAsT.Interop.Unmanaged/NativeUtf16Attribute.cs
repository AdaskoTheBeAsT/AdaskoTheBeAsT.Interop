using System;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Opt-in parameter attribute for <see cref="NativeExportAttribute"/> methods indicating that a managed
/// <see cref="string"/> parameter is marshaled to native code as a zero-copy NUL-terminated UTF-16 pointer
/// (<c>const wchar_t*</c> / <c>LPCWSTR</c>).
/// </summary>
/// <remarks>
/// Passing <see langword="null"/> forwards a null native pointer (<c>0</c>); passing an empty string
/// forwards a valid pointer to a UTF-16 NUL code unit; strings containing embedded NUL characters throw
/// before invoking native code.
/// </remarks>
[AttributeUsage(AttributeTargets.Parameter, AllowMultiple = false, Inherited = false)]
public sealed class NativeUtf16Attribute : Attribute;
