$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'Windows C# compiler was not found.'
}

$root = Split-Path -Parent $PSScriptRoot
$outputDir = Join-Path $root 'outputs\JpegCapture'
New-Item -ItemType Directory -Force -Path $outputDir | Out-Null

& $compiler /nologo /target:winexe /optimize+ /platform:anycpu /win32icon:"$PSScriptRoot\JpegCapture.ico" `
    /reference:System.dll `
    /reference:System.Drawing.dll `
    /reference:System.Windows.Forms.dll `
    /out:"$outputDir\JpegCapture.exe" `
    "$PSScriptRoot\JpegCapture.cs"

if ($LASTEXITCODE -ne 0) {
    throw "Build failed with exit code $LASTEXITCODE"
}
