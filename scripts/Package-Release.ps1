#requires -Version 7.4
<#
.SYNOPSIS
    Builds the Occular Mutation release downloads.

.DESCRIPTION
    Downloads the pinned Prism releases once into obj\prism and checks their SHA-256, builds the Windows installer
    around the mod's files, runs the installer checks, then writes to the output folder:

    - OccularMutation-Installer.exe, the Windows installer. It carries the mod files and Prism.
    - OccularMutation-v<Version>.zip, the installer plus the mod laid out for extracting into the game folder by hand.
    - OccularMutation-v<Version>-linux.zip, setup.sh and the mod with Prism's Linux library, in an OccularMutation-linux folder.
    - OccularMutation-v<Version>-amm.zip, for the Accessibility Mod Manager on Windows. It runs Enable-ScriptingMods.ps1 after installing.

    Entries are sorted and carry a fixed timestamp, and the installer build is deterministic, so the same source gives
    the same files.

.PARAMETER Version
    The release version. It must match Version in OccularMutation\manifest.json.

.EXAMPLE
    pwsh -File .\scripts\Package-Release.ps1 -Version 0.7.6
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Version,
    [string] $OutputDir = (Join-Path (Split-Path -Parent $PSScriptRoot) 'dist')
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$utf8 = [Text.UTF8Encoding]::new($false)
$modFolder = 'CoQ_Data/StreamingAssets/Mods/OccularMutation'

$manifestVersion = (Get-Content -LiteralPath "$root\OccularMutation\manifest.json" -Raw | ConvertFrom-Json).Version
if ($manifestVersion -ne $Version) { throw "Version $Version does not match OccularMutation\manifest.json ($manifestVersion)." }
if ([IO.File]::ReadAllText("$root\linux\setup.sh").Contains("`r")) { throw 'linux\setup.sh has Windows line endings. Check it out with LF endings.' }

# Windows keeps the Prism 0.17.3 the mod was tested with. Linux needs 0.18 or later, which loads Speech Dispatcher and
# Spiel only when they are installed instead of requiring both.
$prismReleases = @(
    @{ Name = 'windows'; Url = 'https://github.com/ethindp/prism/releases/download/v0.17.3/prism-windows-x64.zip'; Sha256 = '9a44e81f2caa8f1bf804c182f39a7a415f8b82d6032f4fe686e145a3d09dbb2f'; Library = 'dynamic/release/bin/prism.dll'; Target = 'prism.dll' }
    @{ Name = 'linux'; Url = 'https://github.com/ethindp/prism/releases/download/v0.18.4/prism-linux-x64.zip'; Sha256 = 'a779b010d291f6148a2b99d4459fb92547a1715922296b4b86ee135318d1356d'; Library = 'dynamic/release/lib/libprism.so'; Target = 'libprism.so' }
)
$cache = Join-Path $root 'obj\prism'
New-Item -ItemType Directory -Force -Path $cache | Out-Null

function Get-Bytes($Source) { if ($Source -is [byte[]]) { , $Source } else { , [IO.File]::ReadAllBytes($Source) } }

# Path in the archive -> source file or bytes, for the mod folder and the Prism files of one platform.
function Get-ModFiles($Prism) {
    $zip = Join-Path $cache (Split-Path -Leaf ([uri] $Prism.Url).AbsolutePath).Replace('.zip', "-$($Prism.Sha256.Substring(0, 12)).zip")
    if (!(Test-Path -LiteralPath $zip)) {
        Invoke-WebRequest -Uri $Prism.Url -OutFile "$zip.part"
        Move-Item -LiteralPath "$zip.part" -Destination $zip
    }
    if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant() -ne $Prism.Sha256) { throw "$zip failed its checksum." }
    $files = [ordered]@{}
    foreach ($file in Get-ChildItem -LiteralPath "$root\OccularMutation" -Recurse -File) {
        $files[[IO.Path]::GetRelativePath("$root\OccularMutation", $file.FullName).Replace('\', '/')] = $file.FullName
    }
    foreach ($name in 'README.md', 'LICENSE', 'THIRD_PARTY_NOTICES.md') { $files[$name] = "$root\$name" }
    $archive = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        foreach ($entry in $archive.Entries) {
            $target = if ($entry.FullName -eq $Prism.Library) { "Native/$($Prism.Target)" }
                elseif ($entry.FullName -eq 'NOTICE') { 'Native/NOTICE' }
                elseif ($entry.FullName -like 'LICENSES/?*' -and !$entry.FullName.EndsWith('/')) { "Native/$($entry.FullName)" }
            if (!$target) { continue }
            $stream = $entry.Open(); $memory = [IO.MemoryStream]::new()
            try { $stream.CopyTo($memory) } finally { $stream.Dispose() }
            $files[$target] = $memory.ToArray()
        }
    }
    finally { $archive.Dispose() }
    if (!$files.Contains("Native/$($Prism.Target)")) { throw "$($Prism.Library) is missing from $zip." }
    $files
}

function New-ReleaseZip {
    param([string] $Destination, [System.Collections.IDictionary] $Entries)
    $fixedTime = [DateTimeOffset]::new(2026, 1, 1, 0, 0, 0, [TimeSpan]::Zero)
    [string[]] $names = @($Entries.Keys)
    [Array]::Sort($names, [StringComparer]::Ordinal)
    $stream = [IO.File]::Create($Destination)
    try {
        $zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($name in $names) {
                $bytes = Get-Bytes $Entries[$name]
                $entry = $zip.CreateEntry($name, [IO.Compression.CompressionLevel]::Optimal)
                $entry.LastWriteTime = $fixedTime
                $output = $entry.Open()
                try { $output.Write($bytes, 0, $bytes.Length) } finally { $output.Dispose() }
            }
        }
        finally { $zip.Dispose() }
    }
    finally { $stream.Dispose() }
}

$windowsMod = Get-ModFiles $prismReleases[0]
$linuxMod = Get-ModFiles $prismReleases[1]

# The installer embeds the files with a checksum list, which it checks before writing anything.
$payload = Join-Path $root "obj\installer-payload-$([guid]::NewGuid().ToString('N'))"
$checksums = foreach ($name in $windowsMod.Keys) {
    $relative = "$modFolder/$name"
    $destination = Join-Path $payload $relative.Replace('/', '\')
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $destination) | Out-Null
    [IO.File]::WriteAllBytes($destination, (Get-Bytes $windowsMod[$name]))
    '{0}  {1}' -f (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash.ToLowerInvariant(), $relative
}
[IO.File]::WriteAllText("$payload\SHA256SUMS.txt", ($checksums -join "`n") + "`n")
try {
    dotnet build "$root\installer\OccularMutation.Installer.csproj" -c Release "-p:PayloadDir=$payload" "-p:Version=$Version" -nologo -v:q
    if ($LASTEXITCODE) { throw 'The installer build failed.' }
}
finally { Remove-Item -LiteralPath $payload -Recurse -Force }
$built = "$root\installer\bin\Release\net48\OccularMutation-Installer.exe"
if ((Get-Item -LiteralPath $built).VersionInfo.ProductVersion -ne $Version) { throw 'The installer does not carry the release version.' }

dotnet build "$root\installer\tests\InstallerChecks.csproj" -c Release -nologo -v:q
if ($LASTEXITCODE) { throw 'The installer checks did not build.' }
& "$root\installer\tests\bin\Release\net48\InstallerChecks.exe" $built
if ($LASTEXITCODE) { throw "$LASTEXITCODE installer checks failed." }

New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
$installer = Join-Path $OutputDir 'OccularMutation-Installer.exe'
Copy-Item -LiteralPath $built -Destination $installer -Force

$manualEntries = [ordered]@{ 'OccularMutation-Installer.exe' = $built }
foreach ($name in $windowsMod.Keys) { $manualEntries["$modFolder/$name"] = $windowsMod[$name] }
$manual = Join-Path $OutputDir "OccularMutation-v$Version.zip"
New-ReleaseZip -Destination $manual -Entries $manualEntries

$linuxEntries = [ordered]@{ 'OccularMutation-linux/setup.sh' = "$root\linux\setup.sh"; 'OccularMutation-linux/README.md' = "$root\README.md" }
foreach ($name in $linuxMod.Keys) { $linuxEntries["OccularMutation-linux/OccularMutation/$name"] = $linuxMod[$name] }
$linux = Join-Path $OutputDir "OccularMutation-v$Version-linux.zip"
New-ReleaseZip -Destination $linux -Entries $linuxEntries

$manifest = [ordered]@{
    gameId         = 'caves-of-qud'
    pluginId       = 'zersiax'
    modVersion     = $Version
    targetPlatform = $null
    protonLaunch   = $null
    xivLauncher    = $null
    installActions = @([ordered]@{ type = 'copyFolder'; sourceDir = $modFolder; targetDir = $modFolder })
    dependencies   = @()
    verify         = @()
    preInstall     = $null
    postInstall    = [ordered]@{
        executable          = 'files/scripts/Enable-ScriptingMods.ps1'
        what                = "Turns on Caves of Qud's Enable mods and Allow scripting mods options and keeps every other option. If the game folder still has the mod under its former name, Qud Access, it removes that copy."
        why                 = "Caves of Qud runs a mod that contains scripts, such as Occular Mutation, only while Allow scripting mods is on, and without speech a blind player can't reach that option. A leftover Qud Access copy would load as a second mod and speak everything twice."
        modifies            = 'PlayerOptions.json in AppData\LocalLow\Freehold Games\CavesOfQud\Local. The first time, the previous file is kept beside it as PlayerOptions.json.before-occularmutation. Removes the CoQ_Data\StreamingAssets\Mods\QudAccess folder from the game folder when its manifest names the Qud Access ID.'
        needsAdmin          = $false
        failureFatal        = $true
        runOnUpdate         = $true
        installToGameFolder = $false
        runFromGameFolder   = $true
    }
    postUninstall  = $null
}
$managerEntries = [ordered]@{
    'manifest.json'                        = $utf8.GetBytes(($manifest | ConvertTo-Json -Depth 10) + "`n")
    'files/scripts/Enable-ScriptingMods.ps1' = "$root\scripts\Enable-ScriptingMods.ps1"
}
foreach ($name in $windowsMod.Keys) { $managerEntries["files/$modFolder/$name"] = $windowsMod[$name] }
$managed = Join-Path $OutputDir "OccularMutation-v$Version-amm.zip"
New-ReleaseZip -Destination $managed -Entries $managerEntries

foreach ($file in $installer, $manual, $linux, $managed) {
    '{0}  {1}' -f (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant(), (Split-Path -Leaf $file)
}
