# Builds what is given to users, in release/: the installer and the package that installed copies update from.
# The app folder in it also runs without installing. Neither needs .NET.
param([string]$Version = '0.0.1-local')
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$folder = Join-Path $PSScriptRoot 'release'
$app = Join-Path $folder 'app'
if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
dotnet publish (Join-Path $PSScriptRoot 'PadShift.Lab') -c Release -r win-x64 --self-contained true -p:Version=$Version -o $app --nologo
Get-ChildItem $app -Filter *.pdb | Remove-Item
dotnet tool restore
# The check only looks inside Main, and PadShift calls Velopack from InstallHooks.
# The ID names the installed folder and must never change. One channel for all: betas differ only by their version.
dotnet vpk pack --packId StylonEnterprises.PadShift --packTitle PadShift --packAuthors 'Stylon Enterprises' --packVersion $Version `
    --packDir $app --mainExe PadShift.Lab.exe --icon (Join-Path $PSScriptRoot 'PadShift.Lab/padshift.ico') `
    --skipVeloAppCheck --delta None --channel win --outputDir (Join-Path $folder 'packages')
Get-ChildItem (Join-Path $folder 'packages') | ForEach-Object { '{0,6:N1} MB  {1}' -f ($_.Length / 1MB), $_.Name }
