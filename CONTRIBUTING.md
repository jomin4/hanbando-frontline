# 기여 규칙 (형상관리 가이드)

이 저장소는 실제 게임 회사의 작업 흐름을 따릅니다. 모든 변경은 **이슈 → 브랜치 → PR → 리뷰·CI → Squash merge** 순서로 들어갑니다.

---

## 1. 작업 흐름

```
1. 이슈 만들기        무엇을, 왜 하는지. 라벨과 마일스톤 지정
2. 브랜치 만들기      main에서 분기: <type>/<이슈번호>-<짧은-설명>
3. 커밋               작은 단위로 자주. 커밋 규칙(3장) 준수
4. PR 열기            PR 템플릿을 채우고 본문에 "Closes #<이슈번호>"
5. 검사 통과 확인     CI(.NET 규칙 테스트) + 로컬 검사(tools/local-check.ps1)
6. Squash merge       PR 제목이 main의 커밋 메시지가 됨
7. 브랜치 삭제
```

## 2. 브랜치 규칙 (GitHub Flow)

| 브랜치 | 용도 | 규칙 |
|---|---|---|
| `main` | 항상 빌드가 되는 상태 | 직접 푸시 금지, PR로만 병합, 강제 푸시·삭제 금지 |
| `<type>/<이슈번호>-<설명>` | 작업 브랜치 | 짧게 유지하고 병합 후 삭제 |

- `type`은 커밋 type과 같은 단어를 씁니다 (`feat`, `fix`, `chore`, `docs`, `ci`, `refactor`, `test`, `perf`, `build`, `asset`, `balance`).
- 설명은 영문 소문자와 하이픈만 씁니다.
- 예: `feat/12-supply-rule`, `fix/31-retreat-crash`, `chore/3-ci-setup`

## 3. 커밋 메시지 (Conventional Commits)

```
<type>(<scope>): <한국어 요약, 50자 이내>

<본문: 무엇을, 왜 바꿨는지 (선택)>

Refs #<이슈번호>
```

### type
| type | 의미 |
|---|---|
| `feat` | 새 기능 |
| `fix` | 버그 수정 |
| `refactor` | 동작 변화 없는 구조 개선 |
| `perf` | 성능 개선 |
| `test` | 테스트 추가·수정 |
| `docs` | 문서 |
| `build` | 빌드 설정, 패키지 |
| `ci` | CI 설정 |
| `chore` | 기타 잡무 |
| `asset` | 아트·사운드·폰트 등 에셋 |
| `balance` | 밸런스 수치 조정 |

### scope
`core`, `map`, `battle`, `net`, `ai`, `ui`, `data`, `build`, `docs` (해당 없으면 생략)

### 예시
```
feat(core): 보급선 판정 규칙 추가
fix(battle): 포병 최소 사거리 안에서 사격하던 문제 수정
balance(data): 기갑 평지 공격 계수 1.5→1.4
```

## 4. PR 규칙

- PR 템플릿(`.github/pull_request_template.md`)의 모든 항목을 채웁니다.
- PR 제목은 커밋 규칙과 같은 형식으로 씁니다. Squash merge 후 `main`의 커밋 메시지가 됩니다.
- 화면이 바뀌면 스크린샷이나 영상을 첨부합니다.
- 데이터 수치를 바꾸면 밸런스 메모(왜, 얼마나)를 적습니다.
- CI 체크 `test`(Unity 없이 .NET으로 Core·EditMode 테스트)가 통과해야 병합할 수 있습니다.
- Unity 에디터가 필요한 검사(PlayMode 테스트, Windows 빌드)는 병합 전에 개발 PC에서 `pwsh tools/local-check.ps1`로 돌리고, 결과를 PR의 "테스트 방법"에 적습니다. Unity 6 Personal 라이선스는 현재 클라우드 CI에서 활성화할 수 없기 때문입니다(기획서 8.5).
- EditMode 테스트는 .NET에서도 컴파일되므로 `UnityEngine`을 쓰지 않습니다. 엔진이 필요한 테스트는 PlayMode에 둡니다.
- Unity가 필요한 EditMode 테스트(ScriptableObject, AssetDatabase 등)는 `Assets/_Project/Tests/EditModeUnity/`에 둡니다.

## 5. 버전과 태그 (SemVer)

- 형식: `vMAJOR.MINOR.PATCH`, 사전 출시판은 `-alpha.N`, `-beta.N`
- 출시 전에는 `0.x`를 쓰고, 마일스톤이 끝날 때마다 MINOR를 올립니다.

| 마일스톤 | 태그 |
|---|---|
| M0 기반 세팅 | `v0.0.1` |
| M1 전략 프로토타입 + 네트워크 시험 | `v0.1.0` |
| M2 전투 프로토타입 | `v0.2.0` |
| M3 버티컬 슬라이스 | `v0.3.0` |
| M4 온라인 알파 | `v0.4.0-alpha.N` |
| M5 베타 | `v0.9.0-beta.N` |
| M6 출시 | `v1.0.0` (이후 수정은 `v1.0.1`처럼 PATCH) |

- 태그는 `main`의 커밋에만 붙이고, 주석 태그(`git tag -a`)를 씁니다.
- 태그를 붙이면 개발 PC에서 Windows·WebGL 빌드를 만들어 zip으로 GitHub Release에 첨부합니다(`pwsh tools/release.ps1 -Tag vX.Y.Z`).
- itch.io 업로드 버전(`butler --userversion`)은 태그 버전과 같게 맞춥니다.
- 게임 내 버전(`ProjectSettings` → `bundleVersion`)도 태그와 같게 맞춥니다.

## 6. 이슈와 라벨

| 라벨 | 의미 |
|---|---|
| `type:feature` / `type:bug` / `type:chore` | 작업 종류 |
| `area:core` / `area:battle` / `area:net` / `area:ui` / `area:data` | 영역 |
| `priority:high` / `priority:low` | 우선순위 |

- 모든 이슈에는 `type:` 라벨 1개와 마일스톤을 붙입니다.
- 이슈 양식: 기능 요청, 버그 리포트 (빈 이슈는 만들 수 없음)

## 7. Unity 전용 규칙

- Asset Serialization: **Force Text**, Version Control: **Visible Meta Files**
- `.meta` 파일은 반드시 에셋과 함께 커밋합니다. 에셋을 옮길 때는 Unity 에디터 안에서 옮깁니다.
- 이미지·사운드·폰트·압축 파일은 Git LFS로 관리합니다(`.gitattributes`). 커밋 전 `git lfs ls-files`로 확인합니다.
- 씬과 프리팹 충돌을 줄이려면 UnityYAMLMerge(Smart Merge)를 로컬 git 설정에 연결합니다.

```powershell
git config merge.unityyamlmerge.name "Unity SmartMerge"
git config merge.unityyamlmerge.driver "'C:/Program Files/Unity/Hub/Editor/6000.6.11f1/Editor/Data/Tools/UnityYAMLMerge.exe' merge -p %O %B %A %A"
git config merge.unityyamlmerge.recursive binary
```

- 같은 씬을 두 브랜치에서 동시에 크게 고치지 않습니다. 가능하면 프리팹으로 나눕니다.

## 8. 비밀값 규칙 (공개 저장소)

- Unity 라이선스, 계정 정보, API 키는 **GitHub Secrets에만** 둡니다.
- `*.ulf`, `*.alf`, `.env`, `*.keystore` 같은 파일은 `.gitignore`로 막혀 있습니다. 규칙을 우회해서 추가하지 않습니다.
- 실수로 커밋했다면 즉시 해당 키를 폐기·재발급하고 알립니다. 히스토리에서 지우는 것만으로는 안전하지 않습니다.
