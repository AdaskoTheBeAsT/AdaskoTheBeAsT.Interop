using System;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

#pragma warning disable SA1121

[SuppressMessage("Sonar", "S6640", Justification = "Exercises raw pointer parameters against the test native C fixture.")]
public sealed class GeneratedNativeApiRuntimeTests : IDisposable
{
    private readonly NativeFixture _fixture = new();

    public void Dispose()
    {
        _fixture.Dispose();
    }

    [Fact]
    public void GeneratedApi_BindsTwoIndependentModulesWithDistinctExportsAndOptionalCapabilities()
    {
        using var primaryLibrary = new UnmanagedLibrary(_fixture.GetPath("fixture"));
        using var altLibrary = new UnmanagedLibrary(_fixture.GetPath("fixture_alt"));

        var primaryApi = new GeneratedFixtureApi(primaryLibrary);
        var altApi = new GeneratedFixtureApi(altLibrary);

        primaryApi.Add(10, 32).Should().Be(42);
        primaryApi.AddAlias(10, 32).Should().Be(42);
        altApi.Add(10, 32).Should().Be(1042);
        altApi.AddAlias(10, 32).Should().Be(1042);

        primaryApi.AddStdCall(10, 32).Should().Be(42);
        altApi.AddStdCall(10, 32).Should().Be(2042);

        primaryApi.MulStdCall(6, 7).Should().Be(42);
        altApi.MulStdCall(6, 7).Should().Be(542);

        var primaryCounter1 = primaryApi.NextCounter();
        var primaryCounter2 = primaryApi.NextCounter();
        var altCounter1 = altApi.NextCounter();
        var altCounter2 = altApi.NextCounter();
        primaryCounter2.Should().Be(primaryCounter1 + 1);
        altCounter2.Should().Be(altCounter1 + 1);
        altCounter1.Should().BeGreaterThan(1000);

        primaryApi.HasOptionalTag.Should().BeTrue();
        primaryApi.OptionalTag().Should().Be(4242);

        altApi.HasOptionalTag.Should().BeFalse();
        Action callMissingOptionalTag = () => _ = altApi.OptionalTag();
        callMissingOptionalTag.Should().Throw<EntryPointNotFoundException>()
            .WithMessage("*fixture_optional_tag*")
            .WithMessage("*GeneratedFixtureApi.OptionalTag*");

        primaryApi.HasMissingOptional.Should().BeFalse();
        altApi.HasMissingOptional.Should().BeFalse();
        Action callMissingVoidOptional = () => primaryApi.MissingOptional();
        callMissingVoidOptional.Should().Throw<EntryPointNotFoundException>()
            .WithMessage("*fixture_definitely_missing_optional*");
    }

    [Fact]
    public unsafe void GeneratedApi_InvokesPointersStructsAndNuintCleanly()
    {
        using var primaryLibrary = new UnmanagedLibrary(_fixture.GetPath("fixture"));
        var api = new GeneratedPointerAndStructApi(primaryLibrary);

        var counter = 41;
        api.Increment(&counter);
        counter.Should().Be(42);

        var echoed = api.Echo(&counter);
        ((IntPtr)echoed).Should().Be((IntPtr)(&counter));

        var pair = api.IncrementPair(new FixturePair { First = 10, Second = 20 });
        pair.First.Should().Be(11);
        pair.Second.Should().Be(21);

        var utf8 = Encoding.UTF8.GetBytes("hello");
        fixed (byte* ptr = utf8)
        {
            var actualHash = api.HashUtf8(ptr, (nuint)utf8.Length);
            actualHash.Should().Be(ComputeFnv1a(utf8));
        }
    }

    [Fact]
    public void GeneratedApi_ThrowsOnNullLibraryOrMissingRequiredExport()
    {
        Action nullCtor = () => _ = new GeneratedFixtureApi(null!);
        nullCtor.Should().Throw<ArgumentNullException>();

        using var primaryLibrary = new UnmanagedLibrary(_fixture.GetPath("fixture"));
        Action missingRequired = () => _ = new GeneratedMissingRequiredApi(primaryLibrary);
        missingRequired.Should().Throw<EntryPointNotFoundException>()
            .WithMessage("*fixture_missing_required_symbol*");
    }

    [Fact]
    public void GeneratedApi_CustomConstructor_InitializesAndGuardsUninitializedCalls()
    {
        using var primaryLibrary = new UnmanagedLibrary(_fixture.GetPath("fixture"));
        var api = new GeneratedCustomCtorApi(primaryLibrary);
        api.Add(20, 22).Should().Be(42);

        var uninitialized = GeneratedCustomCtorApi.CreateUninitialized();
        Action callUninitialized = () => _ = uninitialized.Add(1, 2);
        callUninitialized.Should().Throw<InvalidOperationException>()
            .WithMessage("*InitializeNativeExports*");
    }

    [Fact]
    public void GeneratedApi_WrongArchitectureLibrary_FailsBeforeBinding()
    {
        if (!TestHelpers.IsWindows())
        {
            return;
        }

        var wrongArchPath = IntPtr.Size == 8
            ? _fixture.TryGetPe32Path("fixture")
            : _fixture.TryGetPe32PlusPath("fixture");
        if (wrongArchPath is null)
        {
            return;
        }

        Action loadWrongArch = () =>
        {
            using var lib = new UnmanagedLibrary(wrongArchPath);
            _ = new GeneratedFixtureApi(lib);
        };

        var thrown = loadWrongArch.Should().Throw<Exception>().Which;
        (thrown is BadImageFormatException or DllNotFoundException or Win32Exception).Should().BeTrue();
    }

    private static uint ComputeFnv1a(byte[] bytes)
    {
        var hash = 2166136261U;
        for (var i = 0; i < bytes.Length; i++)
        {
            hash = (hash ^ bytes[i]) * 16777619U;
        }

        return hash;
    }
}
