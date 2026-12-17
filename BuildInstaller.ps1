$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

if (Test-Path "publish-dist") { Remove-Item -Recurse -Force "publish-dist" }

Write-Host "1/2 - A compilar AST Studio v1.0.0 (win-x64, self-contained .NET 10, pt;en)..." -ForegroundColor Cyan
dotnet publish -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=false `
    -p:DebugType=none `
    -o "publish-dist"

$candidates = @(
    "C:\Program Files\Inno Setup 7\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 7\ISCC.exe",
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
)
$iscc = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "ISCC.exe (Inno Setup) nao encontrado. Instala o Inno Setup 7 e volta a correr este script." }

Write-Host "2/2 - A gerar instalador ASTStudio-Setup-v1.0.0.exe..." -ForegroundColor Cyan
& $iscc "ASTStudio.iss"

$outExe = Join-Path $PSScriptRoot "Installer\ASTStudio-Setup-v1.0.0.exe"
$sizeMb = [Math]::Round((Get-Item $outExe).Length / 1MB, 1)
Write-Host "`nInstalador pronto ($sizeMb MB): $outExe" -ForegroundColor Green
explorer.exe (Join-Path $PSScriptRoot "Installer")