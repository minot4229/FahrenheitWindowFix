#Requires -Version 5.1
[CmdletBinding()]
param(
    [Alias('GamePath')][string] $GameDir,
    [string] $DgVoodooZip,
    [switch] $NonInteractive,
    [switch] $SkipMouseFix,
    [switch] $Uninstall
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$originalGame = '5D239E0E65A5AF4F7B6C51C94F4D4B3C14230B49DA70BC47018770E66BFD1BB6'
$legacyFixedGame = 'D7C84648ECE178E5CCB99ACA440F86D86198A8C69E322643C21D3A60F12AFE75'
$fixedGame = 'C786E909D52C94D2A5982CD514783609570F9F2DA8D7EF4577F19A1CCC34DEE7'
$archiveHash = '8F711A0CADD8D9B74A5092C2CC2805A07C5ACE9940D5ACD5E2EAF8007C979B9F'
$libraryHash = '3E536F76B998388D5BDFC977B7FB7182BD8B8FA788BAF52931986E18EA8402A8'
$tool = 'Fahrenheit Display.exe'
$config = 'dgVoodoo.conf'
$library = 'D3D9.dll'
$exe = 'FahrenheitSub.exe'
$ini = 'Fahrenheit.ini'

function Find-Kelvin {
    if ($GameDir) { return (Get-Item -LiteralPath $GameDir).FullName }
    $roots = @(
        (Get-ItemProperty -LiteralPath HKCU:\Software\Valve\Steam -Name SteamPath -ErrorAction SilentlyContinue |
            Select-Object -ExpandProperty SteamPath)
        (Get-ItemProperty -LiteralPath HKLM:\SOFTWARE\WOW6432Node\Valve\Steam -Name InstallPath -ErrorAction SilentlyContinue |
            Select-Object -ExpandProperty InstallPath)
        (Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Steam')
    )
    $libraries = foreach ($root in $roots) {
        $root
        $vdf = Join-Path $root 'steamapps\libraryfolders.vdf'
        if ([IO.File]::Exists($vdf)) {
            foreach ($line in [IO.File]::ReadLines($vdf)) {
                if ($line -match '^\s*"path"\s+"([^"]+)"') { $Matches[1].Replace('\\','\') }
            }
        }
    }
    $games = @($libraries | ForEach-Object {
        $path = [IO.Path]::Combine($_,'steamapps\common\Kelvin')
        if ([IO.File]::Exists([IO.Path]::Combine($path,$exe))) { (Get-Item -LiteralPath $path).FullName }
    } | Sort-Object -Unique)
    if ($games.Count -eq 1) { return $games[0] }
    if ($NonInteractive) { throw 'Could not select a single Steam installation. Supply -GameDir with the path to Kelvin.' }
    foreach ($path in $games) { Write-Host $path }
    $folder = (Read-Host 'Enter the full path to the Kelvin folder').Trim().Trim('"')
    if (!$folder) { throw 'No folder selected.' }
    return (Get-Item -LiteralPath $folder).FullName
}

function Assert-RegularFile([string] $File) {
    $item = Get-Item -LiteralPath $File -Force
    if ($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Expected a regular file at $File."
    }
}

function Get-Digest([string] $File) {
    Assert-RegularFile $File
    return (Get-FileHash -Algorithm SHA256 -LiteralPath $File).Hash
}

function Assert-Digest([string] $File, [string] $Expected) {
    if ((Get-Digest $File) -ne $Expected) { throw "SHA-256 mismatch for $File." }
}

function Replace-GameFile([string] $Source, [string] $Destination) {
    # Windows PowerShell converts a bare $null to an empty backup filename.
    [IO.File]::Replace($Source,$Destination,[System.Management.Automation.Language.NullString]::Value)
}

function Assert-Closed {
    foreach ($app in Get-Process -Name 'Fahrenheit','FahrenheitSub','Fahrenheit Display' -ErrorAction SilentlyContinue) {
        if (!$app.Path -or [IO.Path]::GetDirectoryName($app.Path) -eq $game.TrimEnd('\')) {
            throw 'Close Fahrenheit, its launcher and the display panel before continuing.'
        }
    }
}

function Get-GraphicsLibrary([string] $Destination) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $download = Join-Path $env:TEMP ('Fahrenheit-' + [Guid]::NewGuid().ToString('N') + '.zip')
    try {
        if ($DgVoodooZip) {
            $zip = (Get-Item -LiteralPath $DgVoodooZip).FullName
        } else {
            $zip = $download
            Write-Host 'Downloading dgVoodoo2 v2.87.8 from the developer on GitHub...'
            $asset = 'https://api.github.com/repos/dege-diosg/dgVoodoo2/releases/assets/902441576'
            $release = 'https://github.com/dege-diosg/dgVoodoo2/releases/download/v2.87.8/dgVoodoo2_87_8.zip'
            $curl = Join-Path $env:SystemRoot 'System32\curl.exe'
            $ok = $false
            if ([IO.File]::Exists($curl)) {
                foreach ($url in @($asset,$release)) {
                    & $curl --disable --proto '=https' --proto-redir '=https' --location --fail --connect-timeout 10 --max-time 60 --silent --show-error --user-agent 'FahrenheitWindowFix/1.0' --header 'Accept: application/octet-stream' --output $download $url
                    if ($LASTEXITCODE -eq 0) { $ok = $true; break }
                }
                if (!$ok) { throw 'Download failed. Supply the official ZIP with -DgVoodooZip.' }
            } else {
                Add-Type -AssemblyName System.Net.Http
                $client = [Net.Http.HttpClient]::new()
                try {
                    $client.MaxResponseContentBufferSize = 20MB
                    $client.DefaultRequestHeaders.UserAgent.ParseAdd('FahrenheitWindowFix/1.0')
                    $client.DefaultRequestHeaders.Accept.ParseAdd('application/octet-stream')
                    $request = $client.GetByteArrayAsync($release)
                    if (!$request.Wait(60000)) { throw 'Download timed out. Supply the official ZIP with -DgVoodooZip.' }
                    [IO.File]::WriteAllBytes($download,$request.GetAwaiter().GetResult())
                } finally { $client.Dispose() }
            }
        }
        Assert-Digest $zip $archiveHash
        $archive = [IO.Compression.ZipFile]::OpenRead($zip)
        try {
            $entry = $archive.GetEntry('MS/x86/D3D9.dll')
            if (!$entry) { throw 'Missing the 32-bit Direct3D 9 library.' }
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$Destination,$false)
        } finally { $archive.Dispose() }
        Assert-Digest $Destination $libraryHash
    } finally { if ([IO.File]::Exists($download)) { [IO.File]::Delete($download) } }
}

function Set-WindowedMode([string] $File) {
    # Edit exactly one ASCII byte so the INI's original encoding and line endings survive.
    $data = [IO.File]::ReadAllBytes($File)
    $options = [regex]::Matches([Text.Encoding]::ASCII.GetString($data), '(?im)^[ \t]*Fullscreen[ \t]*=[ \t]*([01])[ \t]*\r?$')
    if ($options.Count -ne 1) { throw 'Fahrenheit.ini has no unique Fullscreen setting. No changes applied.' }
    $data[$options[0].Groups[1].Index] = 48
    [IO.File]::WriteAllBytes($File,$data)
}

function Set-MouseFix([string] $File) {
    Assert-Digest $File $originalGame
    $data = [IO.File]::ReadAllBytes($File)
    if ([BitConverter]::ToString($data,0x1639CC,9) -ne '52-50-8B-CE-E8-EB-3C-ED-FF') {
        throw 'Unrecognized cursor positioning code.'
    }
    # Skip the per-frame Direct3D cursor warp. Keep the game's own hit testing.
    $data[0x1639CC] = 0xEB
    $data[0x1639CD] = 0x07
    [IO.File]::WriteAllBytes($File,$data)
    Assert-Digest $File $fixedGame
}

function Remove-Staging([string] $Dir) {
    # Never recurse or take paths from the journal.
    foreach ($name in @($library,$config,$tool,$exe,$ini,'FahrenheitSub.exe.orig','Fahrenheit.ini.orig','install.json')) {
        $file = Join-Path $Dir $name
        if ([IO.File]::Exists($file)) { [IO.File]::Delete($file) }
    }
    if (![IO.Directory]::GetFileSystemEntries($Dir).Length) { [IO.Directory]::Delete($Dir,$false) }
}

function Restore-GameFile([string] $Name, [string] $Before, [string[]] $After) {
    $dest = Join-Path $game $Name
    $source = Join-Path $backup ($Name + '.orig')
    if (Test-Path -LiteralPath $dest) {
        $present = Get-Digest $dest
        if ($present -eq $Before) { return }
        if ($present -notin $After) {
            # A game update or a manual edit takes precedence over our old copy.
            $saved = $dest + '.pre-windowfix-' + [Guid]::NewGuid().ToString('N') + '.bak'
            [IO.File]::Copy($source,$saved,$false)
            Write-Warning "Kept the changed $Name. The original backup is at $saved."
            return
        }
    }
    $temp = Join-Path $backup ([Guid]::NewGuid().ToString('N') + '.restore')
    [IO.File]::Copy($source,$temp,$false)
    try {
        Assert-Digest $temp $Before
        if ([IO.File]::Exists($dest)) {
            Assert-Digest $dest $present
            Replace-GameFile $temp $dest
        } else { [IO.File]::Move($temp,$dest) }
        Assert-Digest $dest $Before
    } finally { if ([IO.File]::Exists($temp)) { [IO.File]::Delete($temp) } }
}

function Read-InstallRecord {
    $dir = Get-Item -LiteralPath $backup -Force
    if (!$dir.PSIsContainer -or ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Unsafe backup folder.' }
    Assert-RegularFile $journal
    $state = [IO.File]::ReadAllText($journal) | ConvertFrom-Json
    if ($state.Format -cnotin @('FahrenheitWindowFix/1','FahrenheitWindowFix/2') -or $state.MouseFixed -isnot [bool]) {
        throw 'Unrecognized installation record. No changes made.'
    }
    foreach ($hash in @($state.OriginalIni,$state.WindowedIni,$state.Display,$state.Config)) {
        if ($hash -notmatch '^[A-F0-9]{64}$') { throw 'Invalid backup digest.' }
    }
    Assert-Digest (Join-Path $backup 'Fahrenheit.ini.orig') $state.OriginalIni
    if ($state.MouseFixed) {
        Assert-Digest (Join-Path $backup 'FahrenheitSub.exe.orig') $originalGame
    }
    return $state
}

function Update-MouseFix {
    $state = Read-InstallRecord
    $live = Join-Path $game $exe
    if (!$state.MouseFixed -or (Get-Digest $live) -ne $legacyFixedGame) {
        throw 'No matching v1.0.0 mouse patch found. Uninstall the previous version first.'
    }
    Assert-Digest (Join-Path $game $tool) $state.Display
    Assert-Digest (Join-Path $game $library) $libraryHash
    foreach ($name in @($config,$ini)) { Assert-RegularFile (Join-Path $game $name) }

    $id = [Guid]::NewGuid().ToString('N')
    $nextExe = Join-Path $backup ($id + '.exe.tmp')
    $nextRecord = Join-Path $backup ($id + '.json.tmp')
    try {
        [IO.File]::Copy((Join-Path $backup 'FahrenheitSub.exe.orig'),$nextExe,$false)
        Set-MouseFix $nextExe
        $state.Format = 'FahrenheitWindowFix/2'
        [IO.File]::WriteAllText($nextRecord,($state | ConvertTo-Json))
        Assert-Closed
        Assert-Digest $live $legacyFixedGame
        # Retire the v1 uninstaller before changing the EXE. An interrupted
        # upgrade can be retried with the old EXE and the new record.
        Replace-GameFile $nextRecord $journal
        Replace-GameFile $nextExe $live
        Assert-Digest $live $fixedGame
    } finally {
        foreach ($file in @($nextExe,$nextRecord)) {
            if ([IO.File]::Exists($file)) { [IO.File]::Delete($file) }
        }
    }
    Write-Host 'Updated the mouse fix. Your display settings are unchanged. Use the new Uninstall.cmd for removal.'
}

function Undo-WindowFix {
    Assert-Closed
    $state = Read-InstallRecord
    if ($state.MouseFixed) {
        Restore-GameFile $exe $originalGame @($legacyFixedGame,$fixedGame)
    }
    Restore-GameFile $ini $state.OriginalIni $state.WindowedIni
    $hashes = @{ $library = $libraryHash; $config = $state.Config; $tool = $state.Display }
    foreach ($name in @($library,$config,$tool)) {
        # A file still in staging never reached the game directory.
        if (Test-Path -LiteralPath (Join-Path $backup $name)) { continue }
        $file = Join-Path $game $name
        if (!(Test-Path -LiteralPath $file)) { continue }
        if ((Get-Digest $file) -eq $hashes[$name]) {
            [IO.File]::Delete($file)
        } elseif ($name -eq $config -and [IO.File]::ReadAllText($file).StartsWith('; Fahrenheit display settings')) {
            $saved = $file + '.saved-' + [Guid]::NewGuid().ToString('N')
            [IO.File]::Move($file,$saved)
            Write-Host "Kept your custom display settings at $saved."
        } else { Write-Warning "Left the modified file in place at $file." }
    }
    Remove-Staging $backup
}

$game = Find-Kelvin
$backup = Join-Path $game 'FahrenheitWindowFix.backup'
$journal = Join-Path $backup 'install.json'
Write-Host "Game folder is $game"
Assert-Closed
if ($Uninstall) {
    if (!(Test-Path -LiteralPath $journal)) { throw "No installation record found at $journal." }
    Undo-WindowFix
    Write-Host 'Fahrenheit Window Fix removed.'
    return
}
if (Test-Path -LiteralPath $backup) {
    if (!$SkipMouseFix -and (Test-Path -LiteralPath $journal)) {
        Update-MouseFix
        return
    }
    throw "Found $backup. Uninstall the previous version first."
}
foreach ($name in @($library,$config,$tool)) {
    if (Test-Path -LiteralPath (Join-Path $game $name)) { throw "Existing $name in the game folder. Move it aside before installing." }
}
foreach ($name in @($config,$tool)) { Assert-RegularFile (Join-Path $PSScriptRoot $name) }
foreach ($name in @('Fahrenheit.exe',$exe,$ini)) { Assert-RegularFile (Join-Path $game $name) }
$gameExe = Join-Path $game $exe
$gameIni = Join-Path $game $ini
if (!$SkipMouseFix -and (Get-Digest $gameExe) -ne $originalGame) {
    throw 'Unsupported or previously modified FahrenheitSub.exe. Use -SkipMouseFix for display settings only.'
}

# Prepare the full transaction, including backups, before touching game files.
$stage = Join-Path $game ('FahrenheitWindowFix-stage-' + [Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($stage)
try {
    Get-GraphicsLibrary (Join-Path $stage $library)
    foreach ($name in @($config,$tool)) {
        [IO.File]::Copy((Join-Path $PSScriptRoot $name),(Join-Path $stage $name),$false)
    }
    $originalIni = Join-Path $stage 'Fahrenheit.ini.orig'
    [IO.File]::Copy($gameIni,$originalIni,$false)
    [IO.File]::Copy($originalIni,(Join-Path $stage $ini),$false)
    Set-WindowedMode (Join-Path $stage $ini)
    if (!$SkipMouseFix) {
        $originalExe = Join-Path $stage 'FahrenheitSub.exe.orig'
        [IO.File]::Copy($gameExe,$originalExe,$false)
        [IO.File]::Copy($originalExe,(Join-Path $stage $exe),$false)
        Set-MouseFix (Join-Path $stage $exe)
    }
    $state = [ordered]@{
        Format = 'FahrenheitWindowFix/2'
        MouseFixed = !$SkipMouseFix
        OriginalIni = Get-Digest $originalIni
        WindowedIni = Get-Digest (Join-Path $stage $ini)
        Display = Get-Digest (Join-Path $stage $tool)
        Config = Get-Digest (Join-Path $stage $config)
    }
    [IO.File]::WriteAllText((Join-Path $stage 'install.json'),($state | ConvertTo-Json))
    Assert-Closed
    [IO.Directory]::Move($stage,$backup)
} catch {
    if ([IO.Directory]::Exists($stage)) { Remove-Staging $stage }
    throw
}

try {
    foreach ($name in @($config,$tool,$library)) {
        [IO.File]::Move((Join-Path $backup $name),(Join-Path $game $name))
    }
    Assert-Digest $gameIni $state.OriginalIni
    Replace-GameFile (Join-Path $backup $ini) $gameIni
    Assert-Digest $gameIni $state.WindowedIni
    if (!$SkipMouseFix) {
        Assert-Digest $gameExe $originalGame
        Replace-GameFile (Join-Path $backup $exe) $gameExe
        Assert-Digest $gameExe $fixedGame
    }
} catch {
    $reason = $_.Exception.Message
    try { Undo-WindowFix }
    catch { throw "Installation failed ($reason). Keep $backup and run Uninstall.ps1 to retry recovery. $($_.Exception.Message)" }
    throw "Installation rolled back. $reason"
}
Write-Host "Installed. Open $tool in the game folder."
if ($SkipMouseFix) { Write-Host 'The mouse patch was skipped.' }
Write-Host "Keep $backup until you uninstall."
