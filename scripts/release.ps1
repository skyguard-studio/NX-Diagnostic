# Tests, publishes and packs a version in artifacts\release.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$version = ([xml](Get-Content "$root\Directory.Build.props")).Project.PropertyGroup[0].Version
$release = "$root\artifacts\release"
$staging = "$release\NXDiagnostic-$version"

dotnet test "$root\NXDiagnostic.slnx" --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }

if (Test-Path $release) { Remove-Item $release -Recurse -Force }
dotnet publish "$root\src\NXDiagnostic.App" -c Release -o "$staging" --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }

# The licenses travel with the program. The driver's installer is already inside the executable.
Get-ChildItem $staging -Filter *.pdb | Remove-Item
Copy-Item "$root\THIRD-PARTY-NOTICES.md" $staging
if (Test-Path "$root\LICENSE") { Copy-Item "$root\LICENSE" $staging }
New-Item -ItemType Directory "$staging\third_party\pawnio" -Force | Out-Null
Copy-Item "$root\third_party\licenses" "$staging\third_party" -Recurse
Copy-Item "$root\third_party\pawnio\COPYING", "$root\third_party\pawnio\README.md" "$staging\third_party\pawnio"

$zip = "$staging.zip"
Compress-Archive $staging $zip
Get-FileHash "$staging\NXDiagnostic.exe", $zip | ForEach-Object { "$($_.Hash.ToLower())  $(Split-Path $_.Path -Leaf)" } |
    Set-Content "$release\SHA256SUMS.txt" -Encoding ascii
Get-Content "$release\SHA256SUMS.txt"
