using System;
using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Marks a <see langword="partial"/> method inside a <see cref="NativeApiAttribute"/> class to be bound
/// to an exported native symbol on the instance's <see cref="UnmanagedLibrary"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class NativeExportAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="NativeExportAttribute"/> class whose export symbol name
    /// defaults to the declaring C# method name.
    /// </summary>
    public NativeExportAttribute()
    {
        Name = string.Empty;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="NativeExportAttribute"/> class with an explicit
    /// case-sensitive native export symbol name.
    /// </summary>
    /// <param name="name">Exact case-sensitive native export symbol name.</param>
    public NativeExportAttribute(string name)
    {
        Name = name;
    }

    /// <summary>
    /// Gets the exact case-sensitive native export symbol name, or an empty string when the parameterless
    /// constructor was used so the generator defaults to the C# method name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets or sets optional fallback native export symbol names tried in order when <see cref="Name"/> is not found.
    /// </summary>
    public string[]? AlternateNames { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the export is optional.
    /// </summary>
    /// <remarks>
    /// When <see langword="true"/>, the symbol is resolved via
    /// <see cref="UnmanagedLibrary.TryGetExport(string, out IntPtr)"/>, a <c>Has&lt;Method&gt;</c>
    /// capability property is generated, and invoking the method when absent throws a descriptive
    /// <see cref="EntryPointNotFoundException"/> before calling into native code.
    /// </remarks>
    public bool Optional { get; set; }

    /// <summary>
    /// Gets or sets an explicit unmanaged calling convention override for this export, or
    /// <see langword="default"/> (<c>0</c>) to inherit the calling convention from <see cref="NativeApiAttribute"/>.
    /// </summary>
    public CallingConvention CallingConvention { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether invoking this export captures the operating system last error
    /// (<c>GetLastError</c> / <c>errno</c>) into <see cref="Marshal.GetLastWin32Error"/> /
    /// <c>Marshal.GetLastPInvokeError</c>. When omitted, inherits <see cref="NativeApiAttribute.SetLastError"/>.
    /// </summary>
    public bool SetLastError { get; set; }
}
