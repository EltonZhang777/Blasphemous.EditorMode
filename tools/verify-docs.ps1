# Usage: powershell -ExecutionPolicy Bypass -File tools\verify-docs.ps1 [-RepoRoot <path>] [-IncludeMedia]
#
# Validates the repository documentation before publishing. Checks relative
# links and images plus Markdown heading anchors in the README, the other
# root Markdown pages, and every Markdown file under docs/, and checks the
# README section order and leading title. Machine-local *.local.md overlays
# are not scanned. The media placeholder and required-media checks run only
# when -IncludeMedia is passed.
#
# Image targets under docs/readme/ are media assets. While the media files are
# still pending, a missing one is counted in the media SKIP line in default
# mode instead of failing as a broken link. With -IncludeMedia it is reported
# as a broken media target and as a missing required media file. Every other
# missing target is always a failure.
#
# Exit codes: 0 = all checks passed, 1 = one or more check failures,
# 2 = usage or precondition error.
#
# The script is read-only: it never writes to the repository.

[CmdletBinding()]
param(
    [string]$RepoRoot,
    [switch]$IncludeMedia
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$script:RequiredHeadings = @(
    'Getting the code',
    'Prerequisites',
    'Getting started',
    'Using Editor Mode',
    'Build, test, and deploy',
    'Contributing',
    'License',
    'Documentation'
)

$script:RequiredMedia = @(
    'docs/readme/hero.gif',
    'docs/readme/catalog-place.gif',
    'docs/readme/transform.gif',
    'docs/readme/properties.gif',
    'docs/readme/original-objects.gif',
    'docs/readme/localization.png',
    'docs/readme/diagnostics.png'
)

$script:ExcludedSegments = @('.wt', '.temp', 'bin', 'obj', 'publish')
$script:AnchorCache = @{}
$script:Findings = New-Object 'System.Collections.Generic.List[object]'
$script:ScannedFiles = New-Object 'System.Collections.Generic.List[string]'
$script:PendingMediaTargets = 0

function Write-Usage {
    Write-Output 'Usage: powershell -ExecutionPolicy Bypass -File tools\verify-docs.ps1 [-RepoRoot <path>] [-IncludeMedia]'
    Write-Output '  -RepoRoot      Repository root to validate. Defaults to the parent of the script''s tools directory.'
    Write-Output '  -IncludeMedia  Also check media: unresolved placeholders, required files, and embedded media targets.'
}

function New-Finding {
    param(
        [string]$File,
        [int]$Line,
        [string]$Message
    )

    return [PSCustomObject]@{
        File    = $File
        Line    = $Line
        Message = $Message
    }
}

function Add-Finding {
    param(
        [string]$File,
        [int]$Line,
        [string]$Message
    )

    $script:Findings.Add((New-Finding -File $File -Line $Line -Message $Message))
}

function Add-MissingTargetFinding {
    param(
        [bool]$IsImage,
        [string]$Resolved,
        [string]$RawTarget,
        [string]$DisplayPath,
        [int]$Line,
        [bool]$IsDirectoryTarget
    )

    if ($IsImage -and (Test-IsMediaTarget -Path $Resolved)) {
        if (-not $IncludeMedia) {
            $script:PendingMediaTargets++
            return
        }

        Add-Finding -File $DisplayPath -Line $Line -Message ("broken media target '{0}'" -f $RawTarget)
        return
    }

    if ($IsDirectoryTarget) {
        Add-Finding -File $DisplayPath -Line $Line -Message ("link target '{0}' is not an existing directory" -f $RawTarget)
        return
    }

    Add-Finding -File $DisplayPath -Line $Line -Message ("broken link target '{0}'" -f $RawTarget)
}

function Get-RelativeDisplayPath {
    param([string]$Path)

    if ($Path.Equals($script:RepoRoot, [StringComparison]::OrdinalIgnoreCase)) {
        return '.'
    }

    $prefix = $script:RepoRoot + [System.IO.Path]::DirectorySeparatorChar
    if ($Path.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
        return $Path.Substring($prefix.Length).Replace('\', '/')
    }

    return $Path.Replace('\', '/')
}

function Test-IsExcludedPath {
    param([string]$Path)

    $relative = Get-RelativeDisplayPath -Path $Path
    if ($relative -eq '.') {
        return $false
    }

    foreach ($segment in ($relative -split '/')) {
        if ($script:ExcludedSegments -contains $segment) {
            return $true
        }
    }

    return $false
}

function Read-TextLines {
    param([string]$Path)

    return [System.IO.File]::ReadAllLines($Path, [System.Text.Encoding]::UTF8)
}

function Get-MarkdownHeadings {
    param([string[]]$Lines)

    $headings = New-Object 'System.Collections.Generic.List[object]'
    $inFence = $false

    for ($index = 0; $index -lt $Lines.Count; $index++) {
        $line = $Lines[$index]
        if ($line.TrimStart().StartsWith('```')) {
            $inFence = -not $inFence
            continue
        }

        if ($inFence) {
            continue
        }

        $match = [regex]::Match($line, '^(#{1,6})[ \t]+(.*?)[ \t]*$')
        if (-not $match.Success) {
            continue
        }

        $text = $match.Groups[2].Value
        $text = [regex]::Replace($text, '[ \t]+#+[ \t]*$', '')
        $text = $text.Trim()
        if ($text.Length -eq 0) {
            continue
        }

        $headings.Add([PSCustomObject]@{
            Level = $match.Groups[1].Value.Length
            Text  = $text
            Line  = $index + 1
        })
    }

    return $headings
}

function Get-GitHubSlug {
    param([string]$Text)

    $slug = $Text.ToLowerInvariant()
    $slug = [regex]::Replace($slug, '!?\[([^\]]*)\]\([^)]*\)', '$1')
    $slug = [regex]::Replace($slug, '<[^>]+>', '')
    $slug = [regex]::Replace($slug, '[^\p{L}\p{N}\p{M}\s_-]', '')
    $slug = [regex]::Replace($slug, '\s', '-')

    return $slug
}

function Get-AnchorSet {
    param([string]$Path)

    $key = $Path.ToLowerInvariant()
    if ($script:AnchorCache.ContainsKey($key)) {
        return $script:AnchorCache[$key]
    }

    $anchors = New-Object 'System.Collections.Generic.HashSet[string]'
    $seen = New-Object 'System.Collections.Generic.Dictionary[string,int]' ([StringComparer]::Ordinal)
    $headings = @(Get-MarkdownHeadings -Lines @(Read-TextLines -Path $Path))

    foreach ($heading in $headings) {
        $slug = Get-GitHubSlug -Text $heading.Text
        if ($seen.ContainsKey($slug)) {
            $suffix = $seen[$slug]
            [void]$anchors.Add($slug + '-' + $suffix)
            $seen[$slug] = $suffix + 1
        }
        else {
            [void]$anchors.Add($slug)
            $seen[$slug] = 1
        }
    }

    $script:AnchorCache[$key] = $anchors
    return $anchors
}

function ConvertFrom-UrlEncoding {
    param([string]$Text)

    try {
        return [System.Uri]::UnescapeDataString($Text)
    }
    catch {
        return $Text
    }
}

function Get-LinkTargetText {
    param([string]$RawTarget)

    $target = $RawTarget.Trim()
    if ($target.StartsWith('<')) {
        $end = $target.IndexOf('>')
        if ($end -gt 0) {
            return $target.Substring(1, $end - 1)
        }
    }

    $match = [regex]::Match($target, '^(\S+)')
    if ($match.Success) {
        return $match.Groups[1].Value
    }

    return ''
}

function Test-IsMediaTarget {
    param([string]$Path)

    $prefix = $script:MediaRoot + [System.IO.Path]::DirectorySeparatorChar
    return $Path.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)
}

function Test-MarkdownFile {
    param([string]$Path)

    return ([System.IO.Path]::GetExtension($Path) -ieq '.md')
}

function Add-LinkFindingsForFile {
    param([string]$Path)

    $displayPath = Get-RelativeDisplayPath -Path $Path
    $lines = @(Read-TextLines -Path $Path)
    $inFence = $false

    for ($index = 0; $index -lt $lines.Count; $index++) {
        $line = $lines[$index]
        if ($line.TrimStart().StartsWith('```')) {
            $inFence = -not $inFence
            continue
        }

        if ($inFence) {
            continue
        }

        foreach ($match in [regex]::Matches($line, '!?\[[^\]]*\]\(([^)]*)\)')) {
            $rawTarget = $match.Groups[1].Value.Trim()
            if ($rawTarget.Length -eq 0) {
                continue
            }

            $isImage = $match.Value.StartsWith('!')

            $target = Get-LinkTargetText -RawTarget $rawTarget
            if ($target.Length -eq 0) {
                continue
            }

            if ($target -match '^(?i)(?:[a-z][a-z0-9+.-]*:|//)') {
                continue
            }

            $fragment = $null
            $hashIndex = $target.IndexOf('#')
            if ($hashIndex -ge 0) {
                $fragment = $target.Substring($hashIndex + 1)
                $target = $target.Substring(0, $hashIndex)
            }

            $target = ConvertFrom-UrlEncoding -Text $target
            if ($null -ne $fragment) {
                $fragment = ConvertFrom-UrlEncoding -Text $fragment
            }

            if ($target.Length -eq 0) {
                $resolved = $Path
            }
            elseif ($target.StartsWith('/')) {
                $resolved = [System.IO.Path]::GetFullPath((Join-Path $script:RepoRoot $target.TrimStart('/', '\')))
            }
            else {
                $resolved = [System.IO.Path]::GetFullPath((Join-Path (Split-Path -Parent $Path) ($target.Replace('/', '\'))))
            }

            $rootPrefix = $script:RepoRoot + [System.IO.Path]::DirectorySeparatorChar
            if (-not ($resolved.Equals($script:RepoRoot, [StringComparison]::OrdinalIgnoreCase) -or $resolved.StartsWith($rootPrefix, [StringComparison]::OrdinalIgnoreCase))) {
                continue
            }

            if (Test-IsExcludedPath -Path $resolved) {
                continue
            }

            $wantsDirectory = $target.EndsWith('/') -or $target.EndsWith('\')
            if ($wantsDirectory) {
                if (-not (Test-Path -LiteralPath $resolved -PathType Container)) {
                    Add-MissingTargetFinding -IsImage $isImage -Resolved $resolved -RawTarget $rawTarget -DisplayPath $displayPath -Line ($index + 1) -IsDirectoryTarget $true
                }
                continue
            }

            $existsAsFile = Test-Path -LiteralPath $resolved -PathType Leaf
            if (-not $existsAsFile) {
                if (Test-Path -LiteralPath $resolved -PathType Container) {
                    continue
                }

                Add-MissingTargetFinding -IsImage $isImage -Resolved $resolved -RawTarget $rawTarget -DisplayPath $displayPath -Line ($index + 1) -IsDirectoryTarget $false
                continue
            }

            if ($null -eq $fragment -or $fragment.Length -eq 0) {
                continue
            }

            if (-not (Test-MarkdownFile -Path $resolved)) {
                continue
            }

            $anchors = @(Get-AnchorSet -Path $resolved)
            if (-not ($anchors -ccontains $fragment)) {
                Add-Finding -File $displayPath -Line ($index + 1) -Message ("broken anchor '#{0}' in '{1}'" -f $fragment, $rawTarget)
            }
        }
    }
}

function Add-ReadmeFindings {
    param([string]$ReadmePath)

    $displayPath = Get-RelativeDisplayPath -Path $ReadmePath
    $lines = @(Read-TextLines -Path $ReadmePath)
    $headings = @(Get-MarkdownHeadings -Lines $lines)

    $h1Headings = @($headings | Where-Object { $_.Level -eq 1 })
    if ($h1Headings.Count -eq 0) {
        Add-Finding -File $displayPath -Line 1 -Message 'missing leading H1 title (exactly one H1 heading is required)'
    }
    elseif ($h1Headings.Count -gt 1) {
        for ($index = 1; $index -lt $h1Headings.Count; $index++) {
            Add-Finding -File $displayPath -Line $h1Headings[$index].Line -Message 'unexpected additional H1 heading (exactly one title heading is required)'
        }
    }

    if ($headings.Count -gt 0 -and $headings[0].Level -ne 1) {
        Add-Finding -File $displayPath -Line $headings[0].Line -Message 'leading H1 title must be the first heading in README.md'
    }

    $cursor = 0
    $previousRequired = $null
    foreach ($required in $script:RequiredHeadings) {
        $foundIndex = -1
        for ($index = $cursor; $index -lt $headings.Count; $index++) {
            if ([string]::Equals($headings[$index].Text.Trim(), $required, [StringComparison]::OrdinalIgnoreCase)) {
                $foundIndex = $index
                break
            }
        }

        if ($foundIndex -ge 0) {
            $cursor = $foundIndex + 1
            $previousRequired = $required
            continue
        }

        $earlierIndex = -1
        for ($index = 0; $index -lt $cursor; $index++) {
            if ([string]::Equals($headings[$index].Text.Trim(), $required, [StringComparison]::OrdinalIgnoreCase)) {
                $earlierIndex = $index
                break
            }
        }

        if ($earlierIndex -ge 0) {
            Add-Finding -File $displayPath -Line $headings[$earlierIndex].Line -Message ("required README section heading '{0}' is out of order" -f $required)
        }
        elseif ($null -ne $previousRequired) {
            Add-Finding -File $displayPath -Line 1 -Message ("missing required README section heading '{0}' (expected after '{1}')" -f $required, $previousRequired)
        }
        else {
            Add-Finding -File $displayPath -Line 1 -Message ("missing required README section heading '{0}'" -f $required)
        }

        $previousRequired = $required
    }

    if ($IncludeMedia) {
        $inFence = $false
        for ($index = 0; $index -lt $lines.Count; $index++) {
            $line = $lines[$index]
            if ($line.TrimStart().StartsWith('```')) {
                $inFence = -not $inFence
                continue
            }

            if ($inFence) {
                continue
            }

            if ($line -match '<!--\s*media\s*:.*?-->') {
                Add-Finding -File $displayPath -Line ($index + 1) -Message 'unresolved media placeholder comment'
            }
        }
    }
}

if (-not $RepoRoot) {
    $RepoRoot = Split-Path -Parent (Split-Path -Parent $PSCommandPath)
}

if (-not (Test-Path -LiteralPath $RepoRoot)) {
    Write-Output ("ERROR: repository root does not exist: {0}" -f $RepoRoot)
    Write-Usage
    exit 2
}

if (-not (Test-Path -LiteralPath $RepoRoot -PathType Container)) {
    Write-Output ("ERROR: repository root is not a directory: {0}" -f $RepoRoot)
    Write-Usage
    exit 2
}

$script:RepoRoot = [System.IO.Path]::GetFullPath($RepoRoot).TrimEnd('\', '/')
$script:MediaRoot = Join-Path $script:RepoRoot 'docs\readme'

$readmePath = Join-Path $script:RepoRoot 'README.md'
$readmeExists = Test-Path -LiteralPath $readmePath -PathType Leaf
if ($readmeExists) {
    $script:ScannedFiles.Add($readmePath)
}

foreach ($file in (Get-ChildItem -LiteralPath $script:RepoRoot -Filter '*.md' -File)) {
    if ($file.Name.EndsWith('.local.md', [StringComparison]::OrdinalIgnoreCase)) {
        continue
    }

    if ($file.FullName.Equals($readmePath, [StringComparison]::OrdinalIgnoreCase)) {
        continue
    }

    if (Test-IsExcludedPath -Path $file.FullName) {
        continue
    }

    $script:ScannedFiles.Add($file.FullName)
}

$docsPath = Join-Path $script:RepoRoot 'docs'
if (Test-Path -LiteralPath $docsPath -PathType Container) {
    foreach ($file in (Get-ChildItem -LiteralPath $docsPath -Recurse -Filter '*.md' -File)) {
        if ($file.Name.EndsWith('.local.md', [StringComparison]::OrdinalIgnoreCase)) {
            continue
        }

        if (Test-IsExcludedPath -Path $file.FullName) {
            continue
        }

        $script:ScannedFiles.Add($file.FullName)
    }
}

foreach ($file in $script:ScannedFiles) {
    Add-LinkFindingsForFile -Path $file
}

if ($readmeExists) {
    Add-ReadmeFindings -ReadmePath $readmePath
}
else {
    Add-Finding -File 'README.md' -Line 1 -Message 'README.md not found at the repository root'
}

if ($IncludeMedia) {
    foreach ($relativeMediaPath in $script:RequiredMedia) {
        $mediaPath = Join-Path $script:RepoRoot $relativeMediaPath.Replace('/', '\')
        if (-not (Test-Path -LiteralPath $mediaPath -PathType Leaf)) {
            Add-Finding -File $relativeMediaPath -Line 0 -Message 'required media file is missing'
        }
    }
}

$sortedFindings = @($script:Findings | Sort-Object -Property File, Line, Message)
$failureCount = $sortedFindings.Count
$skippedCount = 0

foreach ($finding in $sortedFindings) {
    if ($finding.Line -gt 0) {
        Write-Output ("FAIL {0}:{1}: {2}" -f $finding.File, $finding.Line, $finding.Message)
    }
    else {
        Write-Output ("FAIL {0}: {1}" -f $finding.File, $finding.Message)
    }
}

if ($IncludeMedia) {
    Write-Output 'Media checks: placeholder and required-media checks enabled.'
}
else {
    Write-Output 'SKIP unresolved media placeholder check (pass -IncludeMedia to enable)'
    Write-Output ("SKIP required media file check and {0} pending media image target(s) under docs/readme/ (pass -IncludeMedia to enable)" -f $script:PendingMediaTargets)
    $skippedCount = 2
}

Write-Output ("Summary: {0} failure(s), {1} Markdown file(s) scanned, {2} skipped check(s)." -f $failureCount, $script:ScannedFiles.Count, $skippedCount)

if ($failureCount -gt 0) {
    exit 1
}

Write-Output 'PASS: documentation checks passed.'
exit 0
