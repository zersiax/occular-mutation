<#
.SYNOPSIS
    Turns on Caves of Qud's "Enable mods" and "Allow scripting mods" options, which Qud Access needs to run.

.DESCRIPTION
    The Accessibility Mod Manager runs this after installing Qud Access. It changes only those two options in
    LocalLow\Freehold Games\CavesOfQud\Local\PlayerOptions.json and keeps every other option. The first time it
    changes the file, the previous file is kept beside it as PlayerOptions.json.before-qudaccess. A file that
    Qud itself couldn't read is replaced. It works in Windows PowerShell 5.1 and in PowerShell 7.

.PARAMETER OptionsFile
    Another options file to change, for testing.
#>
param([string] $OptionsFile)

$ErrorActionPreference = 'Stop'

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

$backup = "$OptionsFile.before-qudaccess"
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
