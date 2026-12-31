<#
.SYNOPSIS
Parses a Git tag or ref and resolves the unified monorepo NuGet package allowlist.

.DESCRIPTION
Accepts only strict Semantic Versioning 2.0.0 release tags of the form `vMAJOR.MINOR.PATCH`
or `vMAJOR.MINOR.PATCH-prerelease` (with optional `refs/tags/` prefix). Rejects legacy
imported tags (`legacy/*`), unknown prefixes, branch/PR refs, leading zeros, and build
metadata, returning zero publishable packages on any non-matching input.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [AllowEmptyString()]
    [string] $Tag,

    [switch] $FailOnUnknown,

    [switch] $AsJson,

    [string] $GitHubOutputPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$allowlist = @(
    [ordered]@{
        PackageId = 'AdaskoTheBeAsT.Interop.Execution'
        ProjectPath = 'src/AdaskoTheBeAsT.Interop.Execution/AdaskoTheBeAsT.Interop.Execution.csproj'
        Family = 'execution'
        TargetFrameworks = @('net11.0', 'net10.0', 'net481', 'net48', 'net472')
    },
    [ordered]@{
        PackageId = 'AdaskoTheBeAsT.Interop.Execution.DependencyInjection'
        ProjectPath = 'src/AdaskoTheBeAsT.Interop.Execution.DependencyInjection/AdaskoTheBeAsT.Interop.Execution.DependencyInjection.csproj'
        Family = 'execution'
        TargetFrameworks = @('net11.0', 'net10.0', 'net481', 'net48', 'net472')
    },
    [ordered]@{
        PackageId = 'AdaskoTheBeAsT.Interop.Execution.Hosting'
        ProjectPath = 'src/AdaskoTheBeAsT.Interop.Execution.Hosting/AdaskoTheBeAsT.Interop.Execution.Hosting.csproj'
        Family = 'execution'
        TargetFrameworks = @('net11.0', 'net10.0', 'net481', 'net48', 'net472')
    },
    [ordered]@{
        PackageId = 'AdaskoTheBeAsT.Interop.Execution.AspNetCore'
        ProjectPath = 'src/AdaskoTheBeAsT.Interop.Execution.AspNetCore/AdaskoTheBeAsT.Interop.Execution.AspNetCore.csproj'
        Family = 'execution'
        TargetFrameworks = @('net11.0', 'net10.0')
    },
    [ordered]@{
        PackageId = 'AdaskoTheBeAsT.Interop.Threading'
        ProjectPath = 'src/AdaskoTheBeAsT.Interop.Threading/AdaskoTheBeAsT.Interop.Threading.csproj'
        Family = 'threading'
        TargetFrameworks = @('net11.0', 'net10.0', 'net481', 'net48', 'net472')
    },
    [ordered]@{
        PackageId = 'AdaskoTheBeAsT.Interop.Unmanaged'
        ProjectPath = 'src/AdaskoTheBeAsT.Interop.Unmanaged/AdaskoTheBeAsT.Interop.Unmanaged.csproj'
        Family = 'unmanaged'
        TargetFrameworks = @('net11.0', 'net10.0', 'net481', 'net48', 'net472')
    },
    [ordered]@{
        PackageId = 'AdaskoTheBeAsT.Interop.Unmanaged.Generators'
        ProjectPath = 'src/AdaskoTheBeAsT.Interop.Unmanaged.Generators/AdaskoTheBeAsT.Interop.Unmanaged.Generators.csproj'
        Family = 'unmanaged'
        PackageKind = 'analyzer'
        AnalyzerLanguage = 'cs'
        TargetFrameworks = @()
    },
    [ordered]@{
        PackageId = 'AdaskoTheBeAsT.Interop.COM'
        ProjectPath = 'src/AdaskoTheBeAsT.Interop.COM/AdaskoTheBeAsT.Interop.COM.csproj'
        Family = 'com'
        TargetFrameworks = @('net11.0', 'net10.0', 'net481', 'net48', 'net472')
    }
)

function New-Result {
    param(
        [bool] $IsMatch,
        [string] $RawInput,
        [string] $TagName,
        [string] $Version,
        [object[]] $Packages,
        [string] $Reason
    )

    $packageIds = @($Packages | ForEach-Object { $_.PackageId })
    $projects = @($Packages | ForEach-Object { $_.ProjectPath })
    return [pscustomobject]@{
        IsMatch = $IsMatch
        RawInput = $RawInput
        TagName = $TagName
        Version = $Version
        PublishableCount = $packageIds.Count
        PackageIds = $packageIds
        Projects = $projects
        Packages = @($Packages)
        Reason = $Reason
    }
}

$raw = $Tag.Trim()
$result = $null

if ([string]::IsNullOrWhiteSpace($raw)) {
    $result = New-Result -IsMatch $false -RawInput $raw -TagName '' -Version '' -Packages @() -Reason 'Tag input is empty.'
}
elseif ($raw.StartsWith('refs/', [System.StringComparison]::Ordinal) -and -not $raw.StartsWith('refs/tags/', [System.StringComparison]::Ordinal)) {
    $result = New-Result -IsMatch $false -RawInput $raw -TagName '' -Version '' -Packages @() -Reason "Ref '$raw' is not under refs/tags/."
}
else {
    $tagName = if ($raw.StartsWith('refs/tags/', [System.StringComparison]::Ordinal)) {
        $raw.Substring('refs/tags/'.Length)
    }
    else {
        $raw
    }

    if ($tagName.StartsWith('legacy/', [System.StringComparison]::OrdinalIgnoreCase)) {
        $result = New-Result -IsMatch $false -RawInput $raw -TagName $tagName -Version '' -Packages @() -Reason "Legacy imported tag '$tagName' is excluded from release publishing."
    }
    else {
        # Strict SemVer 2.0.0 with lowercase 'v' prefix and no '+build' metadata (NuGet strips build metadata).
        $pattern = '^v((?:0|[1-9]\d*)\.(?:0|[1-9]\d*)\.(?:0|[1-9]\d*)(?:-(?:0|[1-9]\d*|\d*[A-Za-z-][0-9A-Za-z-]*)(?:\.(?:0|[1-9]\d*|\d*[A-Za-z-][0-9A-Za-z-]*))*)?)$'
        $match = [System.Text.RegularExpressions.Regex]::Match($tagName, $pattern)
        if (-not $match.Success) {
            $result = New-Result -IsMatch $false -RawInput $raw -TagName $tagName -Version '' -Packages @() -Reason "Tag '$tagName' does not match strict unified release pattern 'vMAJOR.MINOR.PATCH[-prerelease]'."
        }
        else {
            $version = $match.Groups[1].Value
            $result = New-Result -IsMatch $true -RawInput $raw -TagName $tagName -Version $version -Packages $allowlist -Reason 'Matched unified v* release allowlist (8 packages).'
        }
    }
}

if (-not [string]::IsNullOrWhiteSpace($GitHubOutputPath)) {
    $lines = @(
        "is_match=$($result.IsMatch.ToString().ToLowerInvariant())"
        "tag_name=$($result.TagName)"
        "version=$($result.Version)"
        "publishable_count=$($result.PublishableCount)"
        "package_ids=$($result.PackageIds -join ',')"
    )
    Add-Content -LiteralPath $GitHubOutputPath -Value $lines -Encoding UTF8
}

if (-not $result.IsMatch -and $FailOnUnknown) {
    throw "Release tag rejected: $($result.Reason)"
}

if ($AsJson) {
    $result | ConvertTo-Json -Depth 5
}
else {
    $result
}
