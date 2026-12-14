# Builds OtoWake.exe with the C# compiler that ships with Windows. Nothing is downloaded.
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 `
    "/out:$PSScriptRoot\OtoWake.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "$PSScriptRoot\OtoWake.cs"
exit $LASTEXITCODE
