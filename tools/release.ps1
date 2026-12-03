# 태그 릴리스: Windows·WebGL 빌드를 새로 만들어 zip 두 개를 GitHub Release에 첨부한다.
# 클라우드 CI에서 Unity를 돌릴 수 없어(기획서 8.5) 개발 PC에서 실행한다.
#
# 사용:
#   git switch --detach v0.0.1      # 태그 커밋을 체크아웃
#   pwsh tools/release.ps1 -Tag v0.0.1
# Unity 에디터가 이 프로젝트를 열고 있으면 먼저 닫는다(unity close .).
param([Parameter(Mandatory)][string]$Tag)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)

function Assert-Exit([string]$What) {
    if ($LASTEXITCODE -ne 0) { throw "$What 실패 (exit $LASTEXITCODE)" }
}

# 1. 릴리스 조건: 깨끗한 작업 트리, HEAD = 태그 커밋, 게임 내 버전 = 태그 버전
if (git status --porcelain) { throw '커밋되지 않은 변경이 있습니다.' }
$tagCommit = git rev-list -n 1 $Tag 2>$null
if ($LASTEXITCODE -ne 0 -or -not $tagCommit) { throw "태그 $Tag 가 없습니다." }
if ($tagCommit -ne (git rev-parse HEAD)) { throw "HEAD가 $Tag 커밋이 아닙니다. 먼저: git switch --detach $Tag" }
$version = $Tag.TrimStart('v')
$bundle = (Select-String -Path ProjectSettings/ProjectSettings.asset -Pattern '^\s*bundleVersion:\s*(\S+)').Matches[0].Groups[1].Value
if ($bundle -ne $version) { throw "bundleVersion($bundle)과 태그 버전($version)이 다릅니다." }

# 2. 새로 빌드
foreach ($dir in 'Builds/Windows', 'Builds/WebGL', 'Builds/dist') {
    if (Test-Path $dir) { Remove-Item -Recurse -Force $dir }
}
unity build . --profile Windows -o Builds/Windows/HanbandoFrontline.exe; Assert-Exit 'Windows 빌드'
unity build . --profile WebGL -o Builds/WebGL; Assert-Exit 'WebGL 빌드'

# 3. zip 묶기. 배포하면 안 되는 폴더(BackUpThisFolder, DoNotShip)와 빌드 기록 파일은 뺀다.
#    WebGL zip은 itch.io 규칙대로 index.html이 zip 맨 위에 오게 한다.
New-Item -ItemType Directory Builds/dist | Out-Null
function New-Zip([string]$Source, [string]$Zip) {
    $items = Get-ChildItem $Source | Where-Object {
        $_.Name -notmatch 'BackUpThisFolder|DoNotShip' -and $_.Name -notlike '*.provenance.json'
    }
    Compress-Archive -Path $items.FullName -DestinationPath $Zip
}
$winZip = "Builds/dist/HanbandoFrontline-$Tag-windows.zip"
$webZip = "Builds/dist/HanbandoFrontline-$Tag-webgl.zip"
New-Zip 'Builds/Windows' $winZip
New-Zip 'Builds/WebGL' $webZip

# 4. GitHub Release
gh release create $Tag $winZip $webZip --verify-tag --title $Tag --generate-notes; Assert-Exit 'GitHub Release 생성'
gh release view $Tag --json url, assets --jq '.url, (.assets[] | "\(.name)  \(.size) bytes")'
