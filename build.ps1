$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$msbuild = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe"

if (-not (Test-Path $msbuild)) {
  throw "MSBuild (.NET Framework 4.x) não encontrado em $msbuild"
}

# O executável fica bloqueado enquanto o app roda: encerra a instância atual antes de recompilar.
Get-Process -Name VolumeIsland -ErrorAction SilentlyContinue | Stop-Process -Force

& $msbuild "$root\VolumeIsland.csproj" /nologo /p:Configuration=Release /v:minimal
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "Build concluído com sucesso: $root\bin\Release\VolumeIsland.exe" -ForegroundColor Green
