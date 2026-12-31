using System;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Describes a verified same-or-shorter ASCII module-name rewrite inside a PE ordinary or delay-load import descriptor.
/// </summary>
public sealed class PeImportModuleRewrite
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PeImportModuleRewrite"/> class.
    /// </summary>
    /// <param name="originalModuleName">Expected unpatched ASCII module name (provides slot capacity for idempotent re-application).</param>
    /// <param name="replacementModuleName">Replacement ASCII module name whose length does not exceed <paramref name="originalModuleName"/>.</param>
    /// <exception cref="ArgumentException">
    /// Thrown when either name is null, empty, non-ASCII, or contains prohibited path characters.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="replacementModuleName"/> is longer than <paramref name="originalModuleName"/>.
    /// </exception>
    public PeImportModuleRewrite(
        string originalModuleName,
        string replacementModuleName)
    {
        PeNameValidator.ValidateModuleNameArgument(originalModuleName, nameof(originalModuleName));
        PeNameValidator.ValidateModuleNameArgument(replacementModuleName, nameof(replacementModuleName));
        if (replacementModuleName.Length > originalModuleName.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(replacementModuleName),
                replacementModuleName.Length,
                $"Replacement module name '{replacementModuleName}' cannot exceed original module name '{originalModuleName}' length ({originalModuleName.Length}).");
        }

        OriginalModuleName = originalModuleName;
        ReplacementModuleName = replacementModuleName;
    }

    /// <summary>
    /// Gets the expected original ASCII module name.
    /// </summary>
    public string OriginalModuleName { get; }

    /// <summary>
    /// Gets the replacement ASCII module name.
    /// </summary>
    public string ReplacementModuleName { get; }

    /// <summary>
    /// Gets a value indicating whether multiple import descriptors matching <see cref="OriginalModuleName"/>
    /// (for example, per-unit descriptors emitted by Borland Delphi linkers) may all be rewritten.
    /// Defaults to <see langword="false"/>.
    /// </summary>
    public bool AllowDuplicateModuleDescriptors { get; init; }

    /// <summary>
    /// Gets a value indicating whether <see cref="OriginalModuleName"/> may be rewritten to a
    /// <see cref="ReplacementModuleName"/> that already appears in another descriptor of the same import table
    /// (for example, redirecting <c>olepro32.dll</c> to an existing <c>oleaut32.dll</c> import).
    /// Defaults to <see langword="false"/>.
    /// </summary>
    public bool AllowExistingTargetModule { get; init; }
}
