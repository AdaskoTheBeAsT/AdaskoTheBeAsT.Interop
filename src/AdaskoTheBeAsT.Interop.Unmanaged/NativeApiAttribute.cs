using System;
using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Marks a <see langword="sealed"/> <see langword="partial"/> class for instance-bound native export
/// binding generation backed by an <see cref="UnmanagedLibrary"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class NativeApiAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="NativeApiAttribute"/> class without a default
    /// calling convention. Each <see cref="NativeExportAttribute"/> method must specify an explicit
    /// calling convention.
    /// </summary>
    public NativeApiAttribute()
    {
        CallingConvention = default;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="NativeApiAttribute"/> class with a default
    /// unmanaged calling convention applied to member exports unless overridden.
    /// </summary>
    /// <param name="callingConvention">
    /// Default unmanaged calling convention (<see cref="CallingConvention.Cdecl"/> or
    /// <see cref="CallingConvention.StdCall"/>).
    /// </param>
    public NativeApiAttribute(CallingConvention callingConvention)
    {
        CallingConvention = callingConvention;
    }

    /// <summary>
    /// Gets the default unmanaged calling convention for exports declared on this type, or
    /// <see langword="default"/> (<c>0</c>) when each export specifies its own calling convention.
    /// </summary>
    public CallingConvention CallingConvention { get; }

    /// <summary>
    /// Gets or sets a value indicating whether exports declared on this type capture the operating system
    /// last error (<c>GetLastError</c> / <c>errno</c>) by default unless overridden on <see cref="NativeExportAttribute"/>.
    /// </summary>
    public bool SetLastError { get; set; }
}
