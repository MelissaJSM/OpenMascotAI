# OpenMascotAI_Client 작업 규칙

1. 네임스페이스 = 폴더. `Assets/Scripts/OpenMascotAI/<Folder>/` 안의 타입은 `OpenMascotAI.<Folder>` 네임스페이스를 쓴다(하위 폴더는 `.Sub`). `Status/` 같은 잡동사니 폴더를 다시 만들지 않는다.
2. asmdef 경계: Audio·Characters·Diagnostics·Intro·Layout·Localization·Notifications·Settings·Server.Protocol·Capture.Sampling은 순수 로직·EditMode 테스트 대상 / 나머지(GUI·Server·Windows·Capture·Live2D·AudioBridge)는 Assembly-CSharp(MonoBehaviour). 파서·계산·포맷 같은 순수 로직은 asmdef 쪽에 두고 테스트를 붙인다. 새 asmdef는 순환 위험을 확인한 뒤에만.
3. MonoBehaviour 분할은 `partial class`로 — 클래스명·스크립트 GUID(.meta)·직렬화 필드는 원 파일에 남긴다(씬/프리팹 참조 보존). 파일 이동은 .cs와 .meta를 함께 `git mv`.
4. 검증: 배치 컴파일 `error CS` 0 + EditMode 테스트(2026-08-22 기준선 899건 중 898 통과; 실패 1건 `OrtUnityEnvTest.GetOrtLibPathExists`는 서드파티 기존) — 배치 빌드는 `-executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir <dir>` + 변경 범위의 PlayMode 수동 확인. 에디터가 프로젝트를 열고 있으면 배치 실행이 실패한다.
5. 성능 변경은 디버그 탭 측정 모드("측정 시작" → 60초 유휴 CPU/프레임/GC, startup·load 단계 타임라인, capture 분해 → "측정 결과 복사")로 전후 수치를 남긴다.
