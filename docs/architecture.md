# 아키텍처

「한반도 전선」의 코드 구조와 그렇게 나눈 이유입니다. 규칙의 원문은 [기획서](design/game-design.md) 5장(게임 규칙)과 8장(기술 구조)에 있습니다.

## 1. 설계 원칙
1. **규칙은 Unity 밖에.** 전략 규칙 전체를 Unity에 의존하지 않는 순수 C# 어셈블리 `Frontline.Core`에 둡니다(`noEngineReferences: true`, netstandard2.1, C# 9).
   - 에디터를 띄우지 않고 몇 초 안에 단위 테스트가 돕니다.
   - 클라우드 CI에서는 Unity 라이선스 없이 .NET만으로 규칙을 검사합니다.
   - AI 대 AI를 수십만 판 돌려 규칙의 불변식과 공정성을 확인할 수 있습니다.
2. **모든 행동은 명령 객체.** 사람, AI, 네트워크 상대(예정)가 같은 `Order`를 냅니다. 같은 명령이면 같은 경로로 검증되고 해석됩니다.
3. **데이터 주도.** 부대 정의, 지도, 수치는 ScriptableObject로 편집하고, 불러올 때 Core용 순수 데이터(`Scenario`)로 변환합니다.
4. **재현 가능한 난수.** Core는 시드를 받는 난수(`SeededRandom`, SplitMix64)만 씁니다. 같은 시드와 같은 명령이면 같은 결과가 나와서 테스트와 버그 재현이 쉽습니다.
5. **안개는 Core가 지킨다.** AI와 화면은 적 정보를 `FogView`로만 받습니다. 보이지 않는 적을 실수로 그리거나 AI가 몰래 보는 일을 구조로 막습니다.

## 2. 어셈블리 구성
```mermaid
graph TD
    Core["Frontline.Core<br/>규칙·상태·명령·안개·AI<br/>(Unity 의존 없음)"]
    Data["Frontline.Data<br/>ScriptableObject → Scenario 변환"]
    Battle["Frontline.Battle<br/>실시간 전투 (M2 예정)"]
    Net["Frontline.Net<br/>네트워크 어댑터 (M1-B 예정)"]
    Pres["Frontline.Presentation<br/>전략 화면, 메인 메뉴, UI"]
    Editor["Frontline.EditorTools<br/>씬·에셋 생성기"]
    TCore["Tests.EditMode<br/>Core 단위·시뮬레이션"]
    TUnity["Tests.EditModeUnity<br/>데이터 변환"]
    TPlay["Tests.PlayMode<br/>화면 흐름·입력·씬"]

    Data --> Core
    Battle --> Core
    Battle --> Data
    Net --> Core
    Pres --> Core
    Pres --> Data
    Pres --> Battle
    Editor --> Pres
    Editor --> Data
    TCore --> Core
    TUnity --> Data
    TUnity --> TCore
    TPlay --> Pres
```
화살표는 "참조한다"입니다. `Frontline.Core`는 아무것도 참조하지 않습니다. `DotnetTests/` 프로젝트는 `Core`와 `Tests.EditMode` 소스를 그대로 컴파일해 .NET에서 돌립니다.

## 3. Core 내부
| 폴더 | 역할 | 주요 타입 |
|---|---|---|
| `Model/` | 지도, 부대 정의, 규칙 수치, 게임 상태 | `MapDef`, `RulesConfig`, `Scenario`, `GameState`, `UnitState` |
| `Orders/` | 명령 5종과 검증 (적 위치를 보지 않음) | `Order`, `OrderSet`, `OrderValidator`, `OrderError` |
| `Rules/` | 턴 해석 단계별 규칙 | `Deployment`, `MovementPlanner`, `EngagementFinder`, `OutcomeApplier`, `RetreatPlanner`, `Cleanup`, `Supply`, `Victory` |
| `Battle/` | 자동 전투 판정 (직접 전투는 같은 인터페이스로 끼울 예정) | `IBattleResolver`, `AutoBattleResolver`, `BattleOutcome` |
| `Fog/` | 진영별 시야, 목격 기억, 전력 구간 | `FogView`, `FogMemory`, `StrengthBand` |
| `Ai/` | 전략 AI. 입력은 `AiContext`(안개 적용)뿐 | `IStrategyAi`, `RuleBasedAi`, `PassiveAi` |
| `Match/` | 한 판의 진행, 턴 보고서, 화면 없는 시뮬레이션 | `Match`, `TurnReport`, `Simulation` |
| `Random/` | 시드 난수 | `IRandom`, `SeededRandom` |

## 4. 한 턴의 해석 순서
두 플레이어가 동시에 명령을 내면 `Match.ResolveTurn()`이 아래 순서로 처리합니다(기획서 5.5, 5.7).

```mermaid
flowchart LR
    A["명령 검증<br/>OrderValidator"] --> B["동시 이동 계획<br/>MovementPlanner"]
    B --> C["교전 생성<br/>EngagementFinder"]
    C --> D["교전 판정<br/>IBattleResolver"]
    D --> E["결과 일괄 적용<br/>OutcomeApplier<br/>(손실·진입·복귀·후퇴)"]
    E --> F["정리<br/>Cleanup<br/>(점령·보급·보충·승리)"]
    F --> G["안개 갱신<br/>FogMemory"]
    G --> H["진영별 보고서<br/>TurnReport.FilterFor"]
```

설계에서 신경 쓴 점:
- **동시성.** 이동 계획과 교전 판정은 상태를 바꾸지 않습니다. 모든 교전이 "적용 전" 같은 상태를 보고 판정되고, 결과는 `OutcomeApplier`가 한꺼번에 적용합니다. 그래서 교전 처리 순서가 결과에 영향을 주지 않습니다.
- **진영 공정성.** 기갑의 연속 이동처럼 서로 영향을 주는 계산은 매 반복을 스냅샷 기준으로 계산합니다(고정점). 처리 순서 때문에 청군이 유리해지던 문제를 이렇게 없앴습니다. M1-A 최종 리뷰 때 일회성 검사 도구(저장소에는 넣지 않음)로 대칭 지도에서 무작위 명령 10만 판을 돌려, 승률이 50.3 : 49.7로 치우침이 없음을 확인했습니다.
- **불변식.** 적용이 끝나면 "한 지역에 양 진영 부대가 함께 있지 않다", "지역당 아군 3개 이하" 같은 조건을 검사하는 가드가 있습니다. 테스트는 공용 `Invariants.Check`로 같은 조건을 확인합니다.

## 5. 안개와 정보 흐름
- `FogMemory`가 진영마다 매 턴 시야를 관측하고, 시야에서 사라진 적은 "마지막 목격" 기억으로 남깁니다.
- `FogView`는 그 시점의 불변 스냅샷입니다. 적 전력은 정확한 수치 대신 `StrengthBand`(강·중·약)로만 보입니다.
- `AiContext`는 AI에게 자기 부대, 공개된 지역 소유, 자기 포인트, 그리고 `FogView`만 넘깁니다. AI는 규칙상 알 수 없는 정보로 판단할 수 없습니다.
- 화면은 `TurnReport.FilterFor(진영)`로 걸러진 보고서만 그립니다.
  - 알려진 한계: 걸러진 보고서에도 시야 밖 적의 일부 정보가 남아 있습니다. 화면에는 그리지 않지만, 보고서를 네트워크로 보내기 전(M1-B)에 고칩니다([#47](https://github.com/jomin4/hanbando-frontline/issues/47)).

## 6. 화면 계층 (Presentation)
- `StrategySession`은 MonoBehaviour가 아닌 일반 C# 클래스입니다. 매치, 플레이어 진영, 상대 AI, 단계별 타이머, 대기 중인 명령을 가지고 `Tick(초)`으로 진행합니다. 그래서 PlayMode 테스트가 시간을 직접 넣어 결정적으로 검사할 수 있습니다.
- `OrderInputController`는 "부대 선택 → 명령 선택 → 지역 선택" 입력 상태 기계입니다. 무효 명령은 저장하지 않고 한국어 이유(`OrderErrorText`)를 보여 줍니다.
- `StrategyScreen`(MonoBehaviour)은 세션의 이벤트를 받아 `MapView`, `HudView`, `ReportView`, `ResultView`를 다시 그립니다. UI는 실행 시 코드로 구성하고, 씬은 `StrategySceneBuilder`가 생성합니다.

## 7. 데이터
| 에셋 | 위치 | 변환 |
|---|---|---|
| 규칙 수치 | `Assets/_Project/Data/Rules` | `RulesData` → `RulesConfig` |
| 병과 3종 (보병, 기갑, 포병) | `Assets/_Project/Data/UnitTypes` | `UnitTypeData` → `UnitTypeDef` |
| 28개 지역 지도 | `Assets/_Project/Data/Maps/Korea28` | `MapData` → `MapDef` |
| 기본 시나리오 | `Assets/_Project/Data/Scenarios/Default` | `ScenarioConverter` → `Scenario` |

에셋은 `ScenarioAssetBuilder`가 코드로 생성합니다. 변환 결과는 EditMode 테스트(`Tests.EditModeUnity`)가 검사합니다.

## 8. CI와 검사의 분리
| 검사 | 어디서 | 이유 |
|---|---|---|
| Core 규칙 + EditMode (.NET) | GitHub Actions, PR마다 | Unity 없이 가능 (1번 원칙 덕분) |
| PlayMode 테스트, Windows 빌드 | 개발 PC, 병합 전 `tools/local-check.ps1` | Unity 6 Personal은 클라우드 러너에서 라이선스 활성화가 안 됨 |
| 태그 릴리스 (Windows·WebGL) | 개발 PC, `tools/release.ps1` | 위와 같음 |

자세한 명령은 [빌드와 테스트](build-and-test.md)에 있습니다.
