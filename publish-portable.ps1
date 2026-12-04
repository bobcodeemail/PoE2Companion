param(
    [string]$OutputDir = "$PSScriptRoot\dist\PoE2Companion-Portable"
)

$ErrorActionPreference = 'Stop'

# Ensure temp points to a writable local user temp directory
if (-not $env:LOCALAPPDATA) { $env:LOCALAPPDATA = [Environment]::GetFolderPath('LocalApplicationData') }
$safeTemp = Join-Path $env:LOCALAPPDATA 'Temp'
New-Item -ItemType Directory -Force -Path $safeTemp | Out-Null
$env:TEMP = $safeTemp
$env:TMP = $safeTemp

Write-Host "Publishing self-contained single-file PoE2Companion.exe -> $OutputDir" -ForegroundColor Cyan

if (Test-Path $OutputDir) {
    Remove-Item -Recurse -Force $OutputDir
}

dotnet publish "$PSScriptRoot\src\PoE2Companion.App\PoE2Companion.App.csproj" `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none `
    -p:DebugSymbols=false `
    -o $OutputDir

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

$exe = Join-Path $OutputDir 'PoE2Companion.exe'
$sizeMb = [Math]::Round((Get-Item $exe).Length / 1MB, 1)
Write-Host "Done! Portable single-file EXE created: $exe ($sizeMb MB)" -ForegroundColor Green
