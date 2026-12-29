<#
.SYNOPSIS
Runs Windows x86 validation across Threading (including native x86 FPU C probe), COM, and Unmanaged.
#>
[CmdletBinding()]
param(
    [string] $Configuration = 'Release'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if (-not $IsWindows) {
    throw 'Windows x86 validation requires Windows.'
}

$repoRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent

function Resolve-X86DotnetDirectory {
    if (-not [string]::IsNullOrWhiteSpace($env:DOTNET_ROOT_X86)) {
        $candidate = Join-Path $env:DOTNET_ROOT_X86 'dotnet.exe'
        if (Test-Path -LiteralPath $candidate -PathType Leaf) {
            return $env:DOTNET_ROOT_X86
        }
    }

    $programFilesX86 = ${env:ProgramFiles(x86)}
    if (-not [string]::IsNullOrWhiteSpace($programFilesX86)) {
        $defaultDir = Join-Path $programFilesX86 'dotnet'
        if (Test-Path -LiteralPath (Join-Path $defaultDir 'dotnet.exe') -PathType Leaf) {
            return $defaultDir
        }
    }

    return $null
}

function Invoke-Checked {
    param(
        [Parameter(Mandatory)][string] $Executable,
        [Parameter(Mandatory)][string[]] $Arguments,
        [int] $DeadlineSeconds = 300
    )

    $start = [System.Diagnostics.ProcessStartInfo]::new($Executable)
    $start.WorkingDirectory = $repoRoot
    $start.UseShellExecute = $false
    foreach ($argument in $Arguments) {
        $start.ArgumentList.Add($argument)
    }

    $process = [System.Diagnostics.Process]::Start($start)
    try {
        if (-not $process.WaitForExit($DeadlineSeconds * 1000)) {
            $process.Kill($true)
            $process.WaitForExit()
            throw "$Executable exceeded its $DeadlineSeconds-second deadline."
        }

        if ($process.ExitCode -ne 0) {
            throw "$Executable failed with exit code $($process.ExitCode)."
        }
    }
    finally {
        $process.Dispose()
    }
}

function Invoke-X86ManagedTest {
    param(
        [Parameter(Mandatory)][string] $X86DotnetDir,
        [Parameter(Mandatory)][string] $TestDllPath
    )

    $x86Dotnet = Join-Path $X86DotnetDir 'dotnet.exe'
    if (-not (Test-Path -LiteralPath $TestDllPath -PathType Leaf)) {
        throw "Expected x86 test assembly was not found: $TestDllPath"
    }

    $prevDotnetRoot = $env:DOTNET_ROOT
    $prevDotnetRootX86 = $env:DOTNET_ROOT_X86
    $prevDotnetHostPath = $env:DOTNET_HOST_PATH
    try {
        $env:DOTNET_ROOT = $X86DotnetDir
        $env:DOTNET_ROOT_X86 = $X86DotnetDir
        $env:DOTNET_HOST_PATH = $x86Dotnet
        Invoke-Checked -Executable $x86Dotnet -Arguments @($TestDllPath)
    }
    finally {
        $env:DOTNET_ROOT = $prevDotnetRoot
        $env:DOTNET_ROOT_X86 = $prevDotnetRootX86
        $env:DOTNET_HOST_PATH = $prevDotnetHostPath
    }
}

# 1. Threading x86 suite + native MSVC x86 C FPU poisoning/hygiene probe.
Write-Host '=== Running Threading Windows x86 + native FPU validation ==='
& (Join-Path $repoRoot 'scripts/threading/Invoke-Validation.ps1') -Mode X86 -Configuration $Configuration

$x86DotnetDir = Resolve-X86DotnetDirectory
$x86Runtimes = @()
if ($null -ne $x86DotnetDir) {
    $x86DotnetExe = Join-Path $x86DotnetDir 'dotnet.exe'
    $x86Runtimes = @(& $x86DotnetExe --list-runtimes 2>$null)
    Write-Host "Using 32-bit dotnet host: $x86DotnetExe"
}
else {
    Write-Warning '32-bit dotnet.exe was not found; modern net11.0/net10.0 x86 runs will be skipped (net472 x86 still runs).'
}

# 2. COM x86 suite (net472 + modern win-x86 when 32-bit runtime is available).
Write-Host '=== Running COM Windows x86 validation ==='
$comTest = Join-Path $repoRoot 'test/unit/AdaskoTheBeAsT.Interop.COM.Test/AdaskoTheBeAsT.Interop.COM.Test.csproj'
Invoke-Checked -Executable 'dotnet' -Arguments @(
    'test', '--project', $comTest, '-c', $Configuration, '-f', 'net472', '--arch', 'x86', '-p:PlatformTarget=x86'
)

foreach ($entry in @(
    @{ Tfm = 'net11.0'; Prefix = 'Microsoft.NETCore.App 11.' },
    @{ Tfm = 'net10.0'; Prefix = 'Microsoft.NETCore.App 10.' }
)) {
    if ($null -ne $x86DotnetDir -and ($x86Runtimes | Where-Object { $_.StartsWith($entry.Prefix, [System.StringComparison]::Ordinal) })) {
        Invoke-Checked -Executable 'dotnet' -Arguments @(
            'build', $comTest, '-c', $Configuration, '-f', $entry.Tfm, '-r', 'win-x86', '-p:PlatformTarget=x86'
        )
        $dll = Join-Path $repoRoot "test/unit/AdaskoTheBeAsT.Interop.COM.Test/bin/x86/$Configuration/$($entry.Tfm)/win-x86/AdaskoTheBeAsT.Interop.COM.Test.dll"
        Invoke-X86ManagedTest -X86DotnetDir $x86DotnetDir -TestDllPath $dll
    }
}

# 3. Unmanaged x86 suite (net472 + modern win-x86 when 32-bit runtime is available).
Write-Host '=== Running Unmanaged Windows x86 validation ==='
$unmanagedTest = Join-Path $repoRoot 'test/unit/AdaskoTheBeAsT.Interop.Unmanaged.Test/AdaskoTheBeAsT.Interop.Unmanaged.Test.csproj'
Invoke-Checked -Executable 'dotnet' -Arguments @(
    'test', '--project', $unmanagedTest, '-c', $Configuration, '-f', 'net472', '--arch', 'x86', '-p:PlatformTarget=x86'
)

foreach ($entry in @(
    @{ Tfm = 'net11.0'; Prefix = 'Microsoft.NETCore.App 11.' },
    @{ Tfm = 'net10.0'; Prefix = 'Microsoft.NETCore.App 10.' }
)) {
    if ($null -ne $x86DotnetDir -and ($x86Runtimes | Where-Object { $_.StartsWith($entry.Prefix, [System.StringComparison]::Ordinal) })) {
        Invoke-Checked -Executable 'dotnet' -Arguments @(
            'build', $unmanagedTest, '-c', $Configuration, '-f', $entry.Tfm, '-r', 'win-x86', '-p:PlatformTarget=x86'
        )
        $dll = Join-Path $repoRoot "test/unit/AdaskoTheBeAsT.Interop.Unmanaged.Test/bin/$Configuration/$($entry.Tfm)/win-x86/AdaskoTheBeAsT.Interop.Unmanaged.Test.dll"
        Invoke-X86ManagedTest -X86DotnetDir $x86DotnetDir -TestDllPath $dll
    }
}

Write-Host 'Windows x86 validation (Threading + FPU, COM, Unmanaged) passed.'
