<#
.SYNOPSIS
Rehearses unified v* release tag selection and allowlist enforcement (positive and negative cases).
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$resolveScript = Join-Path $PSScriptRoot 'Resolve-ReleaseTag.ps1'
$verifyScript = Join-Path $PSScriptRoot 'Verify-ReleasePackages.ps1'

$expectedIds = @(
    'AdaskoTheBeAsT.Interop.Execution',
    'AdaskoTheBeAsT.Interop.Execution.DependencyInjection',
    'AdaskoTheBeAsT.Interop.Execution.Hosting',
    'AdaskoTheBeAsT.Interop.Execution.AspNetCore',
    'AdaskoTheBeAsT.Interop.Threading',
    'AdaskoTheBeAsT.Interop.Unmanaged',
    'AdaskoTheBeAsT.Interop.Unmanaged.Generators',
    'AdaskoTheBeAsT.Interop.COM'
)

$validCases = @(
    @{ Input = 'v6.0.0'; ExpectedVersion = '6.0.0' },
    @{ Input = 'refs/tags/v6.0.0'; ExpectedVersion = '6.0.0' },
    @{ Input = 'v6.1.0-preview.1'; ExpectedVersion = '6.1.0-preview.1' },
    @{ Input = 'refs/tags/v6.2.3-rc.2'; ExpectedVersion = '6.2.3-rc.2' }
)

foreach ($case in $validCases) {
    $res = & $verifyScript -Tag $case.Input -DryRun
    if (-not $res.IsMatch) {
        throw "Expected valid tag '$($case.Input)' to match, but got: $($res.Reason)"
    }

    if ($res.Version -cne $case.ExpectedVersion) {
        throw "Tag '$($case.Input)' resolved version '$($res.Version)', expected '$($case.ExpectedVersion)'."
    }

    if ($res.PublishableCount -ne $expectedIds.Count) {
        throw "Tag '$($case.Input)' produced $($res.PublishableCount) packages, expected $($expectedIds.Count)."
    }

    $expectedNames = @($expectedIds | ForEach-Object { "$_.$($case.ExpectedVersion).nupkg" })
    foreach ($name in $expectedNames) {
        if ($res.PublishablePackages -cnotcontains $name) {
            throw "Tag '$($case.Input)' missed expected package '$name'."
        }
    }
}

$invalidCases = @(
    '',
    'refs/heads/main',
    'refs/pull/42/merge',
    'legacy/com/v5.1.0',
    'refs/tags/legacy/com/v5.1.0',
    'legacy/threading/v5.0.0',
    'legacy/unmanaged/v5.1.0',
    'execution-v6.0.0',
    'com-v5.1.0',
    'foo-v1.0.0',
    '6.0.0',
    'V6.0.0',
    'v6.0',
    'v06.0.0',
    'v6.0.0+build.1',
    'v6.0.0/extra'
)

foreach ($badTag in $invalidCases) {
    $res = & $verifyScript -Tag $badTag -DryRun
    if ($res.IsMatch -or $res.PublishableCount -ne 0 -or $res.PublishablePackages.Count -ne 0) {
        throw "Invalid/legacy tag '$badTag' MUST produce zero publishable outputs, got IsMatch=$($res.IsMatch), Count=$($res.PublishableCount)."
    }

    $threw = $false
    try {
        $null = & $resolveScript -Tag $badTag -FailOnUnknown
    }
    catch {
        $threw = $true
    }

    if (-not $threw) {
        throw "Expected -FailOnUnknown to throw for invalid tag '$badTag'."
    }
}

# Negative package directory check: an unexpected extra .nupkg must be rejected.
$tempDir = Join-Path ([System.IO.Path]::GetTempPath()) ("interop-allowlist-test-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $tempDir | Out-Null
try {
    Set-Content -LiteralPath (Join-Path $tempDir 'Unexpected.Package.6.0.0.nupkg') -Value 'not-a-package' -Encoding ASCII
    $rejected = $false
    try {
        $null = & $verifyScript -Tag 'v6.0.0' -PackageDirectory $tempDir -FailOnUnknownTag
    }
    catch {
        $rejected = $true
    }

    if (-not $rejected) {
        throw 'Expected Verify-ReleasePackages.ps1 to reject directory with unexpected/missing packages.'
    }
}
finally {
    if (Test-Path -LiteralPath $tempDir) {
        Remove-Item -LiteralPath $tempDir -Recurse -Force
    }
}

Write-Host "Release allowlist rehearsal passed: $($validCases.Count) valid v* tag case(s) matched exact 8-package allowlist; $($invalidCases.Count) unknown/legacy tag case(s) produced 0 publishable outputs; unexpected package directory rejected."
