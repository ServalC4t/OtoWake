# Builds the release files into .\dist: a zip, and an installer if Inno Setup 6 is installed.
$ErrorActionPreference = 'Stop'
$version = [regex]::Match((Get-Content "$PSScriptRoot\installer.iss" -Raw), '#define Version "([^"]+)"').Groups[1].Value

powershell -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\build.ps1"
if ($LASTEXITCODE -ne 0) { throw 'build failed' }

$dist = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$files = 'OtoWake.exe', 'README.md', 'README.ja.md', 'LICENSE' | ForEach-Object { Join-Path $PSScriptRoot $_ }
Compress-Archive -Path $files -DestinationPath "$dist\OtoWake-$version.zip" -Force

$iscc = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe" |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if ($iscc) {
    & $iscc /Q "$PSScriptRoot\installer.iss"
    if ($LASTEXITCODE -ne 0) { throw 'installer build failed' }
} else {
    Write-Warning 'Inno Setup 6 was not found, so no installer was built.'
}

Get-ChildItem $dist | ForEach-Object { '{0}  {1:N0} bytes  SHA256 {2}' -f $_.Name, $_.Length, (Get-FileHash $_.FullName).Hash }
