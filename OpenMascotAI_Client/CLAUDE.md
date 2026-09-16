# OpenMascotAI_Client 작업 규칙

1. 네임스페이스 = 폴더. `Assets/Scripts/OpenMascotAI/<Folder>/` 안의 타입은 `OpenMascotAI.<Folder>` 네임스페이스를 쓴다(하위 폴더는 `.Sub`). `Status/` 같은 잡동사니 폴더를 다시 만들지 않는다.
2. asmdef 경계: Audio·Characters·Diagnostics·Intro·Layout·Localization·Notifications·Settings·Server.Protocol·Capture.Sampling은 순수 로직·EditMode 테스트 대상 / 나머지(GUI·Server·Windows·Capture·Live2D·AudioBridge)는 Assembly-CSharp(MonoBehaviour). 파서·계산·포맷 같은 순수 로직은 asmdef 쪽에 두고 테스트를 붙인다. 새 asmdef는 순환 위험을 확인한 뒤에만.
3. MonoBehaviour 분할은 `partial class`로 — 클래스명·스크립트 GUID(.meta)·직렬화 필드는 원 파일에 남긴다(씬/프리팹 참조 보존). 파일 이동은 .cs와 .meta를 함께 `git mv`.
4. 검증: 배치 컴파일 `error CS` 0 + EditMode 테스트(2026-08-22 기준선 899건 중 898 통과; 실패 1건 `OrtUnityEnvTest.GetOrtLibPathExists`는 서드파티 기존) — 배치 빌드는 `-executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir <dir>` + 변경 범위의 PlayMode 수동 확인. 에디터가 프로젝트를 열고 있으면 배치 실행이 실패한다.
5. UI 문구는 번역을 전제로 쓴다 — 화면에 보이는 새 한국어 문구는 `Loc.T`/`Loc.F`로 감싸고(상수로 두는 문구는 선언 줄에 `// loc-key`), 화면에 안 보이는 한국어(로그·오브젝트 이름·비교용 원문)는 같은 줄에 `// loc-ignore`를 단다. 번역은 `scripts/i18n/i18n_scan.py`(`violations` 감싸기 위반 · `missing` 표 누락 · `fill` 표 채우기)로 확인·보충하고, 저장소 루트에서 `python -m pytest scripts/i18n`이 통과해야 한다.
6. 성능 변경은 디버그 탭 측정 모드("측정 시작" → 60초 유휴 CPU/프레임/GC, startup·load 단계 타임라인, capture 분해 → "측정 결과 복사")로 전후 수치를 남긴다.
7. **Live2D SDK는 Framework만 추적합니다.** `Assets/Live2D/Cubism/Plugins/{Android,Experimental,HarmonyOS,iOS,Linux,macOS,Windows}`와 `Samples/`는 .gitignore에 있고, Core는 `Editor/Live2DSdk/` 설치기(메뉴 `OpenMascotAI > Live2D Cubism Core 설치… (Install Cubism Core)`, 배치는 `CubismCoreInstaller.InstallHeadless`)가 BiRP 5-r.4.2를 받아 채웁니다.
