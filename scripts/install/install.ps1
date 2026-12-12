<#
.SYNOPSIS
Installs the Credible CLI (credible.exe) on Windows from the GitHub releases of loreggia/credible.

.DESCRIPTION
Downloads credible-cli-win-x64.zip, checks it against the release's checksums.txt (SHA-256) and puts credible.exe in
the install directory. On GitHub Actions and Azure DevOps the directory is added to the PATH of the next steps;
-AddToPath adds it to the user's PATH. Runs in Windows PowerShell 5.1 and PowerShell 7.

  irm https://credible.lloreggia.ch/install.ps1 | iex
  & ([scriptblock]::Create((irm https://credible.lloreggia.ch/install.ps1))) -Version 1.2.0

.PARAMETER Version
The version to install (X.Y.Z); default: $env:CREDIBLE_VERSION, or the latest release.

.PARAMETER InstallDir
Where to put credible.exe; default: $env:CREDIBLE_INSTALL_DIR, or %LOCALAPPDATA%\Programs\credible.

.PARAMETER AddToPath
Adds the install directory to the user's PATH (for new terminals).

.PARAMETER DownloadUrl
Where the releases are downloaded from, for mirrors; default: $env:CREDIBLE_DOWNLOAD_URL, or
https://github.com/loreggia/credible/releases.

.LINK
https://credible.lloreggia.ch/cli/installation
#>
[CmdletBinding()]
param(
    [string] $Version = $env:CREDIBLE_VERSION,
    [string] $InstallDir = $env:CREDIBLE_INSTALL_DIR,
    [switch] $AddToPath,
    [string] $DownloadUrl = $env:CREDIBLE_DOWNLOAD_URL
)

$ErrorActionPreference = 'Stop'
# Invoke-WebRequest is much slower with its progress bar in Windows PowerShell
$ProgressPreference = 'SilentlyContinue'

if ($PSVersionTable.PSVersion.Major -ge 6 -and -not $IsWindows) {
    throw 'install.ps1 is for Windows; on Linux and macOS use install.sh'
}

if (-not $InstallDir) {
    $InstallDir = Join-Path $env:LOCALAPPDATA 'Programs\credible'
}
if (-not $DownloadUrl) {
    $DownloadUrl = 'https://github.com/loreggia/credible/releases'
}
$DownloadUrl = $DownloadUrl.TrimEnd('/')

# Windows on Arm runs the x64 binary through emulation
$asset = 'credible-cli-win-x64.zip'
if ($Version) {
    $base = "$DownloadUrl/download/v$($Version.TrimStart('v'))"
}
else {
    $base = "$DownloadUrl/latest/download"
}

# GitHub only accepts TLS 1.2 or newer, which Windows PowerShell 5.1 doesn't always enable
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

$tmp = Join-Path ([IO.Path]::GetTempPath()) ("credible-install-" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null

try {
    Write-Host "Downloading $base/$asset"
    try {
        Invoke-WebRequest -UseBasicParsing -Uri "$base/$asset" -OutFile (Join-Path $tmp $asset)
        Invoke-WebRequest -UseBasicParsing -Uri "$base/checksums.txt" -OutFile (Join-Path $tmp 'checksums.txt')
    }
    catch {
        $requested = if ($Version) { $Version } else { 'latest' }
        throw "The download failed; check the version ($requested): $($_.Exception.Message)"
    }

    # Lines of sha256sum: '<hash>  <file>' (or '<hash> *<file>')
    $expected = Get-Content (Join-Path $tmp 'checksums.txt') |
        ForEach-Object { $parts = $_ -split '\s+', 2; if ($parts.Count -eq 2 -and $parts[1].TrimStart('*') -eq $asset) { $parts[0] } } |
        Select-Object -First 1
    if (-not $expected) {
        throw "checksums.txt has no entry for $asset"
    }
    $actual = (Get-FileHash -Algorithm SHA256 (Join-Path $tmp $asset)).Hash
    if ($actual -ne $expected) {
        throw "The checksum of $asset doesn't match (expected $expected, got $($actual.ToLowerInvariant()))"
    }

    Expand-Archive -Path (Join-Path $tmp $asset) -DestinationPath (Join-Path $tmp 'out')
    New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
    $exe = Join-Path $InstallDir 'credible.exe'
    # A running credible.exe can't be overwritten, but it can be renamed
    if (Test-Path $exe) {
        Move-Item -Path $exe -Destination "$exe.old" -Force
    }
    Copy-Item -Path (Join-Path $tmp 'out\credible.exe') -Destination $exe
    Remove-Item -Path "$exe.old" -Force -ErrorAction SilentlyContinue

    $installed = & $exe --version 2>$null
    Write-Host "Installed $installed to $exe"
}
finally {
    Remove-Item -Path $tmp -Recurse -Force -ErrorAction SilentlyContinue
}

# Put the directory on the PATH of the next pipeline steps, or of new terminals
if ($env:GITHUB_PATH) {
    Add-Content -Path $env:GITHUB_PATH -Value $InstallDir -Encoding utf8
}
elseif ($env:TF_BUILD) {
    Write-Host "##vso[task.prependpath]$InstallDir"
}
elseif (($env:PATH -split ';') -notcontains $InstallDir) {
    if ($AddToPath) {
        $userPath = [string] [Environment]::GetEnvironmentVariable('PATH', 'User')
        if (($userPath -split ';') -notcontains $InstallDir) {
            [Environment]::SetEnvironmentVariable('PATH', (($userPath.TrimEnd(';'), $InstallDir) -join ';').TrimStart(';'), 'User')
        }
        $env:PATH = "$env:PATH;$InstallDir"
        Write-Host "Added $InstallDir to your PATH; open a new terminal to use credible"
    }
    else {
        Write-Host "Add $InstallDir to your PATH, or run the script again with -AddToPath"
    }
}
