## 요약
<!-- 이 PR이 무엇을 하는지 한두 문장으로 -->

## 관련 이슈
Closes #

## 변경 내용
-

## 스크린샷·영상
<!-- 화면이 바뀐 경우 첨부. 해당 없으면 "해당 없음" -->

## 테스트 방법
<!-- 리뷰어가 따라 할 수 있는 명령이나 절차 -->
```powershell
pwsh tools/local-check.ps1   # EditMode·PlayMode 테스트 + Windows 빌드
```

## 체크리스트
- [ ] CI `test` 통과
- [ ] 로컬 검사 통과 (`tools/local-check.ps1`: PlayMode 테스트, Windows 빌드)
- [ ] 씬·프리팹 충돌 없음
- [ ] 데이터 수치 변경 시 밸런스 메모 작성 (해당 없으면 체크)
- [ ] 비밀값(라이선스, 키)이 포함되지 않음
