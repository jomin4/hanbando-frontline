# 한반도 전선 (가제)

**한반도 지도 위에서 같은 병력으로 시작한 두 플레이어가 동시에 명령을 내리며 수 싸움을 하는 1대1 전략 게임**

[![ci](https://github.com/jomin4/hanbando-frontline/actions/workflows/ci.yml/badge.svg)](https://github.com/jomin4/hanbando-frontline/actions/workflows/ci.yml)
[![release](https://img.shields.io/github/v/release/jomin4/hanbando-frontline?include_prereleases&label=release)](https://github.com/jomin4/hanbando-frontline/releases)
![Unity](https://img.shields.io/badge/Unity-6000.6.11f1-black?logo=unity)
![C#](https://img.shields.io/badge/C%23-9.0-512BD4?logo=csharp)

![작전 단계 화면](docs/images/m1-strategy-orders.jpg)

> 실제 게임 회사가 기획 → 프로토타입 → 알파 → 베타 → 출시로 가는 흐름을 한 게임으로 끝까지 밟아 보는 프로젝트입니다. 문서, 이슈, PR, 태그, 릴리스를 실무와 같은 형식으로 남깁니다.

## 한눈에 보기
| 항목 | 내용 |
|---|---|
| 장르 | 1대1 동시 턴 전략 (부대가 맞붙으면 실시간 직접 전투, M2부터) |
| 엔진·언어 | Unity 6 (6000.6.11f1), URP 2D · C# 9 |
| 플랫폼 | Windows, 브라우저(WebGL). 출시 목표는 [itch.io](https://itch.io) |
| 진행 상태 | **M1-A 전략 프로토타입 완료**: AI 상대로 한 판을 끝까지 플레이할 수 있음 |
| 규모 (2026-12-04) | 게임 규칙 3,400줄 · 화면 2,600줄 · 테스트 5,200줄 / 테스트 248개 / 병합한 PR 23개 |
| 개발 방식 | 1인 프로젝트, AI 코딩 에이전트(Claude Code)와 협업 ([개발 과정](#개발-과정)) |

## 스크린샷
| 배치 단계 | 작전 단계 |
|---|---|
| ![배치 단계](docs/images/m1-strategy-deploy.jpg) | ![작전 단계](docs/images/m1-strategy-orders.jpg) |
| 상대 배치가 보이지 않는 상태에서 8개 부대를 자기 지역에 놓습니다. | 부대마다 명령을 하나씩 내립니다. 흰 화살표는 이동, 방패는 방어 명령입니다. |

## 게임 소개
**핵심 재미**
1. **수 싸움**: 상대 주력이 어디 있는지 모르는 채(전장의 안개) 배치하고, 돌파하고, 포위합니다.
2. **동시 턴의 긴장감**: 두 사람이 동시에 명령을 내고 한꺼번에 실행되므로, 상대의 다음 수를 읽어야 합니다.
3. **짧고 공정한 한 판**: 같은 병력으로 시작해 최대 12턴 안에 승부가 납니다.

**규칙 요약** (전체는 [기획서 5장](docs/design/game-design.md#5-게임-규칙))
- 지도: 28개 지역과 강. 청군(남)과 홍군(북)이 각자 사령부를 가집니다.
- 부대: 진영마다 8개. 보병, 기갑(평지로 두 칸 이동), 포병(인접 교전 포격 지원) 3종.
- 한 턴: 45초 동안 동시에 명령(이동, 방어, 보충, 포격 지원, 대기) → 모든 이동을 한꺼번에 실행 → 교전 판정 → 점령, 보급, 보충.
- 보급선이 끊긴 부대는 약해지고, 사령부를 잃거나 전멸하면 패배합니다. 12턴이 끝나면 점수로 가립니다.

## 기술적 특징
### 1. Unity와 분리된 규칙 엔진
게임 규칙 전체를 Unity에 의존하지 않는 순수 C# 어셈블리(`Frontline.Core`, netstandard2.1)에 두었습니다.
- 에디터 없이 몇 초 만에 규칙 테스트가 돕니다.
- Unity Personal 라이선스로는 클라우드 CI를 돌릴 수 없는 문제를, 규칙만 .NET으로 검사하는 방식으로 풀었습니다 ([개발 일지](docs/devlog.md#문제-클라우드-ci에서-unity를-돌릴-수-없다)).

### 2. 공정하고 재현 가능한 동시 턴 해석
- 이동 계획과 교전 판정은 상태를 바꾸지 않고, 결과는 한꺼번에 적용합니다. 교전 처리 순서가 결과를 바꾸지 않습니다.
- 서로 영향을 주는 이동은 스냅샷 기준 고정점 반복으로 계산해 진영 편향을 없앴습니다 ([#27](https://github.com/jomin4/hanbando-frontline/pull/27)).
- 시드 난수만 써서, 같은 시드와 같은 명령이면 같은 결과가 나옵니다. 버그를 그대로 재현할 수 있습니다.

### 3. 구조로 지키는 전장의 안개
AI와 화면은 적 정보를 `FogView`(보이는 적 + 마지막 목격 기억, 전력은 강·중·약 구간)로만 받습니다. 보이지 않는 적을 실수로 그리거나 AI가 몰래 보는 일을 타입 수준에서 막습니다.

### 4. 테스트로 설계한 화면 흐름
전략 화면의 상태(매치, 타이머, 대기 명령)는 MonoBehaviour가 아닌 일반 클래스 `StrategySession`에 두고 `Tick(초)`으로 진행합니다. 시간 초과, 연속 클릭, 항복 같은 흐름을 PlayMode 테스트가 결정적으로 검사합니다.

### 5. 규칙 기반 AI와 대량 시뮬레이션
AI는 거점 가치, 전력 비교, 보급 위험을 점수로 매겨 명령을 고릅니다. 화면 없는 `Simulation`으로 AI 대 AI를 돌려 규칙의 불변식과 균형을 확인합니다. 28개 지역 실제 지도 시뮬레이션이 작은 테스트 지도에서는 안 보이던 규칙 버그를 잡아내기도 했습니다 ([#41](https://github.com/jomin4/hanbando-frontline/pull/41)).

### 6. 데이터 주도
병과, 지도, 규칙 수치는 ScriptableObject로 편집하고, 불러올 때 Core용 순수 데이터로 변환합니다. 씬과 에셋은 에디터 도구가 코드로 생성해 병합 충돌을 줄였습니다.

## 아키텍처
```mermaid
graph LR
    Pres["Presentation<br/>전략 화면·메뉴"] --> Core["Core<br/>규칙·안개·AI<br/>(Unity 의존 없음)"]
    Pres --> Data["Data<br/>ScriptableObject 변환"]
    Data --> Core
    Battle["Battle<br/>실시간 전투 (M2)"] --> Core
    Net["Net<br/>네트워크 (M1-B)"] --> Core
```
한 턴의 해석 순서: 명령 검증 → 동시 이동 계획 → 교전 생성 → 교전 판정 → 결과 일괄 적용 → 점령·보급·승리 → 안개 갱신 → 진영별 보고서. 자세한 내용은 [아키텍처 문서](docs/architecture.md)에 있습니다.

## 개발 과정
**회사식 작업 흐름** ([기여 규칙](CONTRIBUTING.md))
- 모든 변경은 이슈 → 브랜치 → PR → 검사 → Squash merge로 들어갑니다. `main`에는 직접 푸시하지 않습니다.
- 커밋은 Conventional Commits(한국어 요약), 버전은 SemVer, 마일스톤마다 태그와 GitHub Release를 남깁니다.
- 검사: PR마다 클라우드 CI(.NET 규칙 테스트) + 병합 전 로컬 검사(Unity PlayMode 테스트, Windows 빌드).

**AI 코딩 에이전트와의 협업**
이 프로젝트는 Claude Code와 함께 만듭니다. 사람은 게임 방향과 기획을 승인하고, 계정·출시 같은 결정과 플레이 테스트를 맡습니다. 설계 초안, 구현, 리뷰는 AI 에이전트가 아래 절차로 진행하고, 모든 결과는 PR로 남깁니다.
1. 기획서 → 마일스톤별 구현 계획(작업마다 파일, 인터페이스, 먼저 쓸 테스트)
2. 작업마다: 실패하는 테스트 먼저 → 구현 → 독립된 리뷰어가 요구사항과 코드 품질을 따로 판정 → 지적 수정 후 재리뷰
3. 마일스톤 끝: 전체 변경을 한 번에 보는 최종 리뷰와 무작위 대량 시뮬레이션
4. 리뷰에서 나왔지만 미룬 항목과 에이전트가 대신 내린 결정은 이슈로 기록 ([#47](https://github.com/jomin4/hanbando-frontline/issues/47))

**문제 해결 사례** (전체는 [개발 일지](docs/devlog.md))
| 문제 | 해결 |
|---|---|
| 처리 순서 때문에 청군이 유리했다 | 스냅샷 기준 고정점 반복으로 순서 무관하게 ([#27](https://github.com/jomin4/hanbando-frontline/pull/27)) |
| 실제 지도에서만 드러난 정원 초과 버그 | AI 대 AI 시뮬레이션이 발견, 불변식 가드와 함께 수정 ([#41](https://github.com/jomin4/hanbando-frontline/pull/41)) |
| 같은 시드를 두 용도로 써서 첫 교전이 진영에 따라 치우침 | 진영 선택용 난수열 분리 ([#46](https://github.com/jomin4/hanbando-frontline/pull/46)) |
| 버튼 더블 클릭으로 한 턴이 명령 없이 넘어감 | 단계 전환 직후 0.5초 입력 보호, 결정적 테스트 ([#46](https://github.com/jomin4/hanbando-frontline/pull/46)) |

## 로드맵
| 마일스톤 | 내용 | 상태 |
|---|---|---|
| M0 기반 세팅 | 저장소, 형상관리, Unity 프로젝트, CI, 빌드 | ✅ [`v0.0.1`](https://github.com/jomin4/hanbando-frontline/releases/tag/v0.0.1) |
| M1-A 전략 프로토타입 | 게임 규칙 전체, AI, 임시 전략 화면 | ✅ 완료 |
| M1-B 네트워크 시험 | Relay WebSocket으로 Windows ↔ WebGL 접속 시험 | ⏳ 다음 (`v0.1.0`) |
| M2 전투 프로토타입 | 실시간 직접 전투 씬 | |
| M3 버티컬 슬라이스 | 전략과 직접 전투 연결, 정식 UI | |
| M4 온라인 알파 | 방 코드로 온라인 한 판 | |
| M5 베타 | 콘텐츠 완성, 튜토리얼, 밸런싱 | |
| M6 출시 | itch.io 공개 (`v1.0.0`) | |

## 실행해 보기
현재 공개 릴리스(`v0.0.1`)는 부트 화면만 있습니다. 전략 프로토타입은 소스에서 실행합니다. 설치와 명령은 [빌드와 테스트](docs/build-and-test.md)를 보세요.

1. Unity 6000.6.11f1로 프로젝트를 엽니다 (Git LFS 필요).
2. `Assets/_Project/Scenes/Boot.unity`를 열고 Play를 누르거나, `unity build . --profile Windows -o Builds/Windows/HanbandoFrontline.exe`로 빌드합니다.

**조작법 (임시 전략 화면)**
1. 메인 메뉴에서 **AI 대전**을 누릅니다(진영은 무작위).
2. 배치 단계: 자기 지역을 누르면 부대가 차례로 놓입니다. **배치 완료**를 누르거나 시간이 끝나면 시작합니다.
3. 작전 단계: **부대 카드 → 명령(이동·방어·보충·포격 지원·대기) → 지역**. 기갑은 평지로 두 칸까지 고를 수 있고, 첫 칸만 가려면 **이동 확정**을 누릅니다.
4. **준비 완료**를 누르면(시간이 끝나도 자동) 턴이 진행되고, 결과는 오른쪽 아래에 나옵니다.
5. **항복**은 두 번 눌러야 확정됩니다. 끝나면 **다시 하기** 또는 **메인 메뉴**.

## 저장소 구조
```
Assets/_Project/
├── Scripts/
│   ├── Core/            게임 규칙 (Unity 의존 없음): Model, Orders, Rules, Battle, Fog, Ai, Match
│   ├── Data/            ScriptableObject 정의와 Core 변환기
│   ├── Presentation/    전략 화면, 메인 메뉴, UI
│   ├── Battle/ Net/     실시간 전투(M2), 네트워크(M1-B) 자리
├── Editor/              씬·시나리오·폰트 에셋 생성기
├── Tests/               EditMode(Core), EditModeUnity(데이터), PlayMode(화면)
├── Data/                규칙 수치, 병과, 28개 지역 지도, 시나리오
└── Scenes/              Boot, Strategy (코드로 생성)
DotnetTests/             Unity 없이 Core 테스트를 돌리는 .NET 프로젝트 (클라우드 CI)
tools/                   로컬 검사, 릴리스 스크립트
docs/                    기획서, 계획, 아키텍처, 개발 일지
```

## 문서
| 문서 | 내용 |
|---|---|
| [기획서](docs/design/game-design.md) | 게임 규칙, 범위, 마일스톤, 기술 구조 |
| [아키텍처](docs/architecture.md) | 어셈블리 구성, 턴 해석 순서, 안개와 정보 흐름 |
| [개발 일지](docs/devlog.md) | 마일스톤별 진행과 문제 해결 사례 |
| [빌드와 테스트](docs/build-and-test.md) | 실행, 테스트, 빌드, 릴리스 명령 |
| [기여 규칙](CONTRIBUTING.md) | 작업 흐름, 브랜치·커밋·PR 규칙 |
| [문서 지도](docs/README.md) | 전체 문서 목록과 구현 계획 |

## 크레딧과 라이선스
- 폰트: Noto Sans KR (SIL Open Font License 1.1). 전체 목록은 [크레딧](docs/credits.md).
- 지명은 실제 지명을 쓰지만, 진영(청군·홍군)과 전투는 모두 가상입니다.
- 코드 라이선스: 미정 (출시 전에 결정)
