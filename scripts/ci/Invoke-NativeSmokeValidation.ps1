<#
.SYNOPSIS
Builds and runs samples/NativeSmoke in Release, Trimmed, and NativeAOT modes against the CMake native fixture.
#>
[CmdletBinding()]
param(
    [string] $Configuration = 'Release',
    [switch] $SkipAot
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$smokeProject = Join-Path $repoRoot 'samples/NativeSmoke/NativeSmoke.csproj'
$unmanagedTest = Join-Path $repoRoot 'test/unit/AdaskoTheBeAsT.Interop.Unmanaged.Test/AdaskoTheBeAsT.Interop.Unmanaged.Test.csproj'
$runSmoke = Join-Path $repoRoot 'scripts/unmanaged/Run-NativeSmoke.ps1'

$arch = [System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString().ToLowerInvariant()
if ($IsWindows) {
    $rid = "win-$arch"
    $fixtureName = 'fixture.dll'
    $exeName = 'NativeSmoke.exe'
}
elseif ($IsLinux) {
    $rid = "linux-$arch"
    $fixtureName = 'libfixture.so'
    $exeName = 'NativeSmoke'
}
elseif ($IsMacOS) {
    $rid = "osx-$arch"
    $fixtureName = 'libfixture.dylib'
    $exeName = 'NativeSmoke'
}
else {
    throw 'Unsupported OS for NativeSmoke validation.'
}

$fixturePath = Join-Path $repoRoot "test/unit/AdaskoTheBeAsT.Interop.Unmanaged.Test/bin/$Configuration/net11.0/native/$fixtureName"
if (-not (Test-Path -LiteralPath $fixturePath -PathType Leaf)) {
    Write-Host "Building Unmanaged.Test (net11.0) to produce native fixture '$fixtureName'..."
    & dotnet build $unmanagedTest -c $Configuration -f net11.0
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to build Unmanaged.Test native fixture (exit $LASTEXITCODE)."
    }
}

if (-not (Test-Path -LiteralPath $fixturePath -PathType Leaf)) {
    throw "Native fixture library was not found at '$fixturePath'."
}

$tempPublishRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("interop-nativesmoke-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $tempPublishRoot | Out-Null

try {
    function Assert-NoGeneratorOrRoslynAssemblies {
        param([Parameter(Mandatory)][string] $OutputDir, [Parameter(Mandatory)][string] $Label)
        $leaked = @(Get-ChildItem -LiteralPath $OutputDir -Recurse -File | Where-Object {
            $_.Name -like 'Microsoft.CodeAnalysis*' -or $_.Name -like 'AdaskoTheBeAsT.Interop.Unmanaged.Generators*'
        })
        if ($leaked.Count -gt 0) {
            throw "[$Label] Generator or Roslyn assemblies leaked into deployed output: $(($leaked | ForEach-Object { $_.Name }) -join ', ')"
        }
    }

    Write-Host "=== NativeSmoke Release ($rid) ==="
    & dotnet build $smokeProject -c $Configuration
    if ($LASTEXITCODE -ne 0) { throw "NativeSmoke Release build failed (exit $LASTEXITCODE)." }
    $releaseDir = Join-Path $repoRoot "samples/NativeSmoke/bin/$Configuration/net11.0"
    Assert-NoGeneratorOrRoslynAssemblies -OutputDir $releaseDir -Label 'Release'
    $releaseExe = Join-Path $releaseDir $exeName
    & $runSmoke -Executable $releaseExe -Library $fixturePath

    Write-Host "=== NativeSmoke Trimmed ($rid) ==="
    $trimmedDir = Join-Path $tempPublishRoot 'trimmed'
    & dotnet publish $smokeProject -c $Configuration -r $rid --self-contained true -p:SmokePublishMode=Trimmed -o $trimmedDir
    if ($LASTEXITCODE -ne 0) { throw "NativeSmoke Trimmed publish failed (exit $LASTEXITCODE)." }
    Assert-NoGeneratorOrRoslynAssemblies -OutputDir $trimmedDir -Label 'Trimmed'
    & $runSmoke -Executable (Join-Path $trimmedDir $exeName) -Library $fixturePath

    if (-not $SkipAot) {
        Write-Host "=== NativeSmoke NativeAOT ($rid) ==="
        $aotDir = Join-Path $tempPublishRoot 'aot'
        & dotnet publish $smokeProject -c $Configuration -r $rid --self-contained true -p:SmokePublishMode=Aot -o $aotDir
        if ($LASTEXITCODE -ne 0) { throw "NativeSmoke NativeAOT publish failed (exit $LASTEXITCODE)." }
        Assert-NoGeneratorOrRoslynAssemblies -OutputDir $aotDir -Label 'NativeAOT'
        & $runSmoke -Executable (Join-Path $aotDir $exeName) -Library $fixturePath
    }
}
finally {
    if (Test-Path -LiteralPath $tempPublishRoot) {
        Remove-Item -LiteralPath $tempPublishRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}

Write-Host "NativeSmoke validation passed on $rid."
