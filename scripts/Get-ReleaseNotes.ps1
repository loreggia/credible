<#
.SYNOPSIS
Writes the section of a version in CHANGELOG.md, the notes of its GitHub release.

.DESCRIPTION
Writes the lines below the heading "## [<Version>]" up to the next heading of a version, and fails if there is no such
section or it is empty.

.PARAMETER Version
The version, without the tag's "v" prefix, e.g. 1.2.0.

.PARAMETER Path
The changelog file.
#>
[CmdletBinding()]
param (
  [Parameter(Mandatory)]
  [string]
  $Version,

  [Parameter()]
  [string]
  $Path = "$PSScriptRoot/../CHANGELOG.md"
)

$ErrorActionPreference = "Stop"

$Lines = @(Get-Content -Path $Path)
$Heading = "## [$Version]"
$Start = [Array]::FindIndex($Lines, [Predicate[string]] { param($Line) $Line.StartsWith($Heading) })

if ($Start -lt 0) {
  throw "$Path has no section '$Heading'; rename the Unreleased section to the version before tagging it."
}

# The section ends at the next version or at the link definitions at the end of the file
$Section = for ($i = $Start + 1; $i -lt $Lines.Count; $i++) {
  if ($Lines[$i] -match '^## ' -or $Lines[$i] -match '^\[[^\]]+\]: ') {
    break
  }
  $Lines[$i]
}

$Notes = ($Section -join "`n").Trim()

if ($Notes -eq "") {
  throw "The section '$Heading' in $Path is empty."
}

$Notes
