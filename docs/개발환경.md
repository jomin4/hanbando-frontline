# 개발 환경

점검일: 2026-12-03

## 하드웨어
| 항목 | 사양 | 비고 |
|---|---|---|
| OS | Windows 11 Pro (빌드 26300, 64비트) | |
| CPU | AMD Ryzen 7 250 (8코어 16스레드) | |
| RAM | 16GB DDR5 5600 | 에디터 + VS Code + 브라우저 동시 사용 시 빠듯함 |
| GPU | AMD Radeon 780M (내장), 2560×1600 | 2D(URP) 전용 프로젝트로 제한하는 이유 |
| 디스크 | NVMe SSD 512GB (여유 약 240GB) | |

## 엔진과 도구
| 도구 | 버전 | 용도 |
|---|---|---|
| Unity Editor | 6000.6.11f1 (Windows·WebGL 빌드 모듈) | 게임 엔진. 버전 고정 |
| Unity 라이선스 | Personal | |
| Unity Hub | 4.0.2 (Microsoft Store 설치) | 에디터·모듈 관리 |
| Unity CLI | 1.0.1 | 프로젝트 생성, 빌드, 테스트, 실행 중 에디터 제어, CI |
| Unity Pipeline 패키지 | 1.0.1 | CLI ↔ 실행 중 에디터 연결 (개발 전용) |
| VS Code | 1.148 | 코드 편집 |
| VS Code 확장 | Unity 1.3.2, C# 11.10.7, C# Dev Kit 11.12.6 | Unity 연동, 자동완성, 디버깅 |
| Git | 2.56 | 형상관리 |
| Git LFS | 3.8.1 | 이미지·사운드·폰트 등 큰 파일 관리 |
| GitHub CLI | 2.104 | 저장소, 이슈, PR, 릴리스 |
| .NET SDK | 10.0.403 | |

## AI 개발 도구
| 도구 | 용도 |
|---|---|
| Claude Code — Unity 공식 플러그인 | 2D, UI, 사운드, WebGL 최적화 등 Unity 관련 스킬 |
| Claude Code — superpowers 플러그인 | 기획, 테스트 우선 개발, 코드 리뷰 등 작업 절차 |

## 알려진 사항
- `unity doctor`: Windows 긴 경로(260자 제한 해제)가 꺼져 있다는 경고. 현재 경로가 짧아서 문제없음. 필요하면 관리자 권한으로 켬.
- URP 패키지 첫 임포트 시 `TraceVirtualOffset.urtshader` 관련 오류 로그 1건 (3D 조명용 에디터 리소스, 2D 프로젝트와 무관. 종료 코드 0).
- 출시 단계에서 추가: butler(itch.io 업로드 도구), itch.io 계정.
