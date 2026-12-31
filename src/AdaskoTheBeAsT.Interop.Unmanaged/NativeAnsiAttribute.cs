using System;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Opt-in parameter attribute for <see cref="NativeExportAttribute"/> methods indicating that a managed
/// <see cref="string"/> parameter is marshaled to native code as a NUL-terminated system ANSI byte pointer
/// (<c>const char*</c> encoded with <c>CP_ACP</c> on Windows or UTF-8 on non-Windows) via
/// <see cref="NativeByteString"/>.
/// </summary>
/// <remarks>
/// Passing <see langword="null"/> forwards a null native pointer (<c>0</c>); passing an empty string
/// forwards a valid pointer to a NUL byte; strings containing embedded NUL characters (or unmappable characters
/// when <see cref="Strict"/> is <see langword="true"/>) throw before invoking native code.
/// </remarks>
[AttributeUsage(AttributeTargets.Parameter, AllowMultiple = false, Inherited = false)]
public sealed class NativeAnsiAttribute : Attribute
{
    /// <summary>
    /// Gets or sets a value indicating whether unmappable or best-fit characters throw
    /// <see cref="System.Text.EncoderFallbackException"/> during encoding. Defaults to <see langword="true"/>.
    /// </summary>
    public bool Strict { get; set; } = true;
}
