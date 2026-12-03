# 한반도 전선 (가제)

한반도 지도 위에서 **같은 병력으로 시작한 두 플레이어**가 배치와 기동으로 수 싸움을 하고, 부대가 맞붙으면 **두 사람이 직접 그 전투에 들어가 실시간으로 지휘하며 싸우는** 1대1 전략 게임입니다.

- 엔진: Unity 6000.6.11f1 (URP 2D) / C#
- 출시 목표: [itch.io](https://itch.io) — Windows 다운로드판 + 브라우저(WebGL)판
- 진행 상태: **M1-A 전략 프로토타입 완료 — AI 대전 한 판 플레이 가능** → 다음은 M1 네트워크 시험

## 조작법 (임시 전략 화면)
1. 메인 메뉴에서 **AI 대전**을 누릅니다(진영은 무작위).
2. 배치 단계: 자기 지역을 누르면 부대가 차례로 놓입니다. **배치 완료**를 누르거나 시간이 끝나면 시작합니다.
3. 작전 단계: **부대 카드 클릭 → 명령(이동·방어·보충·포격 지원·대기) → 지역 클릭**. 기갑은 평지로 두 칸까지 고를 수 있고, 첫 칸만 가려면 **이동 확정**을 누릅니다.
4. 명령을 다 내렸으면 **준비 완료**(시간이 끝나도 자동 진행). 턴 결과는 오른쪽 아래에 나옵니다.
5. **항복**은 두 번 눌러야 합니다. 끝나면 결과 화면에서 **다시 하기** 또는 **메인 메뉴**.

## 문서
| 문서 | 내용 |
|---|---|
| [기획서](docs/superpowers/specs/2026-12-03-hanbando-frontline-design.md) | 게임 규칙, 범위, 마일스톤, 기술 구조 |
| [M0 작업 계획](docs/superpowers/plans/2026-12-03-m0-foundation.md) | 기반 세팅 단계별 계획 |
| [개발 환경](docs/개발환경.md) | 개발 PC와 도구 구성 |
| [크레딧](docs/credits.md) | 외부 에셋 출처와 라이선스 |

## 검사와 빌드
- 클라우드 CI(`test`): Unity 없이 .NET으로 게임 규칙과 EditMode 테스트를 검사합니다.
  ```powershell
  dotnet test DotnetTests/Frontline.Core.Tests/Frontline.Core.Tests.csproj
  ```
- 병합 전 로컬 검사(Unity CLI 필요): `pwsh tools/local-check.ps1`
- 태그 릴리스(Unity CLI 필요): `pwsh tools/release.ps1 -Tag vX.Y.Z`

개별 명령:
```powershell
unity test . --mode EditMode -o test-results-editmode.xml
unity test . --mode PlayMode -o test-results-playmode.xml
unity build . --profile Windows -o Builds/Windows/HanbandoFrontline.exe
unity build . --profile WebGL -o Builds/WebGL
```
- 빌드 프로필: `Assets/Settings/Build Profiles/` (`Windows`, `WebGL`)
- 부트 씬과 한국어 폰트 에셋은 에디터 메뉴 `Frontline/Dev/...` 또는 배치 모드로 다시 만들 수 있습니다.
  ```powershell
  unity run . -- -executeMethod Frontline.EditorTools.BootSceneBuilder.Build
  ```

## 라이선스
미정 (출시 전 결정)
