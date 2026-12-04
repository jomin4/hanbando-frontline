# M0 기반 세팅 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 빈 Unity 6 프로젝트를 공개 GitHub 저장소·협업 규칙·어셈블리 골격·CI와 함께 세우고, CLI로 Windows·WebGL 빌드에 성공한 상태로 `v0.0.1` 태그를 붙인다.

**Architecture:** Unity 프로젝트를 저장소 루트(`C:\Users\jomin44\Desktop\project\p-game`)에 두고, 게임 코드는 `Assets/_Project/` 아래 asmdef 단위로 나눈다. `Frontline.Core`는 Unity 엔진 참조가 없는 순수 C#이고, 이를 아키텍처 테스트로 강제한다. 모든 빌드·테스트는 Unity CLI(`unity`)로 실행하고, GitHub Actions도 같은 CLI를 쓴다(`unity ci init` 생성물 기반).

**Tech Stack:** Unity 6000.6.11f1, URP 2D 템플릿, C#, Unity Test Framework, TextMeshPro, Unity CLI 1.0.1, Unity Pipeline 패키지, Git + Git LFS, GitHub CLI, GitHub Actions.

**Spec:** [`docs/design/game-design.md`](../design/game-design.md) (특히 3장 제약, 8장 기술 구조, 11장 M0, 12장 형상관리 규칙, 15장)

> 문서 경로 안내: 2026-12-04 문서 정리 때 `docs/superpowers/` 아래 파일을 `docs/design/`, `docs/plans/`로 옮겼습니다. 본문의 경로는 새 위치로 고쳤습니다.

## Global Constraints

- Unity 에디터 버전은 `6000.6.11f1`로 고정한다. `ProjectSettings/ProjectVersion.txt`에 이 값이 있어야 한다.
- 렌더러는 URP 2D다 (`unity projects create --template 2d`).
- 저장소: 사용자 GitHub 계정의 **공개** 저장소 `hanbando-frontline`, 기본 브랜치 `main`.
- 비밀값(Unity 라이선스, 계정 정보, API 키)은 GitHub Secrets에만 둔다. 저장소에 절대 커밋하지 않는다. Secrets 등록은 사용자가 직접 한다.
- 어셈블리 이름과 네임스페이스는 스펙 8.2를 따른다: `Frontline.Core`, `Frontline.Data`, `Frontline.Battle`, `Frontline.Presentation`, `Frontline.Net`, `Frontline.Tests.EditMode`, `Frontline.Tests.PlayMode`. M0에서 추가하는 에디터 전용 어셈블리는 `Frontline.EditorTools`.
- `Frontline.Core`는 `noEngineReferences: true`.
- 게임 표시 이름(productName): `한반도 전선`. 회사 이름(companyName): `p-game`. 버전(bundleVersion): `0.0.1`.
- 빌드 산출물 파일 이름은 ASCII만 쓴다: Windows `HanbandoFrontline.exe`, WebGL 폴더 `Builds/WebGL`.
- 직렬화: Asset Serialization `Force Text`, Version Control `Visible Meta Files`.
- 커밋 메시지는 Conventional Commits + 한국어 요약 (`<type>(<scope>): <요약>`). type과 scope 목록은 스펙 12.2를 따른다. 모든 커밋 끝에 `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`를 붙인다.
- **작업 흐름**: Task 2의 첫 커밋만 `main`에 직접 푸시한다. Task 3부터는 작업마다 이슈 → 브랜치(`<type>/<이슈번호>-<설명>`) → PR(템플릿 사용) → CI 확인 → Squash merge → 브랜치 삭제 순서로 진행한다.
- 다운로드(폰트 등)는 실행 전에 파일 이름, 출처, 크기를 사용자에게 알리고 승인을 받는다.
- 명령은 PowerShell 기준이다. `unity`는 `C:\Users\jomin44\AppData\Local\Unity\bin\unity.exe`로 PATH에 있다.

## Review Focus

1. **한글 렌더링**: TextMeshPro 기본 폰트에는 한글이 없어서 타이틀이 네모로 나온다. 한국어 폰트 에셋에 `한`이 있어야 한다. → Task 5 테스트 `KoreanFont_ContainsHangul`.
2. **공개 저장소 비밀값 유출**: 라이선스 파일(`*.ulf`, `*.alf`), `.env`, 빌드 폴더가 커밋되면 안 된다. → Task 2의 `git check-ignore` 검증, Task 7의 secret scanning·push protection 활성화.
3. **itch.io WebGL 검은 화면**: 서버 압축 헤더가 맞지 않으면 로드에 실패한다. → Task 5에서 Gzip + Decompression Fallback 설정을 확인하고, 압축 헤더 없이 서빙하는 로컬 서버로 실제 로드를 확인.
4. **LFS 누락**: 폰트(`.ttf`)나 이미지가 일반 Git 객체로 커밋되면 저장소가 커진다. → Task 5에서 `git lfs ls-files`로 폰트가 LFS 대상인지 확인.
5. **한글 경로·파일명 문제**: productName이 한글이라 빌드 파일명에 한글이 들어가면 일부 환경에서 깨진다. → Task 5의 빌드 산출물 경로 검증(`HanbandoFrontline.exe` 존재).

---

### Task 1: Unity 프로젝트 생성과 프로젝트 설정

**Files:**
- Create: `Assets/`, `Packages/`, `ProjectSettings/` (템플릿 생성물)
- Modify: `ProjectSettings/ProjectSettings.asset` (productName, companyName, bundleVersion, WebGL 압축), `ProjectSettings/EditorSettings.asset` (직렬화)
- Delete: 템플릿 샘플 씬 (`Assets/Scenes/SampleScene.unity`와 `.meta`. 템플릿에 따라 경로 다를 수 있음)

**Interfaces:**
- Consumes: 없음
- Produces: 저장소 루트의 Unity 프로젝트. 이후 모든 `unity` 명령의 프로젝트 경로는 `.`(저장소 루트)

- [ ] **Step 1: 임시 위치에 프로젝트를 만들고 저장소 루트로 옮기기**

`unity projects create`는 새 폴더를 만들기 때문에, 세션 스크래치 폴더에 만든 뒤 내용만 저장소 루트로 옮긴다. 기존 `docs/`는 건드리지 않는다.

```powershell
$tmp = "C:\Users\jomin44\AppData\Local\Temp\claude\272780fcaa90cc8f\bac84fa9-0f17-4c56-a90e-e203aca559d0\scratchpad"
unity projects create hanbando-frontline --output-dir $tmp --editor-version 6000.6.11f1 --template 2d --no-cloud
Get-ChildItem "$tmp\hanbando-frontline" -Force | Move-Item -Destination C:\Users\jomin44\Desktop\project\p-game
Remove-Item "$tmp\hanbando-frontline"   # 빈 폴더만 남은 것을 확인한 뒤
```

Expected: `p-game\Assets`, `p-game\Packages`, `p-game\ProjectSettings`, `p-game\docs`가 존재. 옮길 때 이름이 겹치는 항목이 있으면 멈추고 보고한다. Hub에 등록된 경로는 임시 폴더를 가리키므로, 이후로는 프로젝트 이름 대신 항상 경로(`.`)로 지정한다.

- [ ] **Step 2: 버전 확인**

Run: `Get-Content ProjectSettings\ProjectVersion.txt`
Expected: `m_EditorVersion: 6000.6.11f1`

- [ ] **Step 3: 프로젝트 설정 변경**

에디터 스크립트를 만들지 않고 YAML을 직접 수정한다(에디터가 닫힌 상태에서).
- `ProjectSettings/EditorSettings.asset`: `m_SerializationMode: 2` (Force Text), `m_ExternalVersionControlSupport: Visible Meta Files`
- `ProjectSettings/ProjectSettings.asset`: `productName: "한반도 전선"`, `companyName: p-game`, `bundleVersion: 0.0.1`, `webGLCompressionFormat: 1` (Gzip), `webGLDecompressionFallback: 1`
- 템플릿 샘플 씬과 그 `.meta` 삭제

- [ ] **Step 4: 배치 모드로 열어서 오류 없이 임포트되는지 확인**

Run: `unity run . --timeout 900 -- -quit`
Expected: 종료 코드 0, 로그에 `error CS` 없음. 위 YAML 값이 에디터 재직렬화 후에도 그대로인지 `Select-String`으로 다시 확인.

(커밋은 Task 2에서 저장소를 만들면서 한다.)

---

### Task 2: 저장소 초기화, 첫 커밋, GitHub 공개 저장소

**Files:**
- Create: `.gitignore`, `.gitattributes`, `README.md`, `docs/dev-environment.md`, `docs/credits.md`

**Interfaces:**
- Consumes: Task 1의 프로젝트
- Produces: `origin` = `https://github.com/<사용자>/hanbando-frontline` (공개), `main` 브랜치, LFS 활성화

- [ ] **Step 1: `.gitignore` 작성**

Unity 표준 항목을 넣는다: `/[Ll]ibrary/`, `/[Tt]emp/`, `/[Oo]bj/`, `/[Bb]uild/`, `/[Bb]uilds/`, `/[Ll]ogs/`, `/[Uu]ser[Ss]ettings/`, `/[Mm]emoryCaptures/`, `/[Rr]ecordings/`, `*.csproj`, `*.sln`, `*.slnx`, `*.suo`, `*.user`, `.vs/`, `.idea/`, `*.pidb.meta`, `*.pdb.meta`, `*.mdb.meta`, `sysinfo.txt`, `crashlytics-build.properties`, `/[Aa]ssets/[Ss]treamingAssets/aa*`, `test-results*.xml`, `CodeCoverage/`.
비밀값 보호용 항목도 넣는다: `*.ulf`, `*.alf`, `.env`, `.env.*`, `*.keystore`, `butler_creds*`.

- [ ] **Step 2: `.gitattributes` 작성**

- 텍스트 기본값: `* text=auto`
- Unity YAML (`*.unity`, `*.prefab`, `*.asset`, `*.mat`, `*.anim`, `*.controller`, `*.meta`): `merge=unityyamlmerge eol=lf`
- LFS (`filter=lfs diff=lfs merge=lfs -text`): `*.png *.jpg *.jpeg *.psd *.tga *.gif *.wav *.mp3 *.ogg *.ttf *.otf *.zip *.7z *.fbx *.exr`

- [ ] **Step 3: 문서 작성**

- `README.md`: 게임 한 줄 소개(스펙 1.2), 진행 상태(M0), 개발 환경 요약과 `docs/dev-environment.md` 링크, 빌드 명령(`unity build . --profile Windows -o Builds/Windows`, Task 5에서 확정), 기획서 링크, 라이선스는 "미정(출시 전 결정)".
- `docs/dev-environment.md`: 2026-12-03 점검 결과를 정리한다. 하드웨어, Unity 6000.6.11f1(Windows·WebGL 모듈), Unity Hub 4.0.2, Unity CLI 1.0.1, VS Code 1.148 + Unity 확장 1.3.2, Git 2.56 + LFS 3.8.1, gh 2.104, Claude 플러그인(Unity 공식, superpowers).
- `docs/credits.md`: 제목과 표 머리(에셋, 출처, 라이선스)만.

- [ ] **Step 4: 비밀값 무시 규칙 검증**

```powershell
git init -b main
git lfs install --local
New-Item -ItemType File -Force Unity_v6000.ulf, .env, Builds\x.txt | Out-Null
git check-ignore Unity_v6000.ulf .env Builds/x.txt
Remove-Item Unity_v6000.ulf, .env -Force; Remove-Item Builds -Recurse -Force
```
Expected: 세 경로가 모두 출력된다(무시됨).

- [ ] **Step 5: UnityYAMLMerge를 로컬 git 설정에 연결**

```powershell
git config merge.unityyamlmerge.name "Unity SmartMerge"
git config merge.unityyamlmerge.driver "'C:/Program Files/Unity/Hub/Editor/6000.6.11f1/Editor/Data/Tools/UnityYAMLMerge.exe' merge -p %O %B %A %A"
git config merge.unityyamlmerge.recursive binary
```
`CONTRIBUTING.md`(Task 3)에 같은 명령을 적는다.

- [ ] **Step 6: 첫 커밋과 공개 저장소 생성**

```powershell
git add -A
git status --short | Select-String -Pattern "Library/|Temp/|\.csproj|\.ulf"   # 출력이 없어야 함
git commit -m "chore: 프로젝트 초기 세팅과 기획서 추가" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
gh repo create hanbando-frontline --public --source . --remote origin --push --description "한반도 지도 위 1대1 전략 대전 게임 (Unity 6)"
```
Expected: `gh repo view hanbando-frontline --json visibility,defaultBranchRef`가 `PUBLIC`과 `main`을 보여준다.

---

### Task 3: 협업 규칙 (CONTRIBUTING, 템플릿, 라벨, 마일스톤, M0 이슈)

**Files:**
- Create: `CONTRIBUTING.md`, `.github/pull_request_template.md`, `.github/ISSUE_TEMPLATE/feature.yml`, `.github/ISSUE_TEMPLATE/bug.yml`, `.github/ISSUE_TEMPLATE/config.yml`

**Interfaces:**
- Consumes: Task 2의 원격 저장소
- Produces: 라벨(스펙 12.5), 마일스톤 `M0 기반 세팅` ~ `M6 출시`, M0 이슈(Task 3~8에 하나씩). 이후 작업은 이 이슈 번호를 브랜치와 커밋에 쓴다.

- [ ] **Step 1: 라벨, 마일스톤, 이슈를 먼저 만들기** (이 Task 자체도 이슈에서 시작)

- `gh label create`로 스펙 12.5의 라벨 10개를 만든다. GitHub 기본 라벨은 삭제한다.
- `gh api repos/{owner}/{repo}/milestones -f title=...`로 마일스톤 7개를 만든다. 설명에는 스펙 11장의 완료 기준을 그대로 넣는다.
- 이 계획의 Task 3~8을 이슈 6개로 만든다(라벨 `type:chore`, 마일스톤 M0).

Expected: `gh label list`에 10개, `gh api repos/{owner}/{repo}/milestones --jq '.[].title'`에 7개, `gh issue list --milestone "M0 기반 세팅"`에 6개.

- [ ] **Step 2: 브랜치를 만들고 문서와 템플릿 작성**

브랜치: `chore/<Task3 이슈번호>-collaboration-rules`
- `CONTRIBUTING.md`: 스펙 12.1~12.6을 실무 문서 형태로 옮긴다(브랜치 규칙, 커밋 규칙과 예시, PR 절차, 태그·버전 규칙, 라벨 의미, Unity 설정, UnityYAMLMerge 설정 명령, 비밀값 규칙).
- `pull_request_template.md`: 스펙 12.3 항목. 체크리스트는 `- [ ]` 형식.
- `feature.yml`·`bug.yml`: GitHub 이슈 폼. 버그 폼 필드는 재현 절차, 기대 결과, 실제 결과, 빌드 버전, 플랫폼(Windows/WebGL), 로그. `config.yml`은 `blank_issues_enabled: false`.

- [ ] **Step 3: PR 생성과 병합**

PR 본문은 템플릿 항목을 채운 파일을 스크래치 폴더에 만들어 `--body-file`로 넘긴다. 본문에 `Closes #<이슈번호>`를 넣는다.

```powershell
git push -u origin HEAD
gh pr create --title "docs: 협업 규칙과 PR·이슈 템플릿 추가" --body-file <스크래치의 채운 본문 파일>
gh pr merge --squash --delete-branch
```
Expected: `main`에 `docs: 협업 규칙과 PR·이슈 템플릿 추가 (#N)` 형태의 커밋 1개. 이슈는 PR 본문의 `Closes #N`으로 자동으로 닫힘. (CI가 아직 없으므로 이 PR은 체크 없이 병합한다.)

---

### Task 4: 어셈블리 골격과 아키텍처 가드 테스트

**Files:**
- Create: `Assets/_Project/Scripts/Core/Frontline.Core.asmdef`, `Assets/_Project/Scripts/Core/GameInfo.cs`
- Create: `Assets/_Project/Scripts/{Data,Battle,Presentation,Net}/Frontline.{Data,Battle,Presentation,Net}.asmdef`와 각 폴더의 `AssemblyMarker.cs`
- Create: `Assets/_Project/Tests/EditMode/Frontline.Tests.EditMode.asmdef`, `Assets/_Project/Tests/EditMode/ArchitectureTests.cs`
- Create: `Assets/_Project/Tests/PlayMode/Frontline.Tests.PlayMode.asmdef` (테스트는 Task 5에서 추가)

**Interfaces:**
- Consumes: Task 1의 프로젝트
- Produces:
  - `Frontline.Core.GameInfo` → `public static class GameInfo { public const string Title = "한반도 전선"; }`
  - 어셈블리 참조 관계 (asmdef `references`):
    - `Frontline.Data` → `Frontline.Core`
    - `Frontline.Battle` → `Frontline.Core`, `Frontline.Data`
    - `Frontline.Presentation` → `Frontline.Core`, `Frontline.Data`, `Frontline.Battle`, `Unity.TextMeshPro`, `Unity.InputSystem`
    - `Frontline.Net` → `Frontline.Core`
    - `Frontline.Tests.EditMode` → `Frontline.Core`, `Frontline.Data` + 테스트 설정(`UnityEngine.TestRunner`, `UnityEditor.TestRunner`, `overrideReferences: true`, `precompiledReferences: ["nunit.framework.dll"]`, `defineConstraints: ["UNITY_INCLUDE_TESTS"]`, `includePlatforms: ["Editor"]`)
    - `Frontline.Tests.PlayMode` → `Frontline.Core`, `Frontline.Presentation`, `Unity.TextMeshPro` + 같은 테스트 설정(플랫폼 제한 없음)
  - 각 `AssemblyMarker.cs`: `namespace Frontline.<Name> { internal static class AssemblyMarker { } }` (스크립트가 없는 asmdef는 컴파일되지 않아서 참조 오류가 나므로 필요)

- [ ] **Step 1: 브랜치 생성과 실패하는 테스트 작성**

브랜치: `feat/<Task4 이슈번호>-assembly-skeleton`

```csharp
// Assets/_Project/Tests/EditMode/ArchitectureTests.cs
namespace Frontline.Tests.EditMode
{
    public class ArchitectureTests
    {
        [Test]
        public void CoreAssembly_DoesNotReferenceUnityEngine()
        {
            var refs = typeof(Frontline.Core.GameInfo).Assembly.GetReferencedAssemblies();
            Assert.That(refs.Select(r => r.Name),
                Has.None.StartsWith("UnityEngine").And.None.StartsWith("UnityEditor"));
        }

        [Test]
        public void GameInfo_Title_IsKoreanWorkingTitle()
        {
            Assert.That(Frontline.Core.GameInfo.Title, Is.EqualTo("한반도 전선"));
        }
    }
}
```

- [ ] **Step 2: 테스트 실행, 실패 확인**

Run: `unity test . --mode EditMode -o test-results-editmode.xml`
Expected: 컴파일 실패(`GameInfo` 없음) 또는 테스트 FAIL.

- [ ] **Step 3: asmdef 6개, `GameInfo.cs`, `AssemblyMarker.cs` 작성** (Interfaces 블록의 값 그대로)

- [ ] **Step 4: 테스트 실행, 통과 확인**

Run: `unity test . --mode EditMode -o test-results-editmode.xml`
Expected: 2 passed, 0 failed.

- [ ] **Step 5: 가드가 실제로 동작하는지 확인 (되돌릴 실험)**

`Frontline.Core.asmdef`의 `noEngineReferences`를 `false`로 바꾸고 `GameInfo.cs`에 `UnityEngine.Debug.Log` 호출을 임시로 넣어 테스트를 실행한다. `CoreAssembly_DoesNotReferenceUnityEngine`이 FAIL하는지 확인한 뒤 원상 복구하고 다시 PASS를 확인한다.

- [ ] **Step 6: 커밋, PR, 병합**

```powershell
git add Assets/_Project
git commit -m "feat(core): 어셈블리 골격과 Core 엔진 의존 금지 테스트 추가" -m "Refs #<이슈>" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```
그다음 Task 3 Step 3과 같은 절차로 PR을 만들고 병합한다.

---

### Task 5: 부트 씬, 한국어 폰트, 빌드 프로필, 로컬 빌드

**Files:**
- Create: `Assets/_Project/Scenes/Boot.unity`
- Create: `Assets/_Project/Scripts/Presentation/BootScreen.cs`
- Create: `Assets/_Project/Fonts/NotoSansKR-Regular.ttf`, `Assets/_Project/Fonts/NotoSansKR-Regular SDF.asset`
- Create: `Assets/_Project/Editor/Frontline.EditorTools.asmdef`, `Assets/_Project/Editor/FontAssetBuilder.cs`
- Create: `Assets/Settings/Build Profiles/Windows.asset`, `Assets/Settings/Build Profiles/WebGL.asset`
- Create: `Assets/_Project/Tests/PlayMode/BootSceneTests.cs`
- Modify: `docs/credits.md`, `README.md` (빌드 명령 확정)

**Interfaces:**
- Consumes: `Frontline.Core.GameInfo.Title` (Task 4)
- Produces:
  - `Frontline.Presentation.BootScreen : MonoBehaviour` — 필드 `[SerializeField] TMP_Text label`, `public string LabelText => label.text`. `Awake()`에서 `label.text = $"{GameInfo.Title}\nv{Application.version}"`.
  - 빌드 프로필 이름 `Windows`(StandaloneWindows64), `WebGL`. 씬 목록에는 `Boot`만.
  - `Frontline.EditorTools.FontAssetBuilder.BuildKoreanFont()` — `public static void`. TTF로 Dynamic 모드 `TMP_FontAsset`을 만들어 `Assets/_Project/Fonts/NotoSansKR-Regular SDF.asset`에 저장하고, TMP 기본 폰트(TMP Settings)로 지정한다.
  - `Frontline.EditorTools.asmdef`: `includePlatforms: ["Editor"]`, 참조 `Unity.TextMeshPro`.

- [ ] **Step 1: 폰트 다운로드 승인 받기**

사용자에게 "NotoSansKR-Regular.ttf, 출처 Google Fonts(github.com/google/fonts의 ofl/notosanskr 또는 공식 Noto CJK 배포본), 라이선스 SIL OFL 1.1, 크기 약 N MB"를 알리고 승인을 받는다. 승인 후 스크래치 폴더에 받아 파일을 확인한 다음 `Assets/_Project/Fonts/`로 복사한다. 정적(static) TTF를 쓴다. `docs/credits.md`에 출처와 라이선스를 적는다.

- [ ] **Step 2: 실패하는 PlayMode 테스트 작성**

브랜치: `feat/<Task5 이슈번호>-boot-scene-build`

```csharp
// Assets/_Project/Tests/PlayMode/BootSceneTests.cs
public class BootSceneTests
{
    [UnityTest]
    public IEnumerator BootScene_ShowsTitleAndVersion()
    {
        yield return SceneManager.LoadSceneAsync("Boot");
        var screen = Object.FindAnyObjectByType<Frontline.Presentation.BootScreen>();
        Assert.That(screen, Is.Not.Null);
        StringAssert.Contains("한반도 전선", screen.LabelText);
        StringAssert.Contains("v" + Application.version, screen.LabelText);
    }

    [UnityTest]
    public IEnumerator KoreanFont_ContainsHangul()
    {
        yield return SceneManager.LoadSceneAsync("Boot");
        var text = Object.FindAnyObjectByType<Frontline.Presentation.BootScreen>()
                         .GetComponentInChildren<TMPro.TMP_Text>();
        Assert.That(text.font.HasCharacter('한', searchFallbacks: true, tryAddCharacter: true), Is.True);
    }
}
```
PlayMode 테스트에서 `SceneManager.LoadSceneAsync("Boot")`가 동작하려면 Boot 씬이 빌드 씬 목록(활성 빌드 프로필)에 있어야 한다.

- [ ] **Step 3: 실패 확인**

Run: `unity test . --mode PlayMode -o test-results-playmode.xml`
Expected: FAIL (씬이나 `BootScreen` 없음).

- [ ] **Step 4: 구현**

- TMP Essential Resources를 임포트한다. 배치 모드에서는 `FontAssetBuilder` 안에서 `TMP_PackageResourceImporter.ImportResources(true, false, false)`를 호출한다. 이 Unity 버전에서 API가 다르면 에디터 메뉴 Window > TextMeshPro > Import TMP Essential Resources로 처리하고 그 사실을 PR에 적는다.
- `FontAssetBuilder.BuildKoreanFont()` 작성 후 실행: `unity run . --timeout 900 -- -executeMethod Frontline.EditorTools.FontAssetBuilder.BuildKoreanFont -quit`
- `Boot.unity`: 카메라 + Canvas + TMP 텍스트(가운데 정렬) + `BootScreen` 컴포넌트(label 연결). 배경색은 어두운 작전 지도 톤 `#11161C`.
- 빌드 프로필 생성: `unity build . --create-profile StandaloneWindows64`, `unity build . --create-profile WebGL`. 생성된 에셋을 `Windows.asset`·`WebGL.asset`으로 이름을 맞추고, 각 프로필의 씬 목록을 `Assets/_Project/Scenes/Boot.unity` 하나로 설정한다.

- [ ] **Step 5: 테스트 통과 확인**

Run: `unity test . --mode PlayMode -o test-results-playmode.xml` 그리고 `unity test . --mode EditMode -o test-results-editmode.xml`
Expected: PlayMode 2 passed, EditMode 2 passed.

- [ ] **Step 6: 로컬 빌드 2종**

```powershell
unity build . --profile Windows -o Builds/Windows/HanbandoFrontline.exe
unity build . --profile WebGL -o Builds/WebGL
Test-Path Builds/Windows/HanbandoFrontline.exe, Builds/WebGL/index.html
```
Expected: 두 빌드 모두 성공 로그, `Test-Path`가 `True True`.

- [ ] **Step 7: WebGL 실제 로드 확인 (Review Focus 3)**

`ProjectSettings.asset`에 `webGLCompressionFormat: 1`과 `webGLDecompressionFallback: 1`이 있는지 확인한다. `python -m http.server 8765 --directory Builds/WebGL`(압축 헤더를 붙이지 않는 서버)로 띄우고 앱 내장 브라우저로 `http://localhost:8765`를 연다. 타이틀 `한반도 전선`과 `v0.0.1`이 한글로 보이고 콘솔에 로드 오류가 없어야 한다. 스크린샷을 PR에 첨부한다.

- [ ] **Step 8: LFS 확인 (Review Focus 4)과 커밋, PR, 병합**

```powershell
git add -A
git lfs ls-files   # NotoSansKR-Regular.ttf가 목록에 있어야 함
git commit -m "feat(ui): 부트 씬과 한국어 폰트, Windows·WebGL 빌드 프로필 추가" -m "Refs #<이슈>" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```
그다음 PR을 만들고 병합한다. PR에는 WebGL 스크린샷을 첨부한다.

---

### Task 6: 개발 도구 연결 (Pipeline 패키지, VS Code)

**Files:**
- Modify: `Packages/manifest.json` (Pipeline 패키지, `com.unity.ide.visualstudio` 확인)
- Create: `Assets/_Project/Editor/ExternalEditorSetup.cs`

**Interfaces:**
- Consumes: `Frontline.EditorTools` 어셈블리 (Task 5)
- Produces: `Frontline.EditorTools.ExternalEditorSetup.UseVsCode()` — `public static void`, 메뉴 `Frontline/Dev/Use VS Code`. `C:\Users\jomin44\AppData\Local\Programs\Microsoft VS Code\Code.exe`가 있으면 `Unity.CodeEditor.CodeEditor.SetExternalScriptEditor(path)`를 호출한 뒤 `CodeEditor.CurrentEditor.SyncAll()`로 프로젝트 파일을 만든다. 경로가 없으면 `Debug.LogError`. 머신마다 다른 설정이라 저장소에는 이 도구만 두고, 설정값 자체는 커밋하지 않는다.

- [ ] **Step 1: Pipeline 패키지 설치**

브랜치: `chore/<Task6 이슈번호>-dev-tools`
Run: `unity pipeline install --project-path .`
Expected: `Packages/manifest.json`에 Pipeline 패키지가 추가됨. 그다음 `unity open .`로 에디터를 열고 `unity pipeline editors`와 `unity status`를 실행한다 → 이 프로젝트의 에디터가 연결 상태로 보여야 한다.

- [ ] **Step 2: 실행 중 에디터 제어 확인**

Run: `unity recompile .`
Expected: 컴파일 오류 0개 보고.

- [ ] **Step 3: VS Code 연결**

`manifest.json`에 `com.unity.ide.visualstudio`가 있는지 확인한다(없으면 추가). `ExternalEditorSetup.cs`를 작성한 뒤, 열린 에디터에서 `unity command`로 실행하거나 에디터를 닫고 `unity run . --timeout 600 -- -executeMethod Frontline.EditorTools.ExternalEditorSetup.UseVsCode -quit`로 실행한다.
Expected: 저장소 루트에 `.sln`(또는 `.slnx`)과 `*.csproj`가 생성됨(무시 대상이라 커밋 안 됨). `code .`로 열면 C# Dev Kit이 `Frontline.Core` 프로젝트를 인식함.

- [ ] **Step 4: 릴리스 빌드에 Pipeline이 안 들어가는지 확인**

Task 5의 Windows 빌드를 다시 실행하고, `Builds/Windows/HanbandoFrontline_Data/Managed/`에 Pipeline 관련 DLL이 없는지 확인한다. 들어 있다면 그 사실을 PR에 적고, 스펙 8.3("출시 빌드에는 포함하지 않음")에 따라 제외 방법(에디터 전용 여부 확인)을 같은 PR에서 처리한다.

- [ ] **Step 5: 커밋, PR, 병합**

커밋 메시지: `chore(build): Unity Pipeline 패키지와 VS Code 연결 도구 추가`

---

### Task 7: CI (GitHub Actions)와 main 보호 규칙

**Files:**
- Create: `.github/workflows/ci.yml` (`unity ci init` 생성물 기반)

**Interfaces:**
- Consumes: Task 4·5의 테스트와 빌드 프로필
- Produces: 워크플로 `ci`. 체크 이름 `test` (EditMode + PlayMode)와 `build-windows`. 태그 `v*` 푸시 시 `build-webgl`과 `release` 작업 추가. Task 8이 이 `release` 작업을 쓴다.

- [ ] **Step 1: 생성물 미리 보기**

브랜치: `ci/<Task7 이슈번호>-github-actions`
Run: `unity ci init --provider github --target StandaloneWindows64 --dry-run`
생성된 YAML에서 확인할 것: 러너 OS, 에디터 설치 방식, **라이선스 인증에 필요한 Secrets 이름**, 캐시 대상.

- [ ] **Step 2: 워크플로 작성**

`unity ci init --provider github --target StandaloneWindows64`로 파일을 쓴 뒤 아래처럼 고친다.
- 트리거: `pull_request`(main 대상), `push`(main), `push` tags `v*`
- 작업 `test`: `unity test --mode EditMode`, `unity test --mode PlayMode`. 결과 XML을 아티팩트로 업로드
- 작업 `build-windows`: `needs: test`, `unity build --profile Windows -o Builds/Windows/HanbandoFrontline.exe`. 결과를 zip 아티팩트로 업로드
- 작업 `build-webgl`: 태그일 때만, `--profile WebGL`
- 작업 `release`: 태그일 때만, `needs: [build-windows, build-webgl]`. `gh release create ${{ github.ref_name }} --generate-notes`로 두 zip 첨부. `permissions: contents: write`
- `ci init`이 Personal 라이선스 CI 인증을 지원하지 않으면 스펙 8.5대로 GameCI(`game-ci/unity-test-runner@v4`, `game-ci/unity-builder@v4`)로 바꾸고, 그 이유를 PR에 적는다.

- [ ] **Step 3: 사용자에게 Secrets 등록 요청 (사용자 작업)**

Step 1에서 확인한 Secrets 이름 목록과 GitHub 설정 경로(Settings > Secrets and variables > Actions)를 사용자에게 알린다. 사용자가 등록을 마쳤다고 할 때까지 기다린다. 값은 대화에 적지 말라고 안내한다.

- [ ] **Step 4: PR을 열고 CI 통과 확인**

Run: `gh pr create ...` 다음 `gh pr checks --watch`
Expected: `test`와 `build-windows`가 모두 pass. 실패하면 로그를 읽고 원인을 고친다(systematic-debugging).

- [ ] **Step 5: 병합과 저장소 보안·보호 설정**

PR을 Squash merge한 뒤 아래를 설정한다.
- secret scanning과 push protection 켜기: `gh api -X PATCH repos/{owner}/{repo} -f security_and_analysis[secret_scanning][status]=enabled -f security_and_analysis[secret_scanning_push_protection][status]=enabled`
- `main` 보호 규칙(ruleset): PR 필수(승인 0명. 1인 개발이라 리뷰 승인은 요구하지 않음), 필수 체크 `test`·`build-windows`, force push 금지, 삭제 금지. `gh api repos/{owner}/{repo}/rulesets`로 생성.

Expected: `gh api repos/{owner}/{repo}/rulesets/<id>`에서 PR 필수, 필수 체크 2개(`test`, `build-windows`), `non_fast_forward`·`deletion` 규칙이 보인다. secret scanning 상태는 `gh api repos/{owner}/{repo} --jq '.security_and_analysis'`에서 `enabled`.

---

### Task 8: M0 완료 — `v0.0.1` 태그와 릴리스

**Files:**
- Modify: `README.md` (진행 상태를 "M0 완료, 다음 M1"로)

**Interfaces:**
- Consumes: Task 7의 `release` 작업
- Produces: 태그 `v0.0.1`, GitHub Release `v0.0.1`(Windows·WebGL zip 첨부), 닫힌 마일스톤 `M0 기반 세팅`

- [ ] **Step 1: README 갱신 PR**

브랜치 `docs/<Task8 이슈번호>-m0-done`, 커밋 `docs: M0 완료 상태 반영`. PR을 만들고 CI 통과 후 병합한다.

- [ ] **Step 2: 태그와 릴리스**

```powershell
git switch main; git pull
git tag -a v0.0.1 -m "M0 기반 세팅 완료"
git push origin v0.0.1
gh run watch   # 태그 워크플로 완료까지 대기
gh release view v0.0.1 --json assets --jq '.assets[].name'
```
Expected: Windows zip과 WebGL zip 두 개가 출력됨.

- [ ] **Step 3: 마일스톤 닫기와 완료 기준 확인**

`gh api -X PATCH repos/{owner}/{repo}/milestones/<번호> -f state=closed`
스펙 11장 M0 완료 기준("빈 프로젝트가 CLI로 Windows·WebGL 빌드에 성공. CI 통과")을 근거와 함께 보고한다: 로컬 빌드 로그, CI 실행 링크, 릴리스 링크.
