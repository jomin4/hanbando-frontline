# M1-A 전략 프로토타입 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 전략 규칙 전체를 Unity 없는 `Frontline.Core`에 테스트 우선으로 구현하고, 임시 지도 화면에서 사람이 규칙 기반 AI를 상대로 자동 전투만으로 한 판(최대 12턴)을 끝까지 플레이할 수 있게 한다.

**Architecture:** 규칙은 `Frontline.Core`(엔진 비의존, .NET Standard 2.1)에 순수 함수형 단계로 나눈다: 명령 검증 → 이동 계획 → 교전 생성 → 판정 → 결과 일괄 적용 → 정리. `Match`가 이 단계를 묶고, 사람·AI·(나중에) 네트워크가 같은 `OrderSet`을 넣는다. 수치·지도는 `Frontline.Data`의 ScriptableObject가 원본이고 변환기로 Core 객체를 만든다. 화면(`Frontline.Presentation`)은 얇게 두고, 화면 없는 C# 클래스(`StrategySession`, `OrderInputController`)에 흐름을 모아 PlayMode에서 테스트한다.

**Tech Stack:** Unity 6000.6.11f1, C# 9, NUnit, uGUI + TextMeshPro, Input System(UI 입력 모듈), .NET 10 SDK(클라우드 CI의 dotnet test)

**Spec:** [`docs/design/game-design.md`](../design/game-design.md) (특히 5장 규칙, 7장 AI, 8장 기술 구조, 11장 M1). 네트워크 일회성 시험(M1의 두 번째 절반)은 이 계획의 범위가 아니며 별도 계획 M1-B로 진행한다. `v0.1.0` 태그는 M1-A와 M1-B가 모두 끝난 뒤 붙인다. 직접/자동 선택(5.8)과 직접 전투권은 직접 전투가 생기는 M3에서 연결하고, M1의 모든 교전은 자동 전투로 판정한다(스펙 11장 M1 "자동 전투만으로").

> 문서 경로 안내: 2026-12-04 문서 정리 때 `docs/superpowers/` 아래 파일을 `docs/design/`, `docs/plans/`로 옮겼습니다. 본문의 경로는 새 위치로 고쳤습니다.

## Global Constraints

- 엔진 Unity 6000.6.11f1, URP 2D. 새 패키지 추가 없음 (uGUI·TMP·Input System은 이미 설치됨).
- `Frontline.Core`는 `noEngineReferences: true` 유지. .NET Standard 2.1 + C# 9로 컴파일되어야 한다(클라우드 CI가 강제). **`record`, `init` 접근자 금지**(netstandard2.1에 `IsExternalInit` 없음). `System.Random.Shared`, `PriorityQueue`, `MaxBy` 등 .NET 6+ API 금지.
- **수치 하드코딩 금지**: 규칙 수치는 모두 `RulesConfig`에서 읽는다(스펙 5장 머리말). 테스트는 `RulesConfig.Default()`의 값을 쓴다.
- Core의 무작위는 `IRandom`만 쓴다(스펙 8.1-4). 사전·해시 순회 순서에 결과가 의존하면 안 된다: 반복은 항상 유닛 id·지역 id 오름차순으로 정렬해서 한다.
- 진영 이름: 코드 `Faction.Blue` = 청군, `Faction.Red` = 홍군. UI 텍스트는 한국어.
- 테스트 위치: 엔진 비의존 테스트는 `Assets/_Project/Tests/EditMode/`(dotnet CI가 이 폴더를 그대로 컴파일, `UnityEngine` 사용 금지). Unity가 필요한 EditMode 테스트(ScriptableObject, AssetDatabase)는 `Assets/_Project/Tests/EditModeUnity/`. 씬 테스트는 `Assets/_Project/Tests/PlayMode/`.
- 작업 흐름(CONTRIBUTING): 태스크마다 이슈 1개(마일스톤 `M1 전략 프로토타입 + 네트워크 시험`, 라벨 `type:feature` + 해당 `area:*`), 브랜치 `<type>/<이슈>-<설명>`, PR 1개, Squash merge. 병합 전 `pwsh tools/local-check.ps1` 통과와 결과를 PR에 기록. Unity 에디터가 프로젝트를 열고 있으면 배치 명령 전에 `unity close .`.
- 커밋 메시지는 Conventional Commits, 한국어 요약, 본문 끝 `Refs #<이슈>`와 `Co-Authored-By` 줄.
- Core 내부 상태 변경 메서드는 `internal`로 두고 `[assembly: InternalsVisibleTo("Frontline.Tests.EditMode")]`로 테스트에 연다. dotnet 테스트 프로젝트의 어셈블리 이름도 `Frontline.Tests.EditMode`로 맞춘다(Task 1).

## Review Focus

1. **동시 이동의 특수한 경우**: 같은 진영 안의 순환 이동(A→B, B→C, C→A), 아군끼리 자리 바꾸기, 적이 빠져나간 지역에 다른 적이 들어오는 경우. 적끼리 만나지 않으면 교전이 생기면 안 된다. → Task 5에 순환·자리바꾸기 테스트.
2. **처리 순서로 생기는 진영 편향**: 청군을 먼저 처리해서 후퇴 자리 다툼·동률 판정이 한쪽에 유리해지는 문제. → Task 10의 거울 테스트(진영을 바꾼 같은 상황이 진영만 바뀐 같은 결과).
3. **결과 적용 후 불변식 위반**: 적과 같은 지역에 남는 부대, 지역당 3개 초과, 전력 범위 이탈. → Task 11의 시뮬레이션이 매 턴 불변식을 검사.
4. **안개 누출**: AI나 화면이 보이지 않는 적 정보를 받는 문제. → Task 9 테스트(`FogView`에 시야 밖 적 없음), Task 11에서 AI는 `FogView`만 받음.
5. **게임이 끝나지 않거나 화면이 멈추는 경우**: 플레이어가 아무 명령도 안 하거나 시간이 다 된 경우. → Task 10(빈 명령으로 12턴 완주), Task 13(타이머 만료 시 자동 진행), Task 14(AI 대 AI 세션 완주).

---

## 공용 테스트 도구와 고정 지도

Task 2에서 만드는 테스트 도구(`Assets/_Project/Tests/EditMode/Fixtures/`). 이후 모든 Core 테스트가 쓴다.

- `MapBuilder`: `Region(string key, Terrain terrain, Faction owner, bool hq = false) → MapBuilder`, `Edge(string a, string b, bool river = false) → MapBuilder`, `Build() → MapDef`. 지역 id는 추가 순서(0부터), 이름은 key와 같게, 좌표는 0.
- `TestScenario.Create(MapDef map, RulesConfig rules = null, int infantry = 2, int armor = 1, int artillery = 1) → Scenario`: 부대 종류는 표준(보병 100/대대 3, 기갑 100/3, 포병 60/2).
- `TestState`: `Place(GameState s, int unitId, int region)`, `SetStrength(GameState s, int unitId, int strength)` (내부 setter 사용).
- `FixedRandom(params double[] values) : IRandom`: 값을 차례로 돌려주고 끝나면 마지막 값 반복. `0.5`면 무작위 계수 1.0.
- `TestMaps.MiniFront()`: 시뮬레이션용 10지역 거울 지도

| id | key | 지형 | 진영 | 비고 |
|---|---|---|---|---|
| 0 | b_hq | City | Blue | 사령부 |
| 1 | b1 | Plains | Blue | |
| 2 | b2 | Mountain | Blue | |
| 3 | b3 | City | Blue | |
| 4 | b4 | Plains | Blue | |
| 5 | r_hq | City | Red | 사령부 |
| 6 | r1 | Plains | Red | |
| 7 | r2 | Mountain | Red | |
| 8 | r3 | City | Red | |
| 9 | r4 | Plains | Red | |

간선: b_hq–b1, b_hq–b2, b1–b3, b2–b3, b1–b4, r_hq–r1, r_hq–r2, r1–r3, r2–r3, r1–r4, 전선 b4–r4, b3–r3(강), b2–r2.

---

### Task 1: 테스트 기반 정리 (Unity 전용 EditMode 분리, NuGet 고정)

**Files:**
- Modify: `Assets/_Project/Tests/EditMode/Frontline.Tests.EditMode.asmdef` (references에서 `Frontline.Data` 제거)
- Create: `Assets/_Project/Tests/EditModeUnity/Frontline.Tests.EditModeUnity.asmdef`, `Assets/_Project/Tests/EditModeUnity/UnityTestHarnessTests.cs`
- Modify: `DotnetTests/Frontline.Core.Tests/Frontline.Core.Tests.csproj`, `DotnetTests/Directory.Build.props`, `CONTRIBUTING.md`

**Interfaces:**
- Produces: asmdef `Frontline.Tests.EditModeUnity` (Editor 전용, refs `Frontline.Core`, `Frontline.Data`, `UnityEngine.TestRunner`, `UnityEditor.TestRunner`, precompiled `nunit.framework.dll`, define `UNITY_INCLUDE_TESTS`). dotnet 테스트 어셈블리 이름 `Frontline.Tests.EditMode`.

- [ ] **Step 1: Unity 전용 테스트 어셈블리 확인용 테스트 작성**

`UnityTestHarnessTests.EditModeUnity_CanUseUnityEngine`: `Assert.That(UnityEngine.Application.unityVersion, Does.StartWith("6000.6"))`.

- [ ] **Step 2: asmdef 만들기와 EditMode asmdef 정리**

EditMode asmdef에서 `Frontline.Data`를 뺀다. 새 asmdef는 위 Interfaces 그대로.

- [ ] **Step 3: dotnet 프로젝트 고정**

`Frontline.Core.Tests.csproj`: `<AssemblyName>Frontline.Tests.EditMode</AssemblyName>`, 패키지 버전 고정 `Microsoft.NET.Test.Sdk 17.12.0`, `NUnit 3.14.0`, `NUnit3TestAdapter 4.6.0`. `Directory.Build.props`: `<WarningsNotAsErrors>NU1901;NU1902;NU1903;NU1904</WarningsNotAsErrors>`.

- [ ] **Step 4: 실행 확인**

Run: `dotnet test DotnetTests/Frontline.Core.Tests/Frontline.Core.Tests.csproj` → Expected: 2 passed.
Run: `unity test . --mode EditMode -o Logs/t1-editmode.xml` → Expected: 3 passed (`EditModeUnity_CanUseUnityEngine` 포함).

- [ ] **Step 5: CONTRIBUTING 갱신과 커밋**

CONTRIBUTING 테스트 규칙에 "Unity가 필요한 EditMode 테스트는 `Tests/EditModeUnity/`" 한 줄 추가.
```powershell
git commit -m "test: Unity 전용 EditMode 테스트 어셈블리 분리와 dotnet 테스트 패키지 고정"
```

---

### Task 2: Core 모델 (지도, 규칙 수치, 상태, 난수)

**Files:**
- Create: `Assets/_Project/Scripts/Core/Model/` — `Enums.cs`, `RegionDef.cs`, `EdgeDef.cs`, `MapDef.cs`, `UnitTypeDef.cs`, `RulesConfig.cs`, `Scenario.cs`, `UnitState.cs`, `GameState.cs`, `MatchResult.cs`
- Create: `Assets/_Project/Scripts/Core/Random/IRandom.cs`, `SeededRandom.cs`
- Create: `Assets/_Project/Scripts/Core/AssemblyInfo.cs` (InternalsVisibleTo)
- Create: `Assets/_Project/Tests/EditMode/Fixtures/` — `MapBuilder.cs`, `TestScenario.cs`, `TestState.cs`, `FixedRandom.cs`, `TestMaps.cs`
- Test: `Assets/_Project/Tests/EditMode/Core/MapDefTests.cs`, `RulesConfigTests.cs`, `GameStateTests.cs`, `SeededRandomTests.cs`

**Interfaces:**
- Produces (namespace `Frontline.Core`):
  - `enum Faction { Blue = 0, Red = 1 }`, `static class FactionExtensions { Faction Opponent(this Faction f) }`
  - `enum Terrain { Plains, Mountain, City }`, `enum UnitType { Infantry, Armor, Artillery }`
  - `RegionDef(int id, string key, string name, Terrain terrain, Faction startOwner, bool isHq, float x, float y)` — 같은 이름의 읽기 전용 속성
  - `EdgeDef(int a, int b, bool river)` — `A`, `B`, `River`
  - `MapDef(IReadOnlyList<RegionDef> regions, IReadOnlyList<EdgeDef> edges)`: `Regions`, `Edges`, `RegionCount`, `bool AreAdjacent(int a, int b)`, `bool IsRiver(int a, int b)`, `IReadOnlyList<int> Neighbors(int region)` (오름차순), `int HqOf(Faction f)`, `int Distance(int from, int to)` (BFS 칸 수, 못 가면 -1)
  - `UnitTypeDef(UnitType type, string name, int maxStrength, int battalionCount)`
  - `RulesConfig` (get/set 속성) + `static RulesConfig Default()` + `float Coefficient(UnitType attacker, UnitType target, Terrain terrain)` + `float[,] Matchup` ([공격, 대상], `UnitType` 정수값 인덱스)
  - `Scenario(MapDef map, IReadOnlyList<UnitTypeDef> unitTypes, IReadOnlyDictionary<UnitType, int> startingForce, RulesConfig rules)`: `Map`, `UnitTypes`, `StartingForce`, `Rules`, `UnitTypeDef UnitTypeOf(UnitType t)`
  - `UnitState`: `Id`, `Faction`, `Type`, `MaxStrength`, `Strength {get; internal set;}`, `Region {get; internal set;}` (-1 = 미배치 또는 소멸), `Supplied {get; internal set;}` (초기 true), `IsAlive => Strength > 0`, `IsActive => IsAlive && Region >= 0`
  - `GameState`: `Scenario`, `Turn {get; internal set;}` (배치 중 0), `IReadOnlyList<UnitState> Units`, `UnitState Unit(int id)`, `Faction Owner(int region)`, `internal void SetOwner(int region, Faction f)`, `int Points(Faction f)`, `internal void AddPoints(Faction f, int delta)`, `MatchResult Result {get; internal set;}`, `IReadOnlyList<UnitState> UnitsAt(int region)` (살아 있는 부대, id 오름차순), `IReadOnlyList<UnitState> ActiveUnits(Faction f)`, `GameState Clone()` (깊은 복사), `static GameState CreateInitial(Scenario s)`
  - `MatchResult(Faction? winner, VictoryReason reason, float blueScore, float redScore)`, `enum VictoryReason { HqCaptured, Annihilation, Score, Surrender }` (`Winner == null`이면 무승부)
  - `interface IRandom { double NextDouble(); }`, `SeededRandom(ulong seed)` (SplitMix64, `NextDouble`은 상위 53비트 × 2^-53)

- [ ] **Step 1: 테스트 작성**

`MapDefTests`:
- `Neighbors_AreSortedAndSymmetric`: MiniFront에서 `Neighbors(1)`이 `{0, 3, 4}`, `AreAdjacent(4,9)`와 `AreAdjacent(9,4)` 모두 true
- `IsRiver_OnlyOnRiverEdge`: `IsRiver(3,8)` true, `IsRiver(4,9)` false
- `Distance_IsBfsHops`: `Distance(0,4) == 2`, `Distance(0,5) == 3` (b_hq→b2→r2→r_hq)
- `HqOf_ReturnsHq`: `HqOf(Blue) == 0`, `HqOf(Red) == 5`
- `Constructor_Rejects`: id가 순서대로가 아님, 존재하지 않는 지역을 가리키는 간선, 자기 자신 간선, 중복 간선, 진영별 사령부가 1개가 아님 → 각각 `ArgumentException`

`RulesConfigTests`:
- `Default_MatchesSpecTable`: `Coefficient(Infantry, Armor, Plains) == 0.6f`, `(Infantry, Armor, Mountain) == 1.2f`, `(Infantry, Armor, City) == 1.2f`, `(Armor, Infantry, Plains) == 1.5f`, `(Armor, Infantry, Mountain) == 0.9f`, `(Armor, Artillery, Plains) == 1.5f`, `(Artillery, Armor, Plains) == 0.8f`, `(Infantry, Artillery, Plains) == 1.2f`, `(Artillery, Infantry, Plains) == 1.2f`, 같은 병과끼리 1.0
- `Default_Values`: StackLimit 3, MaxTurns 12, DeployPhaseSeconds 60, OrderPhaseSeconds 45, ArmorPlainsMoveRange 2, TerrainDefenseBonus 0.25, FortifyBonus 0.25, RiverAttackPenalty 0.25, UnsuppliedPowerPenalty 0.25, RandomMin 0.9, RandomMax 1.1, WinnerLossPercentBase 15, LoserLossPercentBase 30, LoserLossPercentMax 80, SupportLossFactor 0.5, UnsuppliedAttrition 10, CityPointsPerTurn 10, ReinforceMaxPerOrder 30, ScoreCity 3, ScoreRegion 1, ScoreStrengthDivisor 100, StrongBandMinPercent 67, MediumBandMinPercent 34 (정수 %. 실수 비교 오차를 피하려고 `전력 × 100 ≥ 최대 × %`로 비교)

`GameStateTests`:
- `CreateInitial_CreatesForcesInIdOrder`: MiniFront 시나리오(보병2·기갑1·포병1) → 유닛 8개, id 0~3 청군(보병, 보병, 기갑, 포병 순), 4~7 홍군 같은 순서, 모두 `Region == -1`, `Strength == MaxStrength`, 포병 MaxStrength 60
- `CreateInitial_OwnersFromMap`: `Owner(3) == Blue`, `Owner(8) == Red`, `Turn == 0`, `Points == 0`
- `Clone_IsDeep`: 복제본의 유닛 지역을 바꿔도 원본은 그대로

`SeededRandomTests`:
- `SameSeed_SameSequence` (1000개 비교), `DifferentSeeds_Differ`, `Range_IsZeroToOne` (10000개 모두 `[0,1)`), `Mean_IsAboutHalf` (10000개 평균 0.48~0.52)

- [ ] **Step 2: 실패 확인**

Run: `dotnet test DotnetTests/Frontline.Core.Tests/Frontline.Core.Tests.csproj`
Expected: 컴파일 오류(`MapDef` 등 없음)

- [ ] **Step 3: 구현**

위 Interfaces 그대로. `UnitTypeDef` 표준 이름: "보병사단", "기갑사단", "포병여단". `GameState.CreateInitial`의 유닛 생성 순서: 청군 먼저, 진영 안에서 `UnitType` 정수값 순서, 같은 종류는 연속.

- [ ] **Step 4: 통과 확인**

Run: `dotnet test DotnetTests/Frontline.Core.Tests/Frontline.Core.Tests.csproj` → Expected: 전부 pass

- [ ] **Step 5: 커밋**

```powershell
git commit -m "feat(core): 지도·규칙 수치·게임 상태 모델과 시드 난수 추가"
```

---

### Task 3: 명령과 명령 검증

**Files:**
- Create: `Assets/_Project/Scripts/Core/Orders/` — `Order.cs` (추상 + 5종), `OrderSet.cs`, `OrderError.cs`, `OrderValidation.cs`, `OrderValidator.cs`
- Test: `Assets/_Project/Tests/EditMode/Core/OrderValidatorTests.cs`

**Interfaces:**
- Consumes: Task 2 모델
- Produces:
  - `abstract class Order { int UnitId }`; `MoveOrder(int unitId, IReadOnlyList<int> path)` (`Path`), `DefendOrder(int unitId)`, `HoldOrder(int unitId)`, `ReinforceOrder(int unitId, int amount)` (`Amount`), `ArtillerySupportOrder(int unitId, int targetRegion)` (`TargetRegion`)
  - `OrderSet(Faction faction, IEnumerable<Order> orders)`: `Faction`, `Orders`, `Order For(int unitId)` (없으면 null), `static OrderSet Empty(Faction f)`
  - `enum OrderError { None, UnknownUnit, NotOwnUnit, UnitNotActive, DuplicateOrder, EmptyPath, NotAdjacent, PathTooLong, ArmorPathNotPlains, RiverEndsMove, StackLimit, NotArtillery, SupportTargetNotAdjacent, NotSupplied, InvalidAmount, NotEnoughPoints }`
  - `readonly struct OrderValidation { int UnitId; OrderError Error; bool IsValid }`
  - `static class OrderValidator { IReadOnlyList<OrderValidation> Validate(GameState s, OrderSet set); OrderSet Sanitize(GameState s, OrderSet set) }` — `Validate`는 명령마다 1개, 입력 순서대로. `Sanitize`는 유효한 명령만 남긴다(빠진 부대는 대기).

검증 규칙 (스펙 5.2, 5.6):
- 부대: 존재(`UnknownUnit`), 자기 진영(`NotOwnUnit`), 활성(`UnitNotActive`), 한 부대에 명령 2개면 두 번째부터 `DuplicateOrder`
- 이동: 빈 경로 `EmptyPath`. 각 칸은 직전 칸과 인접하고 출발지가 아니어야 함(`NotAdjacent`). 기갑 외 길이 1, 기갑은 `ArmorPlainsMoveRange` 이하(`PathTooLong`). 기갑 2칸이면 두 칸 모두 평지(`ArmorPathNotPlains`), 첫 간선이 강이면 `RiverEndsMove`
- 적 위치로는 막지 않는다(안개 정보를 새게 하지 않기 위해). 기갑의 정지는 이동 계획(Task 5)이 처리
- 지역당 한도: 명령을 입력 순서로 보며, 그 이동이 목적지(경로 마지막 칸)의 "턴 종료 시 아군 부대 수"(머무는 아군 + 앞서 받아들인 이동)를 `StackLimit` 넘게 만들면 `StackLimit`. 떠나는 부대는 출발지에서 빠진다
- 포격 지원: 포병만(`NotArtillery`), 대상은 인접 지역(`SupportTargetNotAdjacent`)
- 보충: `Supplied`가 아니면 `NotSupplied`, 1 ≤ amount ≤ `ReinforceMaxPerOrder` 아니면 `InvalidAmount`, 입력 순서로 누적해 진영 포인트를 넘으면 `NotEnoughPoints`

- [ ] **Step 1: 테스트 작성** (MiniFront, 청군 유닛 0~3을 `TestState.Place`로 배치)

- `Move_ToAdjacent_IsValid`: 유닛0 @1 → [3] → `None`
- `Move_NotAdjacent`: 유닛0 @1 → [2] → `NotAdjacent`
- `Move_InfantryTwoSteps_PathTooLong`: 유닛0 @0 → [1,4] → `PathTooLong`
- `Armor_TwoPlainsSteps_IsValid`: 기갑(유닛2) @0 → [1,4] → `None` (1, 4 모두 평지)
- `Armor_SecondStepNotPlains`: 기갑 @0 → [1,3] → `ArmorPathNotPlains`
- `Armor_FirstEdgeRiver`: 강 간선 지도(`MapBuilder`: a(Plains)–강–b(Plains)–c(Plains)), 기갑 @a → [b,c] → `RiverEndsMove`
- `Armor_PathBackToOrigin`: 기갑 @0 → [1,0] → `NotAdjacent`
- `StackLimit_FourthUnitRejected`: 지역 1에 아군 3개 배치, 다른 부대가 1로 이동 → `StackLimit`
- `StackLimit_LeavingFreesSlot`: 지역 1에 아군 3개 중 하나가 3으로 떠나고 다른 부대가 1로 들어옴 → 둘 다 `None`
- `StackLimit_ConvergingMoves`: 빈 지역 4로 세 부대 이동은 통과, 네 번째 → `StackLimit`
- `Support_NonArtillery` → `NotArtillery`; `Support_TargetNotAdjacent` → `SupportTargetNotAdjacent`
- `Reinforce_Unsupplied` → `NotSupplied`; `Reinforce_Amount0`, `Amount31` → `InvalidAmount`; 포인트 40에서 30 + 30 → 두 번째 `NotEnoughPoints`
- `EnemyUnit` → `NotOwnUnit`; `UndeployedUnit` → `UnitNotActive`; 같은 부대 두 명령 → 두 번째 `DuplicateOrder`
- `Sanitize_DropsInvalid`: 유효 1개 + 무효 1개 → 결과 `Orders.Count == 1`

- [ ] **Step 2: 실패 확인** → `dotnet test ...` Expected: 컴파일 오류
- [ ] **Step 3: 구현** (위 규칙 그대로)
- [ ] **Step 4: 통과 확인** → Expected: 전부 pass
- [ ] **Step 5: 커밋** `feat(core): 명령 5종과 명령 검증 추가`

---

### Task 4: 배치 단계

**Files:**
- Create: `Assets/_Project/Scripts/Core/Rules/Deployment.cs`
- Test: `Assets/_Project/Tests/EditMode/Core/DeploymentTests.cs`

**Interfaces:**
- Produces:
  - `enum DeploymentError { UnknownUnit, NotOwnUnit, UnknownRegion, RegionNotOwned, StackLimit }`
  - `readonly struct DeploymentIssue { int UnitId; DeploymentError Error }`
  - `static class Deployment { IReadOnlyList<DeploymentIssue> Validate(GameState s, Faction f, IReadOnlyDictionary<int, int> placement); void Apply(GameState s, Faction f, IReadOnlyDictionary<int, int> placement); void AutoDeployRemaining(GameState s, Faction f) }`
  - `Apply`는 문제가 있으면 `InvalidOperationException`. 이미 배치된 부대도 다시 배치할 수 있다(배치 단계 중 수정).
  - 자동 배치(스펙 5.5 ①): 미배치 부대를 id 순으로, 후보 지역 순서 = 사령부 → 사령부의 자기 진영 인접 지역(id 순) → 나머지 자기 지역(사령부까지 거리, id 순). 한도가 찬 지역은 건너뜀.

- [ ] **Step 1: 테스트 작성**
  - `Validate_OwnRegion_Ok`, `Validate_EnemyRegion` → `RegionNotOwned`, `Validate_FourInOneRegion` → 네 번째 `StackLimit`, `Validate_EnemyUnit` → `NotOwnUnit`, `Validate_BadRegion` → `UnknownRegion`
  - `Apply_Invalid_Throws`
  - `AutoDeploy_FillsHqThenNeighbors`: MiniFront 청군 4부대 모두 미배치 → 0(사령부)에 유닛 0·1·2, 1에 유닛 3
  - `AutoDeploy_KeepsManualPlacements`: 유닛 0을 4에 둔 뒤 자동 → 유닛 0은 4 그대로, 1·2·3은 0
- [ ] **Step 2: 실패 확인** → Expected: 컴파일 오류
- [ ] **Step 3: 구현**
- [ ] **Step 4: 통과 확인**
- [ ] **Step 5: 커밋** `feat(core): 배치 단계 검증과 자동 배치 추가`

---

### Task 5: 이동 계획과 교전 생성

**Files:**
- Create: `Assets/_Project/Scripts/Core/Rules/PlannedMove.cs`, `MovementPlanner.cs`, `Engagement.cs` (`EngagementKind`, `Participant`, `EngagementSide`, `Engagement`), `EngagementFinder.cs`
- Test: `Assets/_Project/Tests/EditMode/Core/MovementPlannerTests.cs`, `EngagementFinderTests.cs`

**Interfaces:**
- Consumes: Task 2·3. 입력 명령은 이미 `Sanitize`된 것으로 가정.
- Produces:
  - `PlannedMove { int UnitId; int Origin; IReadOnlyList<int> Path; int Destination; int EntryFrom; bool Stopped }` — `EntryFrom`은 목적지 직전 칸(1칸 이동·정지면 Origin)
  - `static class MovementPlanner { IReadOnlyDictionary<int, PlannedMove> Plan(GameState s, OrderSet blue, OrderSet red) }` — 이동하는 부대만
  - `enum EngagementKind { Attack, BorderMeeting, SimultaneousEntry }`
  - `Participant { int UnitId; int Origin; bool IsSupport; bool Fortified; bool CrossesRiver }`
  - `EngagementSide { Faction Faction; bool IsDefender; IReadOnlyList<Participant> Participants }`
  - `Engagement { int Id; EngagementKind Kind; int Region; int BorderBlue; int BorderRed; Terrain BattleTerrain; EngagementSide Blue; EngagementSide Red; EngagementSide Side(Faction f) }` — 국경 조우전은 `Region = -1`, `BorderBlue`/`BorderRed` = 각 진영 이동 부대의 출발지, `BattleTerrain = Plains`. 지역 교전은 `BorderBlue = BorderRed = -1`, `BattleTerrain` = 그 지역 지형.
  - `static class EngagementFinder { IReadOnlyList<Engagement> Find(GameState s, OrderSet blue, OrderSet red, IReadOnlyDictionary<int, PlannedMove> moves) }` — 결과는 (지역 교전은 Region, 국경은 min(BorderBlue, BorderRed)) 오름차순, 같으면 Kind 순, Id는 0부터 차례로.

이동 계획 규칙 (스펙 5.7):
- 1칸 이동: `Destination = Path[0]`.
- 기갑 2칸 `[Y, Z]`: 다음 중 하나면 Y에서 정지(`Stopped = true`): ① 턴 시작 시 Y에 적 부대, ② 적 부대의 `Path[0]`이 Y, ③ 첫 간선에서 적과 엇갈림(적이 Y→출발지로 1칸째 이동). 그다음, 정지하지 않은 기갑 중 **다른 적의 최종 목적지가 Y**인 것도 Y에서 정지시키고, 바뀐 것이 없을 때까지 반복한다(정지는 늘기만 하므로 끝난다).

교전 생성 규칙 (스펙 5.6, 5.7):
- **국경 조우전**: 진영 F 부대의 첫 간선 X→Y와 진영 G 부대의 첫 간선 Y→X가 맞서면, 그 간선의 F 이동 부대 전부와 G 이동 부대 전부가 하나의 조우전. 이 부대들은 다른 교전에 들어가지 않는다.
- **공격**: 지역 R에 턴 시작 시 G 부대가 있고 그중 R에 남는 부대(이동하지 않음)가 있으며, F 부대의 목적지가 R(국경 조우전 참가자 제외)이면 공격. 방어 측 = R에 남는 G 부대 + 목적지가 R인 G 부대(합류). 공격 측 = 목적지가 R인 F 부대.
- **동시 진입**: R에 남는 부대가 없고 F와 G 모두 목적지가 R인 부대가 있으면 동시 진입(양측 모두 방어자 아님).
- **빠져나간 지역**: R의 부대가 모두 떠났고 한 진영만 들어오면 교전 없음.
- `Fortified` = 방어자이고 이번 턴 `DefendOrder`. `CrossesRiver` = 공격·동시 진입 참가자 중 `IsRiver(EntryFrom, R)`(1칸 이동은 Origin→R). 국경 조우전은 모두 false.
- **포격 지원**: `ArtillerySupportOrder(T)`를 받은 포병이 자기 지역 교전의 참가자면 지원 취소. 아니면 지역 T의 교전(공격·동시 진입)에 자기 진영 측이 있고 그 측 인원이 `StackLimit` 미만일 때 `IsSupport = true`로 추가(유닛 id 순). 국경 조우전에는 지원하지 않는다.

- [ ] **Step 1: 테스트 작성** (주로 `MapBuilder`로 작은 지도. 아래 x, y, z는 지역)

`MovementPlannerTests`:
- `SingleStep_DestinationIsTarget`
- `Armor_StopsWhereEnemyStood`: 기갑 x→[y,z], 턴 시작 시 y에 적 → `Destination == y`, `Stopped`
- `Armor_StopsWhenEnemyEntersFirstRegion`: 적이 w→y 이동 → 기갑 y에서 정지
- `Armor_StopsOnFirstEdgeMeeting`: 적이 y→x → 정지
- `Armor_PassesWhenClear`: 방해 없음 → `Destination == z`, `EntryFrom == y`
- `Armor_StopsWhenEnemyArmorEndsInY`: 적 기갑 v→[u,y]로 y에 도착 → 우리 기갑 y에서 정지 (반복 규칙)

`EngagementFinderTests`:
- `Attack_OnOccupiedRegion`: 청 x→y, 홍이 y에 머묾 → Attack 1개, Region y, 홍 IsDefender
- `Attack_DefenderJoinedByIncoming`: 홍 하나는 y에 머물고 다른 홍이 w→y → 방어 측 2개
- `BorderMeeting_OnSwap`: 청 x→y, 홍 y→x → BorderMeeting 1개, Region -1, BorderBlue x, BorderRed y
- `SimultaneousEntry_IntoEmpty`: 청 x→y, 홍 z→y, y는 비어 있음 → SimultaneousEntry
- `SimultaneousEntry_AfterDefenderLeft`: y의 홍이 w로 떠나고 청과 다른 홍이 y로 → SimultaneousEntry
- `NoEngagement_WhenDefenderLeft`: y의 홍이 떠나고 청만 y로 → 교전 0개
- `NoEngagement_FriendlyRotation`: 청 셋이 x→y, y→z, z→x 순환 → 교전 0개 (Review Focus 1)
- `NoEngagement_FriendlySwap`: 청 둘이 x↔y 자리바꾸기 → 교전 0개 (Review Focus 1)
- `JointAttack_FromTwoOrigins`: 청 x→r, 청 w→r, r에 홍 → Attack 1개, 공격 측 2개
- `Fortified_OnlyWithDefendOrder`, `CrossesRiver_ForAttackOverRiver`
- `Support_JoinsAdjacentEngagement`: 청 포병 s가 r 지원, r에서 Attack → 공격 측에 IsSupport 참가자
- `Support_CancelledWhenOwnRegionAttacked`: 포병 지역이 공격받음 → 지원 측에서 빠지고 자기 지역 방어 측에 참가
- `Support_CappedByStackLimit`: 공격 측 3개 → 지원 추가 안 됨
- `Support_NoEngagement_NoEffect`
- `Ids_AreSortedAndSequential`

- [ ] **Step 2: 실패 확인** → Expected: 컴파일 오류
- [ ] **Step 3: 구현**
- [ ] **Step 4: 통과 확인**
- [ ] **Step 5: 커밋** `feat(core): 동시 이동 계획과 교전 생성 규칙 추가`

---

### Task 6: 자동 전투 판정

**Files:**
- Create: `Assets/_Project/Scripts/Core/Battle/BattleOutcome.cs`, `IBattleResolver.cs`, `AutoBattleResolver.cs`
- Test: `Assets/_Project/Tests/EditMode/Core/AutoBattleResolverTests.cs`

**Interfaces:**
- Consumes: Task 5 `Engagement`
- Produces:
  - `BattleOutcome(Faction winner, IReadOnlyDictionary<int, int> losses, float ratio)` — `losses`는 유닛 id → 잃은 전력, `ratio`는 이긴 쪽 ÷ 진 쪽 유효 전투력(≥1)
  - `interface IBattleResolver { BattleOutcome Resolve(GameState s, Engagement e, IRandom rng); }` — 상태를 바꾸지 않는다
  - `sealed class AutoBattleResolver : IBattleResolver` + `static float SidePower(GameState s, Engagement e, Faction side, double randomFactor)`

계산 (스펙 5.9):
- 참가자 i의 기여 = 전력 × 평균 상성 × 보정. **평균 상성** = 상대 측 참가자들의 전력 가중 평균 `Σ(전력_j × Coefficient(type_i, type_j, BattleTerrain)) ÷ Σ전력_j`.
- 보정(곱연산): 방어자이고 지형이 산악·도시면 ×(1+TerrainDefenseBonus), `Fortified`면 ×(1+FortifyBonus), `CrossesRiver`면 ×(1−RiverAttackPenalty), 보급 끊김(`Supplied == false`)이면 ×(1−UnsuppliedPowerPenalty).
- 측 전투력 = Σ기여 × 무작위 계수. 계수 = RandomMin + (RandomMax−RandomMin) × `rng.NextDouble()`, 청군 측을 먼저, 홍군 측을 다음에 뽑는다.
- 승패: 전투력이 큰 쪽 승리. 같으면 Attack은 방어자 승, 그 외는 `rng.NextDouble() < 0.5`면 청군 승(세 번째 추첨).
- 손실(%): r = 이긴 쪽 ÷ 진 쪽(≥1). 이긴 쪽 `WinnerLossPercentBase / r`, 진 쪽 `min(LoserLossPercentBase × r, LoserLossPercentMax)`. 참가자별 손실 = `round(전력 × % / 100)`(MidpointRounding.AwayFromZero), 지원 포병은 %에 `SupportLossFactor`를 곱한다. (스펙의 r은 공격÷방어로 적혀 있으나, 방어자가 이길 때 손실이 거꾸로 커지지 않도록 이긴 쪽÷진 쪽으로 해석한다.)

- [ ] **Step 1: 테스트 작성** (모두 `FixedRandom(0.5)` → 계수 1.0)
  - `EqualInfantry_Plains_DefenderWinsTie`: 보병100 공격 vs 보병100 방어, 평지 → 승자 방어자, ratio 1, 손실 방어 15, 공격 30
  - `ArmorVsInfantry_Plains`: 기갑100 공격 vs 보병100, 평지 → 청 전투력 150, 홍 60, 승자 공격자, ratio 2.5, 공격자 손실 6, 방어자 손실 75
  - `LoserLossCappedAt80`: 기갑100+기갑100+기갑100 vs 보병30 → 진 쪽 손실 80%(24)
  - `MountainDefense_And_Fortify`: 보병100 vs 보병100 산악·방어 명령 → 방어 측 전투력 156.25
  - `RiverPenalty`: 강 건너 공격 보병100 → 공격 측 전투력 75
  - `UnsuppliedPenalty`: 보급 끊긴 공격 보병100 → 75
  - `InfantryVsArmor_InMountain_Uses1Point2`: 보병100 vs 기갑100 산악 → 보병 측 기여 120(방어자 보너스 제외 확인용으로 보병이 공격자)
  - `WeightedAverageCoefficient`: 기갑100 vs (보병50 + 포병50), 평지 → 기갑 기여 = 100 × (50×1.5 + 50×1.5)/100 = 150
  - `SupportTakesHalfLoss`: 보병100 + 지원 포병60 공격 vs 보병80 방어, 평지 → 공격 측 172, 방어 측 86(80 × 가중 평균 1.075), r 2.0, 공격 측 승리, 보병 손실 8(7.5% 반올림), 포병 손실 2(3.75% × 60), 방어 보병 손실 48
  - `RandomFactorOrder`: `FixedRandom(0.0, 1.0)` → 청 계수 0.9, 홍 계수 1.1
  - `Meeting_TieUsesThirdDraw`: 조우전 동전력, `FixedRandom(0.5, 0.5, 0.2)` → 청 승
- [ ] **Step 2: 실패 확인**
- [ ] **Step 3: 구현**
- [ ] **Step 4: 통과 확인**
- [ ] **Step 5: 커밋** `feat(core): 자동 전투 판정 추가`

---

### Task 7: 결과 일괄 적용과 후퇴

**Files:**
- Create: `Assets/_Project/Scripts/Core/Rules/OutcomeApplier.cs`, `RetreatPlanner.cs`, `ApplyReport.cs` (`UnitMove`, `EngagementResult`, `ApplyReport`)
- Test: `Assets/_Project/Tests/EditMode/Core/OutcomeApplierTests.cs`

**Interfaces:**
- Consumes: Task 5 `PlannedMove`·`Engagement`, Task 6 `BattleOutcome`
- Produces:
  - `UnitMove { int UnitId; int From; int To; }`
  - `EngagementResult { Engagement Engagement; BattleOutcome Outcome; IReadOnlyList<int> Retreated; IReadOnlyList<int> Destroyed }`
  - `ApplyReport { IReadOnlyList<UnitMove> Moves; IReadOnlyList<EngagementResult> Engagements }`
  - `static class OutcomeApplier { ApplyReport Apply(GameState s, IReadOnlyDictionary<int, PlannedMove> moves, IReadOnlyList<Engagement> engagements, IReadOnlyList<BattleOutcome> outcomes) }` (`outcomes[i]`는 `engagements[i]`의 결과)

적용 순서 (스펙 5.7 4~6, 5.9):
1. 손실을 모두 적용한다. 전력 0이 된 부대는 소멸(`Region = -1`, `Destroyed`에 기록).
2. 후퇴하지 않는 부대의 위치를 정한다.
   - 교전 없는 이동: 목적지로.
   - Attack: 공격 측이 이기면 공격 측은 R로, 방어 측(지원 제외)은 후퇴 대상. 방어 측이 이기면 공격 측은 각자 출발지로.
   - BorderMeeting·SimultaneousEntry: 이긴 측은 목적지(동시 진입은 R)로, 진 측은 출발지로.
   - 지원 포병은 결과와 상관없이 자기 지역에 남는다.
3. 출발지로 돌아가는 부대 중, 2단계 결과로 그 출발지에 적 부대가 있게 된 부대는 후퇴 대상으로 바꾼다(스펙 5.7-6).
4. 조우전에서 이긴 측이 들어갈 목적지에 2단계 결과로 적 부대가 남아 있으면 그 부대들은 출발지에 머문다(교전에 끼지 않은 적이 머무는 지역에는 들어가지 못함. 플랜 결정).
5. 후퇴: 후퇴 대상 전체를 (전력 내림차순, id 오름차순)으로 하나씩 처리한다. 기준 지역 = 방어자면 교전 지역 R, 출발지로 못 돌아간 부대면 그 출발지. 후보 = 기준 지역의 인접 지역 중 ① 턴 시작 시점 기준 자기 진영 소유, ② 지금 적 부대 없음, ③ 지금 아군 부대가 `StackLimit` 미만, ④ 이번 턴 지역 교전(Attack·SimultaneousEntry)이 벌어진 지역이 아님. 후보 중 보급선(자기 소유이고 적 없는 지역으로 사령부까지 연결)이 있는 지역을 우선하고, 그 안에서 사령부까지 `Distance`가 가장 짧고, 같으면 id가 작은 곳. 보급선이 있는 후보가 없으면 나머지 후보에서 같은 기준. 후보가 없으면 소멸.
6. 이동 기록(`Moves`)은 위치가 바뀐 부대만, 유닛 id 순.

- [ ] **Step 1: 테스트 작성** (교전과 결과는 테스트에서 직접 만들어 넣는다)
  - `AttackerWins_DefenderRetreats_AttackerEnters`
  - `DefenderWins_AttackerReturns`
  - `Meeting_WinnerEnters_LoserReturns`
  - `Simultaneous_WinnerEntersLoserReturns`
  - `ReturnBlocked_RetreatsInstead`: 진 공격자의 출발지에 적이 들어옴 → 다른 인접 지역으로 후퇴
  - `MeetingWinner_BlockedByEnemyStayer_StaysHome`
  - `Retreat_PrefersSuppliedClosestToHq`
  - `Retreat_SkipsBattleRegionsAndFullRegions`
  - `Retreat_NoCandidate_Destroyed`
  - `Retreat_CapacityShortage_WeakerDestroyed`: 후퇴 자리 1개, 부대 2개 → 전력 낮은 쪽 소멸
  - `ZeroStrength_Destroyed_NotRetreated`
  - `Support_StaysInPlace`
  - `NoUnitShares_RegionWithEnemy`: 위 모든 경우 적용 후 같은 지역에 양 진영이 없음
- [ ] **Step 2: 실패 확인**
- [ ] **Step 3: 구현**
- [ ] **Step 4: 통과 확인**
- [ ] **Step 5: 커밋** `feat(core): 교전 결과 일괄 적용과 후퇴 규칙 추가`

---

### Task 8: 정리 단계 (점령, 보급, 보충, 승리)

**Files:**
- Create: `Assets/_Project/Scripts/Core/Rules/Supply.cs`, `Victory.cs`, `Cleanup.cs`, `CleanupReport.cs` (`Capture`, `Reinforcement`, `CleanupReport`)
- Test: `Assets/_Project/Tests/EditMode/Core/SupplyTests.cs`, `VictoryTests.cs`, `CleanupTests.cs`

**Interfaces:**
- Produces:
  - `static class Supply { bool[] ConnectedRegions(GameState s, Faction f); void Update(GameState s) }` — 연결 지역 = 자기 사령부(자기 소유이고 적 없음)에서 출발해 자기 소유이고 적 부대 없는 지역을 따라 닿는 곳. `Update`는 모든 활성 부대의 `Supplied`를 갱신.
  - `static class Victory { float Score(GameState s, Faction f); MatchResult Check(GameState s, bool turnLimitReached) }` — 계속이면 null
  - `Capture { int Region; Faction NewOwner }`, `Reinforcement { int UnitId; int Amount }`
  - `CleanupReport { IReadOnlyList<Capture> Captures; IReadOnlyList<int> AttritionUnits; IReadOnlyList<int> AttritionDestroyed; IReadOnlyList<Reinforcement> Reinforcements; int BluePointsGained; int RedPointsGained; MatchResult Result }`
  - `static class Cleanup { CleanupReport Run(GameState s, OrderSet blue, OrderSet red, bool turnLimitReached) }`

정리 순서 (스펙 5.5 ⑤, 5.10~5.12. 보충의 적용 시점은 플랜 결정):
1. 점령: 한 진영 부대만 있는 지역은 그 진영 소유. 빈 지역은 그대로.
2. 보급 갱신(`Supply.Update`).
3. 소모: 보급 끊긴 부대 전력 −`UnsuppliedAttrition`. 0이면 소멸.
4. 보충: 이번 턴 `ReinforceOrder`를 받은 부대를 id 순으로, 살아 있고 보급 연결이면 `min(Amount, ReinforceMaxPerOrder, MaxStrength−Strength, 진영 포인트)`만큼 회복하고 포인트 차감. 0이면 기록하지 않음.
5. 포인트 지급: 소유 도시 하나당 `CityPointsPerTurn`.
6. 승리 판정: 사령부를 적이 소유 → 적 승(`HqCaptured`). 활성 부대가 없음 → 상대 승(`Annihilation`). 양 진영이 동시에 해당 → 무승부. 아니고 `turnLimitReached`면 점수(도시 `ScoreCity`, 그 외 `ScoreRegion`, 남은 전력 합 ÷ `ScoreStrengthDivisor`)가 큰 쪽 승(`Score`), 같으면 무승부.

- [ ] **Step 1: 테스트 작성**
  - `Supply_ConnectedThroughOwnRegions`, `Supply_CutByEnemyUnit`, `Supply_CutByEnemyOwnedRegion`, `Supply_HqOccupiedByEnemy_NothingConnected`
  - `Capture_SoleFactionTakesRegion`, `Capture_EmptyRegionKeepsOwner`
  - `Attrition_Unsupplied_Minus10`, `Attrition_KillsAt10`
  - `Reinforce_CappedByMaxAndPoints`: 전력 85/100, 포인트 50, 요청 30 → 15 회복, 포인트 35
  - `Reinforce_SkippedWhenUnsupplied`
  - `Points_TenPerOwnedCity`: MiniFront 시작 → 청 +20, 홍 +20
  - `Victory_HqCaptured`, `Victory_Annihilation`, `Victory_BothHqLost_Draw`
  - `Victory_Score_AtTurnLimit`: MiniFront 시작 소유, 청 전력 합 360(만전), 홍 320(홍 보병 하나 60) → 청 점수 3+1+1+3+1+3.6 = 12.6, 홍 12.2 → 청 승
  - `Victory_Score_Tie_Draw`
- [ ] **Step 2: 실패 확인**
- [ ] **Step 3: 구현**
- [ ] **Step 4: 통과 확인**
- [ ] **Step 5: 커밋** `feat(core): 점령·보급·보충·승리 판정 추가`

---

### Task 9: 전장의 안개

**Files:**
- Create: `Assets/_Project/Scripts/Core/Fog/StrengthBand.cs`, `EnemySighting.cs`, `FogView.cs`, `FogMemory.cs`
- Test: `Assets/_Project/Tests/EditMode/Core/FogTests.cs`

**Interfaces:**
- Produces:
  - `enum StrengthBand { Strong, Medium, Weak }` — `전력 × 100 ≥ 최대 × StrongBandMinPercent`면 강, `≥ 최대 × MediumBandMinPercent`면 중, 그 외 약 (정수 비교)
  - `EnemySighting { int UnitId; UnitType Type; StrengthBand Band; int Region; int TurnSeen }`
  - `FogView { Faction Viewer; int Turn; IReadOnlyCollection<int> VisibleRegions; bool IsVisible(int region); IReadOnlyList<EnemySighting> VisibleEnemies; IReadOnlyList<EnemySighting> RememberedEnemies }`
  - `FogMemory(Faction viewer)`, `FogView Observe(GameState s)` — 보이는 지역 = 자기 활성 부대가 있는 지역 + 그 인접 지역. 보이는 지역의 기억은 지금 정보로 덮어쓴다(적이 없으면 그 지역 기억을 지운다). `RememberedEnemies`는 지금 안 보이는 지역의 마지막 목격 정보.

- [ ] **Step 1: 테스트 작성**
  - `Visible_IsOwnUnitRegionsAndNeighbors`
  - `VisibleEnemies_OnlyInVisibleRegions` (Review Focus 4): 시야 밖 적은 `VisibleEnemies`에 없음
  - `Band_Thresholds`: 보병 67 → Strong, 66 → Medium, 34 → Medium, 33 → Weak. 포병 41/60 → Strong
  - `Memory_KeepsLastSeen_WhenOutOfSight`: 1턴에 본 적이 2턴에 시야 밖 → `RememberedEnemies`에 `TurnSeen == 1`
  - `Memory_ClearedWhenRegionSeenEmpty`
  - `Memory_DoesNotDuplicateMovedUnit`: 같은 유닛이 다른 보이는 지역에서 다시 보이면 옛 기억은 지운다
- [ ] **Step 2: 실패 확인**
- [ ] **Step 3: 구현**
- [ ] **Step 4: 통과 확인**
- [ ] **Step 5: 커밋** `feat(core): 전장의 안개와 목격 기억 추가`

---

### Task 10: 매치 진행 (`Match`)과 턴 보고서

**Files:**
- Create: `Assets/_Project/Scripts/Core/Match/MatchPhase.cs`, `TurnReport.cs`, `Match.cs`
- Test: `Assets/_Project/Tests/EditMode/Core/MatchTests.cs`

**Interfaces:**
- Consumes: Task 3~9
- Produces:
  - `enum MatchPhase { Deployment, Orders, Finished }`
  - `TurnReport { int Turn; IReadOnlyList<UnitMove> Moves; IReadOnlyList<EngagementResult> Engagements; CleanupReport Cleanup; MatchResult Result; TurnReport FilterFor(Faction f, FogView before, FogView after) }` — 걸러낸 보고서: 자기 부대 이동 + 출발지나 도착지가 before/after 중 하나에서 보이는 적 이동, 자기 진영이 참가한 교전, 자기 소유였거나 after에서 보이는 지역의 점령, 자기 부대의 소모·보충, 결과
  - `Match(Scenario scenario, ulong seed, IBattleResolver battles = null)` (null이면 `AutoBattleResolver`):
    `GameState State`, `MatchPhase Phase`, `int Turn`,
    `IReadOnlyList<DeploymentIssue> SubmitDeployment(Faction f, IReadOnlyDictionary<int, int> placement)` (배치 단계에서만, 문제 없으면 적용),
    `void FinishDeployment()` (양 진영 자동 배치 → Turn 1 → `Supply.Update` → 안개 관측 → Orders),
    `IReadOnlyList<OrderValidation> SubmitOrders(OrderSet set)` (Orders 단계에서만, `Sanitize` 결과를 저장, 다시 내면 교체),
    `bool HasOrders(Faction f)`,
    `TurnReport ResolveTurn()` (없는 진영은 빈 명령 = 전부 대기. 계획 → 교전 → 교전마다 판정(같은 스냅샷) → 적용 → 정리(`Turn == MaxTurns`면 turnLimitReached) → 결과가 있으면 Finished, 아니면 Turn+1 → 명령 비움 → 양 진영 안개 관측),
    `void Surrender(Faction f)` (상대 승, `Surrender`, Finished),
    `FogView ViewFor(Faction f)` (마지막 관측 결과)
  - 단계에 맞지 않는 호출은 `InvalidOperationException`.

- [ ] **Step 1: 테스트 작성**
  - `Lifecycle_DeployThenOrders`: 생성 직후 Deployment, `FinishDeployment` 뒤 Orders·Turn 1·모든 부대 배치
  - `EmptyOrders_RunsToTurnLimit` (Review Focus 5): 명령 없이 `ResolveTurn` 12번 → Finished, Reason Score, 13번째 호출은 예외
  - `ResolveTurn_AppliesMoveAndAdvancesTurn`
  - `Engagement_ResolvedWithSnapshot`: 같은 턴 두 교전에서 한 교전의 손실이 다른 교전 판정에 영향 없음(교전 순서를 바꿔도 결과 같음)
  - `HqCapture_EndsMatch`: MiniFront에서 홍 사령부를 비워 두고 청이 점령 → Winner Blue, HqCaptured
  - `Surrender_EndsMatch`
  - `Mirror_IsFactionSymmetric` (Review Focus 2): MiniFront의 거울 상황(청 배치/명령과 같은 모양의 홍 배치/명령)에 `FixedRandom(0.5)` 판정을 넣으면, 한 턴 결과가 진영만 바뀐 거울 결과(각 유닛과 거울 유닛의 전력·거울 위치 일치). 동률 추첨이 생기지 않는 상황으로 구성
  - `WrongPhase_Throws`
  - `FilterFor_HidesUnseenEnemyMoves`
- [ ] **Step 2: 실패 확인**
- [ ] **Step 3: 구현**
- [ ] **Step 4: 통과 확인**
- [ ] **Step 5: 커밋** `feat(core): 매치 진행과 턴 보고서 추가`

---

### Task 11: 전략 AI와 시뮬레이션

**Files:**
- Create: `Assets/_Project/Scripts/Core/Ai/AiContext.cs`, `IStrategyAi.cs`, `PassiveAi.cs`, `RuleBasedAi.cs`, `Assets/_Project/Scripts/Core/Match/Simulation.cs`
- Test: `Assets/_Project/Tests/EditMode/Core/RuleBasedAiTests.cs`, `SimulationTests.cs`

**Interfaces:**
- Consumes: Task 10 `Match`, Task 9 `FogView`
- Produces:
  - `AiContext { Scenario Scenario; Faction Faction; int Turn; IReadOnlyList<UnitState> OwnUnits; IReadOnlyList<Faction> Owners; int Points; FogView View; static AiContext From(GameState s, Faction f, FogView view) }` — 적 정보는 `View`로만 (Review Focus 4)
  - `interface IStrategyAi { IReadOnlyDictionary<int, int> Deploy(AiContext ctx); OrderSet Orders(AiContext ctx); }`
  - `PassiveAi : IStrategyAi` — 배치는 빈 사전(자동 배치에 맡김), 명령은 빈 `OrderSet`
  - `RuleBasedAi(ulong seed) : IStrategyAi` — 점수 함수 세부는 구현자 판단(스펙 14장). 스펙 7장 기준: 거점 가치, 전력 비교, 보급 위험. 반드시 지킬 행동은 아래 테스트가 고정한다. 내는 명령은 스스로 `OrderValidator`로 걸러 유효한 것만.
  - `static class Simulation { MatchResult Run(Scenario s, IStrategyAi blue, IStrategyAi red, ulong seed, Action<GameState> afterTurn = null) }` — 배치 → FinishDeployment → 턴마다 양측 Orders → ResolveTurn → afterTurn → 끝날 때까지

- [ ] **Step 1: 테스트 작성**

`RuleBasedAiTests` (MiniFront 또는 `MapBuilder` 상황):
- `Orders_AreAlwaysValid`: 시드 20개로 AI 대 AI를 돌리며 매 턴 `Validate` 결과가 모두 `None`
- `Attacks_WeakAdjacentEnemy`: 아군 기갑100+보병100 옆 지역에 약(Weak) 적 1개가 보임 → 그 지역으로 이동 명령을 낸다
- `Captures_AdjacentEmptyEnemyCity`: 위협이 보이지 않을 때 인접한 빈 적 도시로 이동
- `KeepsHqGuarded`: 적이 사령부 인접 지역에 보일 때 사령부의 마지막 부대를 빼지 않는다
- `Reinforces_WhenWeakAndSupplied`: 전력 40% 이하, 보급 연결, 포인트 ≥ 10 → 보충 명령
- `Deploy_IsValid`: `Deployment.Validate` 문제 0건

`SimulationTests`:
- `AiVsAi_AlwaysFinishes`: 시드 50개 모두 결과가 있고 Turn ≤ 12
- `Invariants_HoldEveryTurn` (Review Focus 3): afterTurn에서 매번 — 양 진영이 같은 지역에 없음, 지역당 진영별 활성 부대 ≤ StackLimit, 모든 전력 0~MaxStrength, 소멸 부대는 Region -1, 포인트 ≥ 0
- `RuleBasedBeatsPassive`: 시드 10개(청/홍을 번갈아)에서 RuleBasedAi가 8번 이상 승리
- `SameSeed_SameResult`: 같은 시드 두 번 → 같은 결과와 같은 최종 상태
- [ ] **Step 2: 실패 확인**
- [ ] **Step 3: 구현**
- [ ] **Step 4: 통과 확인** (시뮬레이션 테스트가 dotnet에서 10초 안에 끝나야 함)
- [ ] **Step 5: 커밋** `feat(ai): 규칙 기반 전략 AI와 매치 시뮬레이션 추가`

---

### Task 12: 데이터 (ScriptableObject, 변환기, 28지역 초안 지도)

**Files:**
- Create: `Assets/_Project/Scripts/Data/` — `UnitTypeData.cs`, `RulesData.cs`, `MapData.cs` (`RegionEntry`, `EdgeEntry` 포함), `ScenarioData.cs` (`ForceEntry` 포함), `ScenarioConverter.cs`
- Create: `Assets/_Project/Editor/ScenarioAssetBuilder.cs`
- Create (생성물): `Assets/_Project/Data/Rules.asset`, `Assets/_Project/Data/UnitTypes/{Infantry,Armor,Artillery}.asset`, `Assets/_Project/Data/Maps/Korea28.asset`, `Assets/_Project/Data/Scenarios/Default.asset`
- Modify: `Assets/_Project/Editor/Frontline.EditorTools.asmdef` (refs에 `Frontline.Data` 추가)
- Test: `Assets/_Project/Tests/EditModeUnity/ScenarioConverterTests.cs`, `DefaultScenarioTests.cs`, `DefaultScenarioSimulationTests.cs`

**Interfaces:**
- Consumes: Task 2 모델, Task 11 `Simulation`·AI
- Produces (namespace `Frontline.Data`):
  - `UnitTypeData : ScriptableObject` (type, displayName, maxStrength, battalionCount)
  - `RulesData : ScriptableObject` — `RulesConfig`의 모든 속성과 같은 이름의 camelCase 필드 + `float[] matchup`(길이 9, 행 우선 [공격×3+대상]) + 지형 예외 두 값. `RulesConfig ToCore()`
  - `MapData : ScriptableObject` — `List<RegionEntry> regions` (`key`, `displayName`, `terrain`, `startOwner`, `isHq`, `latitude`, `longitude`), `List<EdgeEntry> edges` (`a`, `b` = key, `river`, `riverName`)
  - `ScenarioData : ScriptableObject` — `MapData map`, `RulesData rules`, `List<UnitTypeData> unitTypes`, `List<ForceEntry> startingForce` (`type`, `count`)
  - `static class ScenarioConverter { Scenario ToCore(ScenarioData data) }` — 지역 id = 목록 순서, 좌표 x = (경도 − 124) ÷ 6.5, y = (위도 − 34.5) ÷ 8. 알 수 없는 key는 `ArgumentException`
  - 에디터 `ScenarioAssetBuilder.BuildDefault()` (메뉴 `Frontline/Dev/Build Default Scenario`, 배치 실행 가능): 에셋이 있으면 **제자리에서 값만 갱신**(삭제 후 재생성 금지. GUID 유지), 없으면 생성.
  - `RulesData` 기본값 = `RulesConfig.Default()`.

**28지역 초안 지도 (Korea28)** — 스펙 5.2 초안 이름 그대로. 스펙 14장에 따라 인접·지형은 이 계획이 정한다. M3에서 다듬는다.

| key | 이름 | 진영 | 지형 | 위도 | 경도 | 사령부까지 |
|---|---|---|---|---|---|---|
| pyongyang | 평양 | Red | City(사령부) | 39.02 | 125.75 | 0 |
| sariwon | 사리원 | Red | Plains | 38.51 | 125.76 | 1 |
| nampo | 남포 | Red | City | 38.74 | 125.41 | 1 |
| anju | 안주 | Red | Plains | 39.62 | 125.66 | 1 |
| haeju | 해주 | Red | City | 38.04 | 125.71 | 2 |
| sinuiju | 신의주 | Red | Plains | 40.10 | 124.40 | 2 |
| ganggye | 강계 | Red | Mountain | 40.97 | 126.60 | 2 |
| hamhung | 함흥 | Red | City | 39.92 | 127.54 | 2 |
| kaesong | 개성 | Red | Plains | 37.97 | 126.55 | 3 |
| wonsan | 원산 | Red | Mountain | 39.15 | 127.44 | 3 |
| hyesan | 혜산 | Red | Mountain | 41.40 | 128.18 | 3 |
| chongjin | 청진 | Red | City | 41.80 | 129.78 | 3 |
| pyonggang | 평강 | Red | Plains | 38.42 | 127.29 | 4 |
| goseong | 고성 | Red | Mountain | 38.68 | 128.32 | 4 |
| daejeon | 대전 | Blue | City(사령부) | 36.35 | 127.38 | 0 |
| suwon | 수원 | Blue | Plains | 37.26 | 127.03 | 1 |
| cheongju | 청주 | Blue | Plains | 36.64 | 127.49 | 1 |
| daegu | 대구 | Blue | City | 35.87 | 128.60 | 1 |
| gwangju | 광주 | Blue | Plains | 35.16 | 126.85 | 1 |
| seoul | 서울 | Blue | City | 37.57 | 126.98 | 2 |
| incheon | 인천 | Blue | City | 37.46 | 126.71 | 2 |
| wonju | 원주 | Blue | Mountain | 37.34 | 127.92 | 2 |
| busan | 부산 | Blue | City | 35.18 | 129.08 | 2 |
| munsan | 문산 | Blue | Plains | 37.86 | 126.79 | 3 |
| chuncheon | 춘천 | Blue | Mountain | 37.88 | 127.73 | 3 |
| gangneung | 강릉 | Blue | Mountain | 37.75 | 128.90 | 3 |
| cheorwon | 철원 | Blue | Plains | 38.15 | 127.31 | 4 |
| sokcho | 속초 | Blue | Mountain | 38.21 | 128.59 | 4 |

간선 (강 표시는 괄호):
- 홍군 안: 평양–사리원(대동강), 평양–남포, 평양–안주(청천강), 사리원–남포, 사리원–해주, 남포–해주, 해주–개성, 개성–평강, 평강–원산, 안주–신의주, 안주–강계, 안주–함흥, 함흥–강계, 함흥–혜산, 함흥–청진, 함흥–원산, 원산–고성, 신의주–강계, 강계–혜산, 혜산–청진
- 전선: 개성–문산(임진강), 평강–철원, 고성–속초
- 청군 안: 대전–수원(금강), 대전–청주, 대전–대구, 대전–광주, 수원–청주, 수원–서울(한강), 수원–인천, 수원–원주, 청주–원주, 대구–부산, 대구–광주, 대구–원주, 광주–부산, 서울–인천, 서울–문산, 서울–춘천, 인천–문산, 원주–춘천, 원주–강릉, 문산–철원, 춘천–철원, 춘천–속초, 춘천–강릉, 강릉–속초

균형 근거: 전선 축별 사령부 거리 개성 3 = 문산 3, 평강 4 = 철원 4, 고성 4 = 속초 4. 도시 수 5 = 5. 강 간선 5개.

- [ ] **Step 1: 테스트 작성**

`ScenarioConverterTests` (테스트 안에서 `ScriptableObject.CreateInstance`로 작은 데이터 구성):
- `ToCore_PreservesRegionsEdgesAndRules`: 지역 3개·간선 2개(강 1) → `RegionCount 3`, `IsRiver` 일치, 규칙 값 일치
- `ToCore_PositionFromLatLon`: 위도 38.5, 경도 127.25 → x 0.5, y 0.5
- `ToCore_UnknownEdgeKey_Throws`

`DefaultScenarioTests` (`AssetDatabase.LoadAssetAtPath<ScenarioData>("Assets/_Project/Data/Scenarios/Default.asset")`):
- `HasTwentyEightRegions_FourteenEach`
- `Hqs_PyongyangRed_DaejeonBlue`
- `CityCount_FiveEach`
- `FrontDistances_AreEqualPerAxis`: (개성, 문산) = 3, (평강, 철원) = 4, (고성, 속초) = 4
- `RiverEdges_Five`
- `Hq_HasAtLeastTwoOwnNeighbors`, `Map_IsConnected`
- `StartingForce_SpecValues`: 보병 4, 기갑 2, 포병 2. 전력 100/100/60

`DefaultScenarioSimulationTests`:
- `AiVsAi_TwentySeeds_FinishWithInvariants`: Task 11의 불변식 검사를 실제 지도에서
- `RuleBasedBeatsPassive_OnKorea28`: 시드 10개(진영 번갈아) 중 8번 이상

- [ ] **Step 2: 실패 확인**

Run: `unity test . --mode EditMode -o Logs/t12-red.xml` → Expected: 컴파일 오류 또는 에셋 없음으로 실패

- [ ] **Step 3: 구현과 에셋 생성**

Run: `unity run . -- -executeMethod Frontline.EditorTools.ScenarioAssetBuilder.BuildDefault`
Expected: `Assets/_Project/Data/` 아래 에셋 6개 생성. 같은 명령을 한 번 더 실행해도 `.meta` GUID가 바뀌지 않음(`git status`에 `.meta` 변경 없음)

- [ ] **Step 4: 통과 확인**

Run: `unity test . --mode EditMode -o Logs/t12-green.xml` → Expected: 전부 pass. `dotnet test ...`도 pass

- [ ] **Step 5: 커밋** `feat(data): 시나리오 데이터와 28지역 초안 지도 추가`

---

### Task 13: 전략 화면 1부 (씬, 지도 그리기, HUD, 배치)

**Files:**
- Create: `Assets/_Project/Scripts/Presentation/Strategy/` — `StrategySession.cs`, `SessionOptions.cs`, `StrategyScreen.cs`, `MapView.cs`, `RegionView.cs`, `UnitCardView.cs`, `HudView.cs`, `Strings.cs`, `UiFactory.cs`
- Create: `Assets/_Project/Editor/StrategySceneBuilder.cs`, 생성물 `Assets/_Project/Scenes/Strategy.unity`
- Modify: `Assets/_Project/Editor/BootSceneBuilder.cs` (빌드 씬 목록을 통째로 바꾸지 않고 없을 때만 추가, GUID로 등록)
- Test: `Assets/_Project/Tests/PlayMode/StrategySceneTests.cs`, `StrategySessionTests.cs`
- Modify: `Assets/_Project/Tests/PlayMode/Frontline.Tests.PlayMode.asmdef` (refs에 `Frontline.Data` 추가)

**Interfaces:**
- Consumes: Task 10 `Match`, Task 11 AI, Task 12 `ScenarioData`
- Produces (namespace `Frontline.Presentation.Strategy`):
  - `SessionOptions { Faction? PlayerFaction (null이면 무작위); bool BothAi; ulong Seed }`
  - `StrategySession(Scenario scenario, SessionOptions options)` — 화면 없는 C# 클래스:
    `Match Match`, `Faction PlayerFaction`, `float TimeLeft`, `MatchPhase Phase`, `FogView PlayerView`,
    `IReadOnlyDictionary<int, int> PendingPlacement`, `IReadOnlyList<DeploymentIssue> Place(int unitId, int region)`, `void ConfirmDeployment()`,
    `void Tick(float deltaSeconds)` (타이머: 배치 `DeployPhaseSeconds`, 작전 `OrderPhaseSeconds`. 0이 되면 배치는 확정, 작전은 준비 완료 처리),
    `event Action Changed`, `event Action<TurnReport> TurnResolved`, `event Action<MatchResult> Finished`
    배치 확정 시: 플레이어 배치 제출 → AI 배치 제출 → `FinishDeployment`. `BothAi`면 `Tick` 한 번에 단계를 바로 진행.
  - `StrategyScreen : MonoBehaviour` — `[SerializeField] ScenarioData scenario`. `Start`에서 세션과 뷰 생성, `Update`에서 `Tick(Time.deltaTime)`. `static SessionOptions NextOptions`(메인 메뉴가 넘겨줌, 없으면 기본값). `StrategySession Session` 공개.
  - `MapView : MonoBehaviour` — 지역 원(`RegionView`, 소유 진영 색), 이름(TMP), 간선(회색 3px, 강 파랑 6px), 지역별 부대 카드(`UnitCardView`: 병과 기호 문자 + "보병"/"기갑"/"포병" + 전력, 보급 끊긴 부대는 경고 표시 "⚠ 보급 끊김"(스펙 5.10), `bool ShowsSupplyWarning`), 안개(안 보이는 지역 반투명, 기억한 적은 흐린 카드). `event Action<int> RegionClicked`, `event Action<int> UnitClicked`, `IReadOnlyList<RegionView> Regions`, `void Refresh(StrategySession session)`
  - `HudView : MonoBehaviour` — 턴 "3 / 12", 단계 이름, 남은 시간(초), 보충 포인트, 진영("청군"/"홍군"), 상태 메시지, `배치 완료` 버튼. `void Refresh(StrategySession session)`
  - 색: 청군 `#3D7BD9`, 홍군 `#D94A3D`, 배경 `#11161C`, 강 `#4FA3E0`
  - `Strings`: UI 한국어 문구 모음

- [ ] **Step 1: 테스트 작성**

`StrategySessionTests` (씬 없이):
- `Deploy_PlaceAndConfirm_EntersOrders`: 플레이어 부대 하나를 자기 지역에 놓고 확정 → Phase Orders, Turn 1
- `Deploy_Timeout_AutoDeploys`: `Tick(61)` → Orders, 모든 부대 배치
- `Place_InvalidRegion_ReturnsIssue`
- `UnsuppliedUnit_FlaggedForDisplay`: 보급 끊긴 플레이어 부대가 있으면 `MapView`가 그 카드에 경고 표시를 켠다 (씬 테스트에서 `UnitCardView.ShowsSupplyWarning` 확인)

`StrategySceneTests`:
- `StrategyScene_DrawsAllRegions`: `Strategy` 씬 로드 → `MapView.Regions.Count == 28`
- `StrategyScene_ShowsKoreanHud`: HUD 텍스트에 "청군" 또는 "홍군", "배치" 포함

- [ ] **Step 2: 실패 확인** → `unity test . --mode PlayMode` Expected: 컴파일 오류
- [ ] **Step 3: 구현과 씬 생성**

Run: `unity run . -- -executeMethod Frontline.EditorTools.StrategySceneBuilder.Build`
Expected: `Strategy.unity` 생성, 빌드 목록 = Boot, Strategy 순(GUID 등록)

- [ ] **Step 4: 통과 확인** → `pwsh tools/local-check.ps1` Expected: 통과
- [ ] **Step 5: 커밋** `feat(ui): 전략 화면 지도·HUD·배치 단계 추가` (스크린샷을 PR에 첨부: `docs/images/m1-strategy-deploy.jpg`, LFS)

---

### Task 14: 전략 화면 2부 (명령 입력, 턴 결과, 종료, 메인 메뉴)

**Files:**
- Create: `Assets/_Project/Scripts/Presentation/Strategy/OrderInputController.cs`, `OrderErrorText.cs`, `OrderMenuView.cs`, `ReportView.cs`, `ResultView.cs`, `OrderArrowView.cs`
- Create: `Assets/_Project/Scripts/Presentation/MainMenuScreen.cs`
- Modify: `StrategySession.cs`, `MapView.cs`, `HudView.cs`, `StrategyScreen.cs`, `Assets/_Project/Editor/BootSceneBuilder.cs` (부트 화면에 "AI 대전", "종료" 버튼)
- Test: `Assets/_Project/Tests/PlayMode/OrderInputTests.cs`, `StrategyMatchTests.cs`, `MainMenuTests.cs`

**Interfaces:**
- Consumes: Task 13
- Produces:
  - `StrategySession` 추가: `IReadOnlyList<Order> PendingOrders`, `OrderValidation SetOrder(Order order)` (같은 부대 명령은 교체, 무효면 저장하지 않고 결과 반환), `void ClearOrder(int unitId)`, `void Ready()` (플레이어 명령 제출 → AI 명령 제출 → `ResolveTurn` → `TurnResolved`(플레이어 기준 `FilterFor`) → 끝났으면 `Finished`), `void Surrender()`
  - `enum InputState { Idle, UnitSelected, ChoosingMoveTarget, ChoosingSecondStep, ChoosingSupportTarget }`
  - `OrderInputController(StrategySession session)`: `InputState State`, `int SelectedUnit`, `string Message`, `void ClickUnit(int unitId)`, `void ClickRegion(int region)`, `void ChooseMove()`, `void ChooseDefend()`, `void ChooseReinforce()` (보충 양 = min(`ReinforceMaxPerOrder`, 최대−현재, 포인트)), `void ChooseSupport()`, `void ChooseHold()`, `void ConfirmMove()` (기갑이 첫 칸만 고른 상태에서 1칸 이동으로 확정), `void Cancel()`. 무효 명령이면 `Message = OrderErrorText.Korean(error)`.
  - `OrderErrorText.Korean(OrderError e)` — 모든 값에 한국어 문구 (예: `StackLimit` → "한 지역에는 아군 부대를 3개까지만 둘 수 있습니다")
  - `ReportView`: 턴 결과 목록(이동 요약, 교전마다 "○○에서 공격 — 승리/패배, 손실 n", 점령, 보충). `ResultView`: "승리"/"패배"/"무승부" + 이유("사령부 점령", "전멸", "점수 13.0 : 12.6", "항복"), 버튼 "다시 하기"(같은 설정으로 Strategy 다시 로드), "메인 메뉴"(Boot 로드)
  - `MainMenuScreen : MonoBehaviour` (Boot 씬): "AI 대전" → `StrategyScreen.NextOptions = new SessionOptions { PlayerFaction = null, BothAi = false, Seed = 시간 기반 }` 후 `Strategy` 씬 로드. "종료" → `Application.Quit()`(WebGL에서는 숨김)
  - HUD에 `준비 완료`, `항복` 버튼 추가. 지도에 대기 중 명령 화살표(이동 = 흰색, 포격 지원 = 노란 점선 느낌의 얇은 선), 방어 명령 부대에 방패 표시 문자.

- [ ] **Step 1: 테스트 작성**

`OrderInputTests` (씬 없이 세션 + 입력 컨트롤러):
- `SelectUnit_ChooseMove_ClickAdjacent_AddsMoveOrder`
- `Armor_TwoClicks_AddsTwoStepMove`, `Armor_ConfirmAfterFirstStep_AddsOneStep`
- `InvalidTarget_ShowsKoreanMessage`: 인접하지 않은 지역 → `Message`가 비어 있지 않고 명령 없음
- `ChooseDefend_ThenReady_AdvancesTurn`
- `OrderErrorText_CoversAllValues`: `OrderError`의 모든 값(None 제외)에 빈 문자열이 아닌 문구

`StrategyMatchTests`:
- `BothAi_SessionFinishes` (Review Focus 5): `BothAi = true` 세션을 `Tick(100)` 반복(최대 200회) → `Finished` 이벤트, 결과 있음
- `Timeout_DuringOrders_ResolvesTurn`: 작전 단계에서 `Tick(46)` → Turn 증가
- `StrategyScene_ResultPanelShownAtEnd`: 씬에서 `StrategyScreen.NextOptions`를 BothAi로 두고 로드 → 결과 패널 활성화까지 대기(최대 30초)

`MainMenuTests`:
- `Boot_AiMatchButton_LoadsStrategy`: Boot 로드 → "AI 대전" 버튼 클릭 → 활성 씬 이름 `Strategy`

- [ ] **Step 2: 실패 확인** → Expected: 컴파일 오류
- [ ] **Step 3: 구현과 부트 씬 재생성**

Run: `unity run . -- -executeMethod Frontline.EditorTools.BootSceneBuilder.Build` (빌드 목록 Boot, Strategy 유지 확인)

- [ ] **Step 4: 통과 확인**

Run: `pwsh tools/local-check.ps1` → Expected: EditMode·PlayMode 전부 pass, Windows 빌드 성공
Run: `dotnet test DotnetTests/Frontline.Core.Tests/Frontline.Core.Tests.csproj` → Expected: pass

- [ ] **Step 5: 문서와 커밋**

README 진행 상태 "M1-A 전략 프로토타입 완료 — AI 대전 한 판 플레이 가능", 조작법 짧게(부대 클릭 → 명령 → 지역 클릭, 준비 완료). PR에 플레이 화면 스크린샷 `docs/images/m1-strategy-orders.jpg`(LFS).
```powershell
git commit -m "feat(ui): 명령 입력·턴 결과·종료 화면과 메인 메뉴 추가"
```
병합 후 사용자에게 Windows 빌드로 직접 한 판 플레이를 요청한다(M1 완료 기준 "AI 상대로 자동 전투만으로 한 판 완주"의 사람 확인).
