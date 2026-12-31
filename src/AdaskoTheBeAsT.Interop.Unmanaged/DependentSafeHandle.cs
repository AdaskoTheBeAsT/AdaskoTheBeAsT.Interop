using System;
using System.Runtime.InteropServices;
#if NETFRAMEWORK
using System.Security.Permissions;
#endif
using System.Threading;

namespace AdaskoTheBeAsT.Interop.Unmanaged;

/// <summary>
/// Base <see cref="SafeHandle"/> for native child handles whose destruction depends on a parent native handle
/// and an owning native API table or module remaining alive through child teardown.
/// </summary>
/// <remarks>
/// Construction via <see cref="Create{TChild, TParent}"/> acquires a reference on the parent <see cref="SafeHandle"/>
/// before creating the native child, unwinds the parent reference if native creation fails, destroys the acquired
/// native child if managed wrapper construction fails, holds the API/module keep-alive reference through
/// <see cref="ReleaseChildHandle"/>, and releases the parent reference in a <see langword="finally"/> block.
/// </remarks>
#if NETFRAMEWORK
[SecurityPermission(SecurityAction.LinkDemand, UnmanagedCode = true)]
#endif
public abstract class DependentSafeHandle : SafeHandle
{
    private readonly nint _invalidHandleValue;
    private SafeHandle? _parent;
    private object? _apiKeepAlive;
    private int _parentRefAcquired;

    /// <summary>
    /// Initializes a new instance of the <see cref="DependentSafeHandle"/> class using <c>0</c> as the invalid sentinel.
    /// </summary>
    protected DependentSafeHandle()
        : this(0)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DependentSafeHandle"/> class with an explicit invalid sentinel.
    /// </summary>
    /// <param name="invalidHandleValue">Native sentinel value representing an invalid handle.</param>
#pragma warning disable IDE0290 // Abstract SafeHandle constructors must remain protected.
    protected DependentSafeHandle(nint invalidHandleValue)
#pragma warning restore IDE0290
        : base(invalidHandleValue, ownsHandle: true)
    {
        _invalidHandleValue = invalidHandleValue;
    }

    /// <inheritdoc />
    public override bool IsInvalid => handle == _invalidHandleValue;

    /// <summary>
    /// Creates a dependent child <see cref="DependentSafeHandle"/> with deterministic reference acquisition,
    /// exception-safe unwinding, and child destruction on wrapper-construction failure.
    /// </summary>
    /// <typeparam name="TChild">Concrete dependent handle wrapper type.</typeparam>
    /// <typeparam name="TParent">Parent <see cref="SafeHandle"/> type.</typeparam>
    /// <param name="parent">Parent <see cref="SafeHandle"/> that must remain alive until the child handle is released.</param>
    /// <param name="apiKeepAlive">API table or owning <see cref="UnmanagedLibrary"/> kept alive through child destruction.</param>
    /// <param name="createChildHandle">Delegate creating the native child handle given the parent's raw native handle.</param>
    /// <param name="destroyChildHandle">Delegate destroying a created native child handle if wrapper initialization fails.</param>
    /// <param name="createWrapper">Factory constructing the managed <typeparamref name="TChild"/> instance.</param>
    /// <param name="invalidHandleValue">Sentinel value indicating an invalid native child handle (defaults to <c>0</c>).</param>
    /// <returns>An initialized <typeparamref name="TChild"/> holding a reference to <paramref name="parent"/>.</returns>
    public static TChild Create<TChild, TParent>(
        TParent parent,
        object apiKeepAlive,
        Func<nint, nint> createChildHandle,
        Action<nint> destroyChildHandle,
        Func<TChild> createWrapper,
        nint invalidHandleValue = 0)
        where TChild : DependentSafeHandle
        where TParent : SafeHandle
    {
        ValidateCreateArguments(parent, apiKeepAlive, createChildHandle, destroyChildHandle, createWrapper);

        var parentRefAdded = false;
        var childHandle = invalidHandleValue;
        var hasChildHandle = false;
        TChild? wrapper = null;

        try
        {
            parent.DangerousAddRef(ref parentRefAdded);
#pragma warning disable S3869
            var parentRaw = parent.DangerousGetHandle();
#pragma warning restore S3869

            childHandle = createChildHandle.Invoke(parentRaw);
            if (childHandle == invalidHandleValue)
            {
                throw new InvalidOperationException("Native child handle creation returned an invalid handle.");
            }

            hasChildHandle = true;
            wrapper = createWrapper.Invoke()
                ?? throw new InvalidOperationException("Dependent handle wrapper factory returned null.");

            if (childHandle == wrapper._invalidHandleValue)
            {
                hasChildHandle = false;
                throw new InvalidOperationException("Native child handle matched the wrapper's invalid handle sentinel.");
            }

            wrapper.AttachOwnedHandle(childHandle, parent, apiKeepAlive);
            return wrapper;
        }
        catch
        {
            try
            {
                wrapper?.Dispose();
            }
            finally
            {
                ReleaseFailedAcquisition(hasChildHandle, childHandle, destroyChildHandle, parent, parentRefAdded);
            }

            throw;
        }
    }

    /// <summary>
    /// Releases the native child handle while the parent handle and API keep-alive object remain valid.
    /// Must never throw during finalization.
    /// </summary>
    /// <param name="childHandle">Valid native child handle to destroy.</param>
    /// <returns><see langword="true"/> if the native handle was released cleanly.</returns>
    protected abstract bool ReleaseChildHandle(nint childHandle);

    /// <inheritdoc />
    protected sealed override bool ReleaseHandle()
    {
        var released = false;
        try
        {
            released = ReleaseChildHandle(handle);
        }
#pragma warning disable CA1031 // Finalizer cleanup must remain non-throwing per SafeHandle contract.
        catch (Exception)
        {
            released = false;
        }
#pragma warning restore CA1031
        finally
        {
            ReleaseParentReferenceOnce();
            GC.KeepAlive(_apiKeepAlive);
        }

        return released;
    }

    private static void ValidateCreateArguments<TChild, TParent>(
        TParent parent,
        object apiKeepAlive,
        Func<nint, nint> createChildHandle,
        Action<nint> destroyChildHandle,
        Func<TChild> createWrapper)
        where TChild : DependentSafeHandle
        where TParent : SafeHandle
    {
#if NET10_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(apiKeepAlive);
        ArgumentNullException.ThrowIfNull(createChildHandle);
        ArgumentNullException.ThrowIfNull(destroyChildHandle);
        ArgumentNullException.ThrowIfNull(createWrapper);
#else
        if (parent is null)
        {
            throw new ArgumentNullException(nameof(parent));
        }

        if (apiKeepAlive is null)
        {
            throw new ArgumentNullException(nameof(apiKeepAlive));
        }

        if (createChildHandle is null)
        {
            throw new ArgumentNullException(nameof(createChildHandle));
        }

        if (destroyChildHandle is null)
        {
            throw new ArgumentNullException(nameof(destroyChildHandle));
        }

        if (createWrapper is null)
        {
            throw new ArgumentNullException(nameof(createWrapper));
        }
#endif
    }

    private static void ReleaseFailedAcquisition(
        bool hasChildHandle,
        nint childHandle,
        Action<nint> destroyChildHandle,
        SafeHandle parent,
        bool parentRefAdded)
    {
        if (hasChildHandle)
        {
            try
            {
                destroyChildHandle?.Invoke(childHandle);
            }
            finally
            {
                if (parentRefAdded)
                {
                    parent.DangerousRelease();
                }
            }
        }
        else if (parentRefAdded)
        {
            parent.DangerousRelease();
        }
    }

    private void AttachOwnedHandle(
        nint childHandle,
        SafeHandle parent,
        object apiKeepAlive)
    {
        _parent = parent;
        _apiKeepAlive = apiKeepAlive;
        Volatile.Write(ref _parentRefAcquired, 1);
        SetHandle(childHandle);
    }

    private void ReleaseParentReferenceOnce()
    {
        if (Interlocked.Exchange(ref _parentRefAcquired, 0) == 1)
        {
            var parent = _parent;
            _parent = null;
            parent?.DangerousRelease();
        }
    }
}
