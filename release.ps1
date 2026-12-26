# Builds the folder that is given to users, in release/. It needs no .NET on their computer, and no installer:
# copying the folder installs PadShift, and deleting it removes it. Profiles stay in Documents. Turn off Start with Windows first,
# or a line without any effect stays in the list of startup apps.
$ErrorActionPreference = 'Stop'
$folder = Join-Path $PSScriptRoot 'release'
if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
dotnet publish (Join-Path $PSScriptRoot 'PadShift.Lab') -c Release -r win-x64 --self-contained true -o $folder --nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Get-ChildItem $folder -Filter *.pdb | Remove-Item
'{0:N0} MB in {1}' -f ((Get-ChildItem $folder -Recurse | Measure-Object Length -Sum).Sum / 1MB), $folder
