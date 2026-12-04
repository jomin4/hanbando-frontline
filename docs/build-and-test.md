# 빌드와 테스트

이 저장소를 받아서 실행·검사·빌드하는 방법입니다. 개발 PC 구성은 [개발 환경](dev-environment.md)에 있습니다.

## 준비물
| 도구 | 버전 | 필요한 경우 |
|---|---|---|
| Unity Editor | 6000.6.11f1 (Windows·WebGL 빌드 모듈) | 에디터 실행, PlayMode 테스트, 빌드 |
| Unity CLI | 1.0.1 | 명령줄 테스트·빌드 (`unity ...`) |
| .NET SDK | 10.x | Unity 없이 게임 규칙 테스트 (`dotnet test`) |
| Git LFS | 3.x | 이미지·폰트 등 큰 파일 받기 |

```powershell
git lfs install
git clone https://github.com/jomin4/hanbando-frontline.git
```

## 1. Unity 없이 규칙 테스트 (클라우드 CI와 같음)
게임 규칙(`Frontline.Core`)은 Unity에 의존하지 않으므로 .NET만으로 검사합니다. GitHub Actions의 `test` 작업이 PR마다 이 명령을 돌립니다.

```powershell
dotnet test DotnetTests/Frontline.Core.Tests/Frontline.Core.Tests.csproj
```

- `DotnetTests/` 프로젝트는 `Assets/_Project/Scripts/Core/**`와 `Assets/_Project/Tests/EditMode/**`를 그대로 컴파일합니다. 테스트 코드를 두 벌로 관리하지 않습니다.
- Unity 6 Personal 라이선스는 클라우드 러너에서 활성화할 수 없어서([기획서 8.5](design/game-design.md#85-빌드와-배포)), Unity가 필요한 검사는 아래 2번으로 개발 PC에서 돌립니다.

## 2. 병합 전 로컬 검사 (Unity 필요)
```powershell
pwsh tools/local-check.ps1
```
EditMode 테스트 → PlayMode 테스트 → Windows 빌드를 순서대로 돌리고, 결과를 `Logs/local-check/`에 남깁니다. 하나라도 실패하면 종료 코드가 0이 아닙니다. 모든 PR은 이 결과를 PR 댓글로 남긴 뒤 병합합니다.

개별 명령:
```powershell
unity test . --mode EditMode -o test-results-editmode.xml
unity test . --mode PlayMode -o test-results-playmode.xml
unity build . --profile Windows -o Builds/Windows/HanbandoFrontline.exe
unity build . --profile WebGL -o Builds/WebGL
```
- 빌드 프로필: `Assets/Settings/Build Profiles/` (`Windows`, `WebGL`)
- 에디터가 열려 있으면 배치 모드 명령이 실패할 수 있습니다. 먼저 `unity close .`

## 3. 씬과 데이터 다시 만들기
씬과 시나리오 에셋은 코드로 생성합니다. 손으로 고친 씬이 충돌하는 일을 막기 위해서입니다. 에디터 메뉴 `Frontline/Dev/...` 또는 배치 모드로 실행합니다.

```powershell
unity run . -- -executeMethod Frontline.EditorTools.BootSceneBuilder.Build
unity run . -- -executeMethod Frontline.EditorTools.StrategySceneBuilder.Build
unity run . -- -executeMethod Frontline.EditorTools.ScenarioAssetBuilder.BuildDefault
```

## 4. 태그 릴리스
```powershell
git tag vX.Y.Z; git push origin vX.Y.Z
git switch --detach vX.Y.Z
pwsh tools/release.ps1 -Tag vX.Y.Z
```
태그가 가리키는 커밋에서 Windows·WebGL 두 타깃을 새로 빌드해 zip으로 묶고, GitHub Release를 만들어 첨부합니다(릴리스 노트는 병합된 PR 목록으로 자동 생성). 버전 규칙은 [기여 규칙 5장](../CONTRIBUTING.md#5-버전과-태그-semver)을 따릅니다.

## 테스트 구성
| 테스트 | 위치 | 개수 (2026-12-04) | 도는 곳 |
|---|---|---|---|
| Core 규칙 + 시뮬레이션 | `Assets/_Project/Tests/EditMode` | 172 | 클라우드 CI(.NET), 로컬 |
| EditMode 전체 (위 + Unity 전용 데이터 변환 등) | `Tests/EditMode`, `Tests/EditModeUnity` | 194 | 로컬 |
| PlayMode (화면 흐름, 입력, 씬) | `Assets/_Project/Tests/PlayMode` | 54 | 로컬 |
