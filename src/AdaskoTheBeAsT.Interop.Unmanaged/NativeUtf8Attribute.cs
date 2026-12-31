using System;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Opt-in parameter attribute for <see cref="NativeExportAttribute"/> methods indicating that a managed
/// <see cref="string"/> parameter is marshaled to native code as a strict NUL-terminated UTF-8 byte pointer
/// (<c>const char*</c>) via <see cref="NativeUtf8Input"/>.
/// </summary>
/// <remarks>
/// Passing <see langword="null"/> forwards a null native pointer (<c>0</c>); passing an empty string
/// forwards a valid pointer to a NUL byte; strings containing embedded NUL characters or invalid UTF-16
/// surrogates throw before invoking native code.
/// </remarks>
[AttributeUsage(AttributeTargets.Parameter, AllowMultiple = false, Inherited = false)]
public sealed class NativeUtf8Attribute : Attribute;
