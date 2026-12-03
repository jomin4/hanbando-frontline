# 병합 전 로컬 검사: 클라우드 CI가 못 하는 Unity 에디터 검사(EditMode·PlayMode 테스트, Windows 빌드).
# 사용: pwsh tools/local-check.ps1 [-SkipBuild]
# Unity 에디터가 이 프로젝트를 열고 있으면 먼저 닫는다(unity close .).
param([switch]$SkipBuild)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
$out = 'Logs/local-check'
New-Item -ItemType Directory -Force $out | Out-Null

function Invoke-Step([string]$Name, [scriptblock]$Command) {
    Write-Host "== $Name"
    & $Command
    if ($LASTEXITCODE -ne 0) { throw "$Name 실패 (exit $LASTEXITCODE)" }
}

Invoke-Step 'EditMode 테스트' { unity test . --mode EditMode -o "$out/editmode.xml" }
Invoke-Step 'PlayMode 테스트' { unity test . --mode PlayMode -o "$out/playmode.xml" }
if (-not $SkipBuild) {
    Invoke-Step 'Windows 빌드' { unity build . --profile Windows -o Builds/Windows/HanbandoFrontline.exe }
}
Write-Host '로컬 검사 통과'
