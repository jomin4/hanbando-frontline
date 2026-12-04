# 문서 지도

| 읽는 목적 | 문서 |
|---|---|
| 게임이 무엇이고 규칙이 어떤지 | [기획서](design/game-design.md) |
| 코드가 어떻게 나뉘어 있고 왜 그런지 | [아키텍처](architecture.md) |
| 무엇을 만들었고 어떤 문제를 어떻게 풀었는지 | [개발 일지](devlog.md) |
| 받아서 실행·테스트·빌드하려면 | [빌드와 테스트](build-and-test.md) |
| 개발 PC와 도구 구성 | [개발 환경](dev-environment.md) |
| 작업 흐름, 브랜치·커밋·PR 규칙 | [기여 규칙](../CONTRIBUTING.md) |
| 외부 에셋 출처와 라이선스 | [크레딧](credits.md) |

## 구현 계획
마일스톤마다 작업 단위로 쪼갠 계획입니다. 각 작업에는 만들 파일, 다른 작업과 주고받는 인터페이스, 먼저 쓸 테스트가 적혀 있습니다.

| 계획 | 범위 | 상태 |
|---|---|---|
| [M0 기반 세팅](plans/m0-foundation.md) | 저장소, 형상관리, Unity 프로젝트, CI, 빌드 | 완료 (`v0.0.1`) |
| [M1-A 전략 프로토타입](plans/m1a-strategy-prototype.md) | Core 규칙 전체, AI, 전략 화면 (작업 14개) | 완료 |

## 폴더
```
docs/
├── README.md            이 문서
├── design/              기획서
├── plans/               마일스톤별 구현 계획
├── images/              README·PR용 스크린샷 (Git LFS)
├── architecture.md
├── devlog.md
├── build-and-test.md
├── dev-environment.md
└── credits.md
```
