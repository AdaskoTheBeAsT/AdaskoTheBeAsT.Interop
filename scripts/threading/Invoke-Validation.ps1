param(
    [ValidateSet('Windows', 'Portable', 'X86')]
    [string] $Mode = 'Windows',
    [string] $Configuration = 'Release'
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$tests = Join-Path $repo 'test/unit/AdaskoTheBeAsT.Interop.Threading.Test/AdaskoTheBeAsT.Interop.Threading.Test.csproj'
$solution = if ($Mode -eq 'Portable') {
    Join-Path $repo 'AdaskoTheBeAsT.Interop.Portable.slnx'
} else {
    Join-Path $repo 'AdaskoTheBeAsT.Interop.slnx'
}

function Invoke-Checked([string] $Executable, [string[]] $Arguments, [int] $DeadlineSeconds = 300) {
    $start = [System.Diagnostics.ProcessStartInfo]::new($Executable)
    $start.WorkingDirectory = $repo
    $start.UseShellExecute = $false
    foreach ($argument in $Arguments) { $start.ArgumentList.Add($argument) }
    $process = [System.Diagnostics.Process]::Start($start)
    try {
        if (-not $process.WaitForExit($DeadlineSeconds * 1000)) {
            $process.Kill($true)
            $process.WaitForExit()
            throw "$Executable exceeded its $DeadlineSeconds-second deadline."
        }
        if ($process.ExitCode -ne 0) { throw "$Executable failed with exit code $($process.ExitCode)." }
    }
    finally { $process.Dispose() }
}

if ($Mode -ne 'Portable' -and -not $IsWindows) { throw "$Mode validation requires Windows and PowerShell 7." }
Invoke-Checked dotnet @('restore', $solution)
if ($Mode -eq 'Portable') {
    foreach ($tfm in @('net11.0', 'net10.0')) {
        Invoke-Checked dotnet @('test', '--project', $tests, '-c', $Configuration, '-f', $tfm, '--no-restore',
            '--filter', 'FullyQualifiedName~TaskExtension|FullyQualifiedName~ThreadAffinity|FullyQualifiedName~ThreadCultureScopePortable', '--report-xunit-trx')
    }
    return
}

$previousArchitecture = $env:ASTRA_TEST_ARCHITECTURE
try {
    if ($Mode -eq 'X86') {
        $env:ASTRA_TEST_ARCHITECTURE = 'x86'
        Invoke-Checked dotnet @('test', '--project', $tests, '-c', $Configuration, '-f', 'net472', '--no-restore',
            '--arch', 'x86', '--report-xunit-trx')
        $x86DotnetDir = if (-not [string]::IsNullOrWhiteSpace($env:DOTNET_ROOT_X86) -and (Test-Path (Join-Path $env:DOTNET_ROOT_X86 'dotnet.exe'))) {
            $env:DOTNET_ROOT_X86
        } else {
            Join-Path ${env:ProgramFiles(x86)} 'dotnet'
        }
        $x86Dotnet = Join-Path $x86DotnetDir 'dotnet.exe'
        if (Test-Path $x86Dotnet) {
            $x86Runtimes = & $x86Dotnet --list-runtimes 2>$null
            $prevDotnetRoot = $env:DOTNET_ROOT
            $prevDotnetRootX86 = $env:DOTNET_ROOT_X86
            $prevDotnetHostPath = $env:DOTNET_HOST_PATH
            try {
                $env:DOTNET_ROOT_X86 = $x86DotnetDir
                foreach ($entry in @(
                    @{ Tfm = 'net11.0'; Prefix = 'Microsoft.NETCore.App 11.' },
                    @{ Tfm = 'net10.0'; Prefix = 'Microsoft.NETCore.App 10.' }
                )) {
                    if ($x86Runtimes | Where-Object { $_.StartsWith($entry.Prefix, [System.StringComparison]::Ordinal) }) {
                        Invoke-Checked dotnet @('build', $tests, '-c', $Configuration, '-f', $entry.Tfm, '-r', 'win-x86', '--no-restore')
                        $dll = Join-Path $repo "test/unit/AdaskoTheBeAsT.Interop.Threading.Test/bin/$Configuration/$($entry.Tfm)/win-x86/AdaskoTheBeAsT.Interop.Threading.Test.dll"
                        $env:DOTNET_ROOT = $x86DotnetDir
                        $env:DOTNET_HOST_PATH = $x86Dotnet
                        try {
                            Invoke-Checked $x86Dotnet @($dll)
                        }
                        finally {
                            $env:DOTNET_ROOT = $prevDotnetRoot
                            $env:DOTNET_HOST_PATH = $prevDotnetHostPath
                        }
                    }
                }
            }
            finally {
                $env:DOTNET_ROOT = $prevDotnetRoot
                $env:DOTNET_ROOT_X86 = $prevDotnetRootX86
                $env:DOTNET_HOST_PATH = $prevDotnetHostPath
            }
        }
        $fpuScript = Join-Path $PSScriptRoot 'Test-FpuProcess.ps1'
        if (Test-Path $fpuScript) {
            Invoke-Checked pwsh @('-NoProfile', '-File', $fpuScript, '-Configuration', $Configuration) 90
        }
        return
    }

    $env:ASTRA_TEST_ARCHITECTURE = 'x64'
    # GeneratePackageOnBuild is enabled. Build first; pack alone can reuse stale assemblies.
    Invoke-Checked dotnet @('build', $solution, '-c', $Configuration, '--no-restore', '-p:ContinuousIntegrationBuild=true')
    foreach ($tfm in @('net11.0', 'net10.0', 'net481', 'net48', 'net472')) {
        Invoke-Checked dotnet @('test', '--project', $tests, '-c', $Configuration, '-f', $tfm, '--no-build',
            '--report-xunit-trx') 90
    }
    foreach ($sample in @('StaService', 'MutexProbe')) {
        $project = Join-Path $repo "samples/$sample/$sample.csproj"
        Invoke-Checked dotnet @('restore', $project)
        Invoke-Checked dotnet @('build', $project, '-c', $Configuration, '--no-restore')
    }
    Invoke-Checked dotnet @('run', '--project', (Join-Path $repo 'samples/StaService/StaService.csproj'),
        '-c', $Configuration, '--no-build') 60
    Invoke-Checked pwsh @('-NoProfile', '-File', (Join-Path $PSScriptRoot 'Test-MutexProcesses.ps1'),
        '-Configuration', $Configuration) 90
}
finally { $env:ASTRA_TEST_ARCHITECTURE = $previousArchitecture }
