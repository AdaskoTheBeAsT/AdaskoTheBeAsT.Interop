<#
.SYNOPSIS
Validates the packed AdaskoTheBeAsT.Interop.Unmanaged and AdaskoTheBeAsT.Interop.Unmanaged.Generators NuGet packages against a clean external consumer project.

.DESCRIPTION
Creates an isolated temporary workspace outside the repository with a clean NuGet.Config and isolated
global packages cache, restores both packed .nupkg artifacts from -PackageDirectory, verifies:
1. Positive runtime consumer builds cleanly, runs against both native fixture and fixture_alt binaries
   (two independent modules, Cdecl, StdCall, present/missing optional exports), and ships ZERO
   Microsoft.CodeAnalysis* or AdaskoTheBeAsT.Interop.Unmanaged.Generators* assemblies in bin or publish output.
2. Negative analyzer consumer fails compilation and reports ATI0001, ATI0002, ATI0003, ATI0005, ATI0012, and ATI0015
   directly from the packed analyzer package.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $PackageDirectory,

    [Parameter(Mandatory)]
    [string] $Version,

    [string] $FixtureDirectory = '',

    [string] $Configuration = 'Release'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$resolvedPackageDir = if ([System.IO.Path]::IsPathRooted($PackageDirectory)) {
    $PackageDirectory
}
else {
    Join-Path $repoRoot $PackageDirectory
}

if (-not (Test-Path -LiteralPath $resolvedPackageDir -PathType Container)) {
    throw "Package directory '$resolvedPackageDir' does not exist."
}

$runtimePkg = Join-Path $resolvedPackageDir "AdaskoTheBeAsT.Interop.Unmanaged.$Version.nupkg"
$genPkg = Join-Path $resolvedPackageDir "AdaskoTheBeAsT.Interop.Unmanaged.Generators.$Version.nupkg"
if (-not (Test-Path -LiteralPath $runtimePkg -PathType Leaf)) {
    throw "Expected runtime package not found: $runtimePkg"
}

if (-not (Test-Path -LiteralPath $genPkg -PathType Leaf)) {
    throw "Expected generator package not found: $genPkg"
}

if ([string]::IsNullOrWhiteSpace($FixtureDirectory)) {
    $FixtureDirectory = Join-Path $repoRoot "test/unit/AdaskoTheBeAsT.Interop.Unmanaged.Test/bin/$Configuration/net11.0/native"
}

if ($IsWindows) {
    $fixtureLib = Join-Path $FixtureDirectory 'fixture.dll'
    $fixtureAltLib = Join-Path $FixtureDirectory 'fixture_alt.dll'
}
elseif ($IsMacOS) {
    $fixtureLib = Join-Path $FixtureDirectory 'libfixture.dylib'
    $fixtureAltLib = Join-Path $FixtureDirectory 'libfixture_alt.dylib'
}
else {
    $fixtureLib = Join-Path $FixtureDirectory 'libfixture.so'
    $fixtureAltLib = Join-Path $FixtureDirectory 'libfixture_alt.so'
}

if (-not (Test-Path -LiteralPath $fixtureLib -PathType Leaf) -or -not (Test-Path -LiteralPath $fixtureAltLib -PathType Leaf)) {
    $unmanagedTest = Join-Path $repoRoot 'test/unit/AdaskoTheBeAsT.Interop.Unmanaged.Test/AdaskoTheBeAsT.Interop.Unmanaged.Test.csproj'
    Write-Host 'Building Unmanaged.Test (net11.0) to produce native fixture libraries...'
    & dotnet build $unmanagedTest -c $Configuration -f net11.0
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to build Unmanaged.Test native fixtures (exit $LASTEXITCODE)."
    }
}

if (-not (Test-Path -LiteralPath $fixtureLib -PathType Leaf) -or -not (Test-Path -LiteralPath $fixtureAltLib -PathType Leaf)) {
    throw "Native fixtures not found in '$FixtureDirectory'."
}

$workspace = Join-Path ([System.IO.Path]::GetTempPath()) ("interop-packed-consumer-" + [guid]::NewGuid().ToString('N'))
$packagesCache = Join-Path $workspace 'nuget-cache'
$positiveDir = Join-Path $workspace 'PositiveConsumer'
$negativeDir = Join-Path $workspace 'NegativeConsumer'
$publishDir = Join-Path $workspace 'published'

New-Item -ItemType Directory -Force -Path $packagesCache, $positiveDir, $negativeDir, $publishDir | Out-Null

function Assert-NoGeneratorOrRoslynAssemblies {
    param([Parameter(Mandatory)][string] $Directory, [Parameter(Mandatory)][string] $Label)
    $leaked = @(Get-ChildItem -LiteralPath $Directory -Recurse -File | Where-Object {
        $_.Name -like 'Microsoft.CodeAnalysis*' -or $_.Name -like 'AdaskoTheBeAsT.Interop.Unmanaged.Generators*'
    })
    if ($leaked.Count -gt 0) {
        throw "[$Label] Unintended generator or Roslyn assemblies deployed: $(($leaked | ForEach-Object { $_.Name }) -join ', ')"
    }
}

try {
    $escapedFeed = [System.Security.SecurityElement]::Escape($resolvedPackageDir)
    $escapedCache = [System.Security.SecurityElement]::Escape($packagesCache)
    $nugetConfig = @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <config>
    <add key="globalPackagesFolder" value="$escapedCache" />
  </config>
  <packageSources>
    <clear />
    <add key="local-staged" value="$escapedFeed" />
  </packageSources>
</configuration>
"@
    Set-Content -LiteralPath (Join-Path $workspace 'NuGet.Config') -Value $nugetConfig -Encoding UTF8

    # 1. Positive clean consumer (uses ONLY the local staged feed, zero external network dependencies)
    $positiveCsproj = @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net11.0</TargetFramework>
    <Nullable>enable</Nullable>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="AdaskoTheBeAsT.Interop.Unmanaged" Version="$Version" />
    <PackageReference Include="AdaskoTheBeAsT.Interop.Unmanaged.Generators" Version="$Version" />
  </ItemGroup>
</Project>
"@
    Set-Content -LiteralPath (Join-Path $positiveDir 'PositiveConsumer.csproj') -Value $positiveCsproj -Encoding UTF8

    $positiveProgram = @'
using System;
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

namespace PackedConsumer;

[NativeApi(CallingConvention.Cdecl)]
internal sealed partial class FixtureProbeApi
{
    [NativeExport("fixture_add")]
    internal partial int Add(int a, int b);

    [NativeExport("fixture_add_stdcall", CallingConvention = CallingConvention.StdCall)]
    internal partial int AddStdCall(int a, int b);

    [NativeExport("fixture_optional_tag", Optional = true)]
    internal partial int OptionalTag();
}

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length != 2)
        {
            Console.Error.WriteLine("Expected two fixture paths.");
            return 2;
        }

        using var primaryLib = new UnmanagedLibrary(args[0]);
        using var altLib = new UnmanagedLibrary(args[1]);
        var primary = new FixtureProbeApi(primaryLib);
        var alt = new FixtureProbeApi(altLib);

        if (primary.Add(20, 22) != 42 || alt.Add(20, 22) != 1042)
        {
            throw new InvalidOperationException("Two-module Cdecl dispatch failed.");
        }

        if (primary.AddStdCall(20, 22) != 42 || alt.AddStdCall(20, 22) != 2042)
        {
            throw new InvalidOperationException("Two-module StdCall dispatch failed.");
        }

        if (!primary.HasOptionalTag || primary.OptionalTag() != 4242)
        {
            throw new InvalidOperationException("Primary optional export failed.");
        }

        if (alt.HasOptionalTag)
        {
            throw new InvalidOperationException("Alt optional export should be absent.");
        }

        try
        {
            _ = alt.OptionalTag();
            throw new InvalidOperationException("Calling missing optional export should throw.");
        }
        catch (EntryPointNotFoundException ex) when (ex.Message.Contains("fixture_optional_tag", StringComparison.Ordinal))
        {
        }

        Console.WriteLine("Packed clean consumer passed (two-module dispatch, Cdecl/StdCall, optional checks).");
        return 0;
    }
}
'@
    Set-Content -LiteralPath (Join-Path $positiveDir 'Program.cs') -Value $positiveProgram -Encoding UTF8

    Write-Host "=== Restoring, building, publishing, and running clean packed consumer (v$Version) ==="
    & dotnet publish (Join-Path $positiveDir 'PositiveConsumer.csproj') -c $Configuration -o $publishDir --configfile (Join-Path $workspace 'NuGet.Config')
    if ($LASTEXITCODE -ne 0) {
        throw "Clean packed consumer publish failed (exit $LASTEXITCODE)."
    }

    Assert-NoGeneratorOrRoslynAssemblies -Directory (Join-Path $positiveDir "bin/$Configuration/net11.0") -Label 'PositiveConsumer bin'
    Assert-NoGeneratorOrRoslynAssemblies -Directory $publishDir -Label 'PositiveConsumer publish'

    & dotnet (Join-Path $publishDir 'PositiveConsumer.dll') $fixtureLib $fixtureAltLib
    if ($LASTEXITCODE -ne 0) {
        throw "Clean packed consumer execution failed (exit $LASTEXITCODE)."
    }

    # 2. Negative analyzer consumer: verifies packed analyzer reports ATI diagnostics cleanly
    $negativeCsproj = @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Library</OutputType>
    <TargetFramework>net11.0</TargetFramework>
    <Nullable>enable</Nullable>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="AdaskoTheBeAsT.Interop.Unmanaged" Version="$Version" />
    <PackageReference Include="AdaskoTheBeAsT.Interop.Unmanaged.Generators" Version="$Version" />
  </ItemGroup>
</Project>
"@
    Set-Content -LiteralPath (Join-Path $negativeDir 'NegativeConsumer.csproj') -Value $negativeCsproj -Encoding UTF8

    $negativeSource = @'
using System.Runtime.InteropServices;
using AdaskoTheBeAsT.Interop.Unmanaged;

namespace PackedNegative;

[StructLayout(LayoutKind.Auto)]
internal struct BadLayout { public int A; }

[NativeApi]
internal sealed partial class MissingConvApi
{
    [NativeExport("fn_missing_conv")]
    internal partial int Call();
}

[NativeApi(CallingConvention.Cdecl)]
internal sealed partial class DiagnosticsApi
{
    [NativeExport("fn_char")]
    internal partial int BadChar(char c);

    [NativeExport("fn_bool")]
    internal partial int BadBool(bool b);

    [NativeExport("fn_layout")]
    internal partial int BadStruct(BadLayout value);

    [NativeExport("fn_string")]
    internal partial int BadString(string s);

    [NativeExport("fn_dup")]
    internal partial int DupA(int a);

    [NativeExport("fn_dup")]
    internal partial long DupB(int a);
}
'@
    Set-Content -LiteralPath (Join-Path $negativeDir 'DiagnosticsSample.cs') -Value $negativeSource -Encoding UTF8

    Write-Host "=== Verifying packed analyzer diagnostics on negative consumer ==="
    $negOutput = (& dotnet build (Join-Path $negativeDir 'NegativeConsumer.csproj') -c $Configuration --configfile (Join-Path $workspace 'NuGet.Config') 2>&1) -join [Environment]::NewLine
    $negExit = $LASTEXITCODE
    if ($negExit -eq 0) {
        throw "Expected negative consumer build to fail with ATI diagnostics, but it succeeded.`n$negOutput"
    }

    foreach ($id in @('ATI0001', 'ATI0002', 'ATI0003', 'ATI0005', 'ATI0012', 'ATI0015')) {
        if ($negOutput -notmatch $id) {
            throw "Expected diagnostic '$id' from packed analyzer, but it was not found in build output:`n$negOutput"
        }
    }

    Write-Host "Packed clean consumer and negative analyzer verification passed for v$Version (zero Roslyn/generator assemblies in deployed output)."
}
finally {
    if (Test-Path -LiteralPath $workspace) {
        Remove-Item -LiteralPath $workspace -Recurse -Force -ErrorAction SilentlyContinue
    }
}
