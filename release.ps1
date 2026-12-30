# Builds what is given to users, in release/: the installer and the package that installed copies update from.
# The app folder in it also runs without installing.
# .NET is not in it: Windows does not have it either, so the installer and every update get it from Microsoft where it is missing.
# With -Steam it makes release/steam instead: a plain folder for Steam, which installs and updates it. .NET is in it, since
# Steam's own list may not have this version, and the voice program too, since a depot is one download.
param([string]$Version = '0.0.1-local', [switch]$Steam)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$folder = Join-Path $PSScriptRoot 'release'
$app = Join-Path $folder 'app'
if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
if ($Steam) {
    $app = Join-Path $folder 'steam'
    dotnet publish (Join-Path $PSScriptRoot 'PadShift.Lab') -c Release -r win-x64 --self-contained true -p:Version=$Version -p:Edition=Steam -o $app --nologo
    dotnet publish (Join-Path $PSScriptRoot 'PadShift.Platform.Windows.Voice') -c Release -r win-x64 --self-contained true -p:Version=$Version -o (Join-Path $app 'voice') --nologo
    Get-ChildItem $app -Filter *.pdb -Recurse | Remove-Item
    '{0,6:N1} MB  steam' -f ((Get-ChildItem $app -Recurse -File | Measure-Object Length -Sum).Sum / 1MB)
    return
}
# The voice program is a download of its own, for those who want it. PadShift only starts the one with this fingerprint.
$voice = Join-Path $folder 'voice'
$archive = Join-Path $folder 'PadShift-voice.zip'
dotnet publish (Join-Path $PSScriptRoot 'PadShift.Platform.Windows.Voice') -c Release -r win-x64 --self-contained false -p:Version=$Version -o $voice --nologo
Get-ChildItem $voice -Filter *.pdb | Remove-Item
Compress-Archive (Join-Path $voice '*') $archive -CompressionLevel Optimal
$print = (Get-FileHash $archive -Algorithm SHA256).Hash.ToLowerInvariant()
# Through the environment, since the command line would split it.
$env:VoiceArchive = "https://github.com/Liparakis/PadShift/releases/download/v$Version/|PadShift-voice.zip|$((Get-Item $archive).Length)|$print"
dotnet publish (Join-Path $PSScriptRoot 'PadShift.Lab') -c Release -r win-x64 --self-contained false -p:Version=$Version -o $app --nologo
Get-ChildItem $app -Filter *.pdb | Remove-Item
dotnet tool restore
# The check only looks inside Main, and PadShift calls Velopack from InstallHooks.
# The ID names the installed folder and must never change. One channel for all: betas differ only by their version.
dotnet vpk pack --packId PadShift --packTitle PadShift --packAuthors PadShift --packVersion $Version `
    --packDir $app --mainExe PadShift.exe --framework net10.0-x64-runtime --icon (Join-Path $PSScriptRoot 'PadShift.Lab/padshift.ico') `
    --skipVeloAppCheck --delta None --channel win --outputDir (Join-Path $folder 'packages')
$env:VoiceArchive = $null
Move-Item $archive (Join-Path $folder 'packages')
Get-ChildItem (Join-Path $folder 'packages') | ForEach-Object { '{0,6:N1} MB  {1}' -f ($_.Length / 1MB), $_.Name }
