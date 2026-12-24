<#
.SYNOPSIS
    Turns on Caves of Qud's "Enable mods" and "Allow scripting mods" options, which Occular Mutation needs to run, and
    removes the mod's copy under its former name.

.DESCRIPTION
    The Accessibility Mod Manager runs this from the game folder after installing or updating Occular Mutation.

    Up to version 0.7.5 the mod was called Qud Access and lived in CoQ_Data\StreamingAssets\Mods\QudAccess. Its ID
    differs, so Qud would load both copies. That folder is removed when its manifest names the former ID.

    The script changes only the two options in LocalLow\Freehold Games\CavesOfQud\Local\PlayerOptions.json and keeps
    every other option. The first time it changes the file, the previous file is kept beside it as
    PlayerOptions.json.before-occularmutation. A file that Qud itself couldn't read is replaced. It works in Windows
    PowerShell 5.1 and in PowerShell 7.

.PARAMETER OptionsFile
    Another options file to change, for testing.

.PARAMETER GameFolder
    The game folder. The manager starts the script there.
#>
param([string] $OptionsFile, [string] $GameFolder = (Get-Location).Path)

$ErrorActionPreference = 'Stop'

# True when the folder is, or contains, a symbolic link or junction. Links are checked before they could be followed.
function Test-Link([string] $Path) {
    if ([IO.File]::GetAttributes($Path) -band [IO.FileAttributes]::ReparsePoint) { return $true }
    foreach ($entry in [IO.Directory]::GetFileSystemEntries($Path)) {
        $attributes = [IO.File]::GetAttributes($entry)
        if ($attributes -band [IO.FileAttributes]::ReparsePoint) { return $true }
        if (($attributes -band [IO.FileAttributes]::Directory) -and (Test-Link $entry)) { return $true }
    }
    return $false
}

$former = Join-Path $GameFolder 'CoQ_Data\StreamingAssets\Mods\QudAccess'
$formerManifest = Join-Path $former 'manifest.json'
if ((Test-Path -LiteralPath (Join-Path $GameFolder 'CoQ.exe')) -and (Test-Path -LiteralPath $formerManifest)) {
    $formerId = $null
    try { $formerId = ([IO.File]::ReadAllText($formerManifest) | ConvertFrom-Json).ID } catch { }
    if ($formerId -eq 'QudAccess') {
        if (Test-Link $former) {
            Write-Output "Delete $former yourself: it holds a link, so it was left alone. While it's there, Qud loads Qud Access as a second mod."
        }
        else {
            [IO.Directory]::Delete($former, $true)
            Write-Output "Removed Qud Access, the earlier name of this mod, from $former."
        }
    }
}

if (-not $OptionsFile) {
    $folders = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders'
    $localLow = (Get-ItemProperty -LiteralPath $folders -Name '{A520A1A4-1780-4FF6-BD18-167343C5AF16}' -ErrorAction SilentlyContinue).'{A520A1A4-1780-4FF6-BD18-167343C5AF16}'
    $localLow = if ($localLow) { [Environment]::ExpandEnvironmentVariables($localLow) } else { Join-Path (Split-Path -Parent $env:LOCALAPPDATA) 'LocalLow' }
    $OptionsFile = Join-Path $localLow 'Freehold Games\CavesOfQud\Local\PlayerOptions.json'
}

$values = [ordered]@{}
if (Test-Path -LiteralPath $OptionsFile) {
    $parsed = $null
    try { $parsed = [IO.File]::ReadAllText($OptionsFile) | ConvertFrom-Json } catch { }
    if ($parsed -is [Management.Automation.PSCustomObject]) {
        foreach ($property in $parsed.PSObject.Properties) { $values[$property.Name] = $property.Value }
    }
}

$modsOn = -not $values.Contains('OptionEnableMods') -or $values['OptionEnableMods'] -eq 'Yes'
if ($values['OptionAllowCSMods'] -eq 'Yes' -and $modsOn) {
    Write-Output "Scripting mods were already on in $OptionsFile."
    exit 0
}

$backup = "$OptionsFile.before-occularmutation"
if ((Test-Path -LiteralPath $OptionsFile) -and -not (Test-Path -LiteralPath $backup)) { Copy-Item -LiteralPath $OptionsFile -Destination $backup }

$values['OptionEnableMods'] = 'Yes'
$values['OptionAllowCSMods'] = 'Yes'
# The same layout Qud writes: one option per line.
$lines = foreach ($name in $values.Keys) { (ConvertTo-Json -InputObject ([string] $name) -Compress) + ':' + (ConvertTo-Json -InputObject $values[$name] -Compress) }
$text = "{`n" + ($lines -join ",`n") + "`n}"

New-Item -ItemType Directory -Force -Path (Split-Path -Parent $OptionsFile) | Out-Null
$temporary = "$OptionsFile.$([guid]::NewGuid().ToString('N')).tmp"
[IO.File]::WriteAllText($temporary, $text, (New-Object Text.UTF8Encoding $false))
Move-Item -LiteralPath $temporary -Destination $OptionsFile -Force
Write-Output "Turned on scripting mods in $OptionsFile."
