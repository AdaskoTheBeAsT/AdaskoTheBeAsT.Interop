<#
.SYNOPSIS
Validates a release tag and (optionally) packed NuGet outputs against the explicit 8-package allowlist.

.DESCRIPTION
Enforces fail-closed release gating before NuGet publication:
- Rejects unknown, malformed, non-tag, and legacy (`legacy/*`) refs with zero publishable outputs.
- In `-DryRun` mode (without `-PackageDirectory`), verifies all allowlisted `.csproj` files exist and
  reports the exact planned `.nupkg` filenames.
- When `-PackageDirectory` is supplied, asserts exact 1:1 set equality between packed `.nupkg` files
  and the 8 allowlisted `<PackageId>.<Version>.nupkg` artifacts, inspects every `.nuspec` and archive
  layout (TFMs, XML docs, portable PDBs, analyzers/dotnet/cs layout for analyzer packages,
  developmentDependency metadata, LICENSE, README.md, buildTransitive targets, dependency isolation,
  and zero leaked test/native/Roslyn binaries).
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [AllowEmptyString()]
    [string] $Tag,

    [string] $PackageDirectory = '',

    [switch] $DryRun,

    [switch] $FailOnUnknownTag,

    [string] $GitHubOutputPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.IO.Compression.FileSystem

$repoRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$resolverScript = Join-Path $PSScriptRoot 'Resolve-ReleaseTag.ps1'
$resolved = & $resolverScript -Tag $Tag

if (-not $resolved.IsMatch) {
    Write-Host "Release verification: tag '$Tag' matched 0 packages ($($resolved.Reason))."
    if (-not [string]::IsNullOrWhiteSpace($GitHubOutputPath)) {
        Add-Content -LiteralPath $GitHubOutputPath -Value @(
            'is_match=false'
            'version='
            'publishable_count=0'
        ) -Encoding UTF8
    }

    if ($FailOnUnknownTag) {
        throw "Refusing release for tag '$Tag': $($resolved.Reason)"
    }

    return [pscustomobject]@{
        IsMatch = $false
        TagName = $resolved.TagName
        Version = ''
        PublishableCount = 0
        PublishablePackages = @()
        Reason = $resolved.Reason
    }
}

foreach ($pkg in $resolved.Packages) {
    $fullProjectPath = Join-Path $repoRoot $pkg.ProjectPath
    if (-not (Test-Path -LiteralPath $fullProjectPath -PathType Leaf)) {
        throw "Allowlisted project '$($pkg.ProjectPath)' was not found at '$fullProjectPath'."
    }
}

$expectedFileNames = @($resolved.Packages | ForEach-Object { "$($_.PackageId).$($resolved.Version).nupkg" })

if ($DryRun -and [string]::IsNullOrWhiteSpace($PackageDirectory)) {
    Write-Host "Dry-run release tag '$($resolved.TagName)' -> version $($resolved.Version), $($expectedFileNames.Count) allowlisted package(s):"
    foreach ($fileName in $expectedFileNames) {
        Write-Host "  - $fileName"
    }

    if (-not [string]::IsNullOrWhiteSpace($GitHubOutputPath)) {
        Add-Content -LiteralPath $GitHubOutputPath -Value @(
            'is_match=true'
            "version=$($resolved.Version)"
            "publishable_count=$($expectedFileNames.Count)"
        ) -Encoding UTF8
    }

    return [pscustomobject]@{
        IsMatch = $true
        TagName = $resolved.TagName
        Version = $resolved.Version
        PublishableCount = $expectedFileNames.Count
        PublishablePackages = $expectedFileNames
        Reason = 'Dry-run allowlist validated.'
    }
}

if ([string]::IsNullOrWhiteSpace($PackageDirectory)) {
    throw 'PackageDirectory is required when -DryRun is not specified.'
}

$resolvedPackageDir = if ([System.IO.Path]::IsPathRooted($PackageDirectory)) {
    $PackageDirectory
}
else {
    Join-Path $repoRoot $PackageDirectory
}

if (-not (Test-Path -LiteralPath $resolvedPackageDir -PathType Container)) {
    throw "Package directory '$resolvedPackageDir' does not exist."
}

$actualPackages = @(Get-ChildItem -LiteralPath $resolvedPackageDir -Filter '*.nupkg' -File | Where-Object {
    $_.Name -notlike '*.snupkg' -and $_.Name -notlike '*.symbols.nupkg'
})
$actualFileNames = @($actualPackages | ForEach-Object { $_.Name } | Sort-Object)
$sortedExpected = @($expectedFileNames | Sort-Object)

$unexpected = @($actualFileNames | Where-Object { $sortedExpected -cnotcontains $_ })
$missing = @($sortedExpected | Where-Object { $actualFileNames -cnotcontains $_ })

if ($unexpected.Count -gt 0 -or $missing.Count -gt 0) {
    throw "Allowlist mismatch in '$resolvedPackageDir'. Missing: [$($missing -join ', ')]. Unexpected: [$($unexpected -join ', ')]."
}

$allPackageIds = @($resolved.PackageIds)

foreach ($pkg in $resolved.Packages) {
    $id = $pkg.PackageId
    $expectedName = "$id.$($resolved.Version).nupkg"
    $nupkgPath = Join-Path $resolvedPackageDir $expectedName
    $zip = [System.IO.Compression.ZipFile]::OpenRead($nupkgPath)
    try {
        $entries = @($zip.Entries | ForEach-Object { $_.FullName })

        foreach ($requiredRoot in @('LICENSE', 'README.md', "$id.nuspec")) {
            if ($entries -cnotcontains $requiredRoot) {
                throw "[$expectedName] Missing required file '$requiredRoot'."
            }
        }

        $isAnalyzer = ($pkg.Contains('PackageKind') -and $pkg.PackageKind -eq 'analyzer')
        if ($isAnalyzer) {
            $lang = if ($pkg.Contains('AnalyzerLanguage')) { $pkg.AnalyzerLanguage } else { 'cs' }
            $expectedAnalyzer = "analyzers/dotnet/$lang/$id.dll"
            if ($entries -cnotcontains $expectedAnalyzer) {
                throw "[$expectedName] Missing expected analyzer asset '$expectedAnalyzer'."
            }

            $actualLibDllEntries = @($entries | Where-Object { $_ -match '^lib/[^/]+/[^/]+\.dll$' })
            if ($actualLibDllEntries.Count -ne 0) {
                throw "[$expectedName] Analyzer package must not ship runtime lib/ DLLs, found: $($actualLibDllEntries -join ', ')."
            }

            $actualAnalyzerDllEntries = @($entries | Where-Object { $_ -match '^analyzers/.*\.dll$' })
            if ($actualAnalyzerDllEntries.Count -ne 1) {
                throw "[$expectedName] Expected exactly 1 analyzer DLL, found $($actualAnalyzerDllEntries.Count): $($actualAnalyzerDllEntries -join ', ')."
            }

            $bundledRoslyn = @($entries | Where-Object { $_ -match 'Microsoft\.CodeAnalysis.*\.dll$' })
            if ($bundledRoslyn.Count -gt 0) {
                throw "[$expectedName] Analyzer package must not bundle Roslyn assemblies: $($bundledRoslyn -join ', ')."
            }
        }
        else {
            foreach ($tfm in $pkg.TargetFrameworks) {
                foreach ($ext in @('dll', 'xml', 'pdb')) {
                    $asset = "lib/$tfm/$id.$ext"
                    if ($entries -cnotcontains $asset) {
                        throw "[$expectedName] Missing expected asset '$asset'."
                    }
                }
            }

            $actualDllEntries = @($entries | Where-Object { $_ -match '^lib/[^/]+/[^/]+\.dll$' })
            if ($actualDllEntries.Count -ne $pkg.TargetFrameworks.Count) {
                throw "[$expectedName] Expected $($pkg.TargetFrameworks.Count) lib DLL(s), found $($actualDllEntries.Count): $($actualDllEntries -join ', ')."
            }
        }

        $leaked = @($entries | Where-Object {
            $_ -match '(^|/)(native|fixture|test|samples|benchmarks|artifacts)(/|[._])|NativeCOM|NativeLifetimeProbe|\.(so|dylib|exe)$'
        })
        if ($leaked.Count -gt 0) {
            throw "[$expectedName] Leaked non-runtime artifacts detected: $($leaked -join ', ')."
        }

        if ($id -eq 'AdaskoTheBeAsT.Interop.Unmanaged') {
            $targetsFile = 'buildTransitive/AdaskoTheBeAsT.Interop.Unmanaged.targets'
            if ($entries -cnotcontains $targetsFile) {
                throw "[$expectedName] Missing '$targetsFile'."
            }
        }

        $nuspecEntry = $zip.GetEntry("$id.nuspec")
        $reader = [System.IO.StreamReader]::new($nuspecEntry.Open())
        try {
            [xml]$nuspec = $reader.ReadToEnd()
        }
        finally {
            $reader.Dispose()
        }

        $metadata = $nuspec.package.metadata
        if ($metadata.id -cne $id) {
            throw "[$expectedName] .nuspec id '$($metadata.id)' does not match '$id'."
        }

        if ($metadata.version -cne $resolved.Version) {
            throw "[$expectedName] .nuspec version '$($metadata.version)' does not match '$($resolved.Version)'."
        }

        if (-not $metadata.repository -or -not $metadata.repository.url -or $metadata.repository.url -notmatch 'AdaskoTheBeAsT/AdaskoTheBeAsT\.Interop') {
            throw "[$expectedName] .nuspec repository URL must reference AdaskoTheBeAsT/AdaskoTheBeAsT.Interop."
        }

        $depNodes = @($nuspec.SelectNodes("//*[local-name()='dependency']"))
        $depIds = @($depNodes | ForEach-Object { $_.GetAttribute('id') } | Sort-Object -Unique)

        if ($isAnalyzer) {
            $devDepNode = $nuspec.SelectSingleNode("//*[local-name()='developmentDependency']")
            if ($null -eq $devDepNode -or $devDepNode.InnerText.Trim() -cne 'true') {
                throw "[$expectedName] Analyzer package must declare <developmentDependency>true</developmentDependency>."
            }

            if ($depIds.Count -ne 0) {
                throw "[$expectedName] Expected zero NuGet dependencies on analyzer package, found: $($depIds -join ', ')."
            }
        }

        if ($id -eq 'AdaskoTheBeAsT.Interop.Unmanaged' -and $depIds.Count -ne 0) {
            throw "[$expectedName] Expected zero NuGet dependencies, found: $($depIds -join ', ')."
        }

        if ($id -eq 'AdaskoTheBeAsT.Interop.COM' -and $depIds.Count -ne 0) {
            throw "[$expectedName] Expected zero NuGet dependencies, found: $($depIds -join ', ')."
        }

        # Enforce zero cross-family dependencies across the four families.
        $allowedInternalDeps = if ($pkg.Family -eq 'execution') {
            @($resolved.Packages | Where-Object { $_.Family -eq 'execution' -and $_.PackageId -ne $id } | ForEach-Object { $_.PackageId })
        }
        else {
            @()
        }

        foreach ($depId in $depIds) {
            if (($allPackageIds -ccontains $depId) -and ($allowedInternalDeps -cnotcontains $depId)) {
                throw "[$expectedName] Disallowed cross-family dependency '$depId' detected."
            }
        }
    }
    finally {
        $zip.Dispose()
    }

    $kindSummary = if ($pkg.Contains('PackageKind') -and $pkg.PackageKind -eq 'analyzer') { 'analyzer' } else { "$($pkg.TargetFrameworks.Count) TFMs" }
    Write-Host "Verified $expectedName ($kindSummary, allowlisted)."
}

if (-not [string]::IsNullOrWhiteSpace($GitHubOutputPath)) {
    Add-Content -LiteralPath $GitHubOutputPath -Value @(
        'is_match=true'
        "version=$($resolved.Version)"
        "publishable_count=$($actualFileNames.Count)"
    ) -Encoding UTF8
}

return [pscustomobject]@{
    IsMatch = $true
    TagName = $resolved.TagName
    Version = $resolved.Version
    PublishableCount = $actualFileNames.Count
    PublishablePackages = $actualFileNames
    Reason = 'All 8 allowlisted packages verified.'
}
