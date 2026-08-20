# 스파이크 결과: LuciaToastListener (2026-07-09)

- **결과: 성공.** 무패키지 프로세스(PowerShell 5.1 호스트)에서 `UserNotificationListener.RequestAccessAsync()`가 Allowed 반환 (status=1). sparse MSIX 등록 불필요.
- 테스트 토스트 발사 후 DLL이 정상 감지: `Windows PowerShell | Lucia Spike - toast from powershell`
- 빌드 참고: 소스가 UTF-8(한글 주석)이므로 `cl`에 `/utf-8` 플래그 필수 (CP949 환경에서 미지정 시 파싱 오류).
- 결론: Phase 2(WindowsToastWatcher) 유니티 통합 진행 가능. 유니티 에디터/빌드 exe는 권한 주체가 다르므로 첫 실행 시 알림 액세스 허용이 별도로 필요할 수 있음.
