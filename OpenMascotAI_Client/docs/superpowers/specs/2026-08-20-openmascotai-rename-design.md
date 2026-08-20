# OpenMascotAI 정식 명칭 전환 설계 (ProjectLucia → OpenMascotAI)

날짜: 2026-08-20 · 승인: 사용자 (A안)

## 배경과 목표

가칭 "ProjectLucia"를 정식 명칭 **OpenMascotAI**로 전면 개명한다. 사용자가 이미 작업 사본을
`Documents/GitHub/OpenMascotAI/OpenMascotAI_Client`(Unity 클라, 최신본 확인됨)와
`OpenMascotAI_Server`(구 Lucia_backup 원본, venv·Models 등 런타임 포함)로 이동·개명해 두었다.
이 폴더는 현재 어떤 git 리포에도 속하지 않는다(홈 CoTras 리포에서 untracked).

참고: 2026-08-18에 "OpenMascotte"라는 이름으로 동일한 개명을 한 차례 완료한 기록이 있다
(`docs/superpowers/plans/2026-08-18-openmascotte-rename-and-publish.md`). 그 결과물 리포는 현재
존재하지 않지만, 절차와 함정 목록(직렬화 타입명 치환 등)은 검증된 자산이므로 그대로 재사용한다.

## 범위 (사용자 확정)

1. **개명 + 자체 리포 init** — 공개 준비 문서(README 재작성·PUBLISH_CHECKLIST 등)는 이번 범위 아님.
2. 개명 매핑은 8/18 확정 규칙을 이름만 OpenMascotAI로 바꿔 그대로 적용.
3. 홈 리포(CoTras): `.gitignore`에 `/Documents/GitHub/OpenMascotAI/` 추가 + Lucia_backup 이사(삭제) 커밋.
   옛 `ProjectLucia` 폴더는 백업으로 보존(불변).

## 접근 방식 (A안, 승인됨)

**선(先) 베이스라인 커밋 → 후(後) in-place 개명.**

1. `OpenMascotAI/` 루트에 `.gitignore`·`.gitattributes` 작성 → 비밀 스캔 → `git init -b main` →
   개명 전 상태를 **베이스라인 커밋**으로 기록.
2. 개명 전 테스트 **기준선 실측** (문서 수치 신뢰 금지 — 최근 작업으로 계속 변해 왔음).
3. 검증된 절차로 개명(아래 매핑) — 단계별 커밋.
4. 테스트 재실행, 기준선과 동일 확인 → 최종 커밋. 홈 리포 정리 커밋.

기각한 대안: 새 폴더 복사 개명(남은 원본이 구버전이라 기준 불가), 전역 sed 일괄 치환만(직렬화
참조·캐릭터명 예외 구분 불가).

## 개명 매핑 (전역 규칙)

| 대상 | 전 | 후 |
|---|---|---|
| C# 네임스페이스·식별자 | `ProjectLucia` | `OpenMascotAI` |
| 스크립트 폴더 | `Assets/Scripts/ProjectLucia/` | `Assets/Scripts/OpenMascotAI/` (.meta GUID 유지) |
| asmdef 12개(소스 7·테스트 5, `ProjectLucia.*`) — 파일명·name·rootNamespace·references (Live2D.Cubism 2개는 무관) | `ProjectLucia.*` | `OpenMascotAI.*` |
| Unity 메뉴 (`MenuItem`·`CreateAssetMenu`) | `ProjectLucia/…` | `OpenMascotAI/…` |
| **씬/프리팹/에셋 직렬화 타입명** `m_TargetAssemblyTypeName`·`m_EditorClassIdentifier` (13파일, MainScene만 62줄) | `ProjectLucia.*` | `OpenMascotAI.*` — **누락 시 UnityEvent 배선 전멸(8/18 실측 함정)** |
| HTTP User-Agent (클라 `FileDownloadService.cs` 2곳, 서버 `releases.py` 1곳) | `ProjectLucia/1.0`, `ProjectLucia` | `OpenMascotAI/1.0`, `OpenMascotAI` |
| productName | `LuciaProject` | `OpenMascotAI` |
| applicationIdentifier(Standalone) | `com.DefaultCompany.3D-Project` | `com.melissaindustry.openmascotai` |
| companyName | `MelissaIndustry` | (유지) |
| 씬 표시 문자열 | MainScene `m_text: ProjectLucia`(1곳), IntroScene `m_text: LUCIA`(1곳) | `OpenMascotAI` — 인트로 BrandTitle 글자 수 5→11, 자동 크기/`fontSizeMax` 확인(8/18 때 72→64 클램프) |
| 서버 진입점 | `lucia_manager.py` | `openmascotai.py` + 참조 갱신(`tests/test_lucia_manager.py`→`test_openmascotai.py`, `scripts/setup_env.py`, `README.md`, `tests/test_setup_env.py`) |
| 서버 UI/로그 제품 지칭 | `Project Lucia`(창 제목·`Ui/web/index.html`·`style.css` 등) | `OpenMascotAI` |
| 문서 헤더(README 등 현행 문서의 제품명) | ProjectLucia | OpenMascotAI |

**예외(바꾸지 않음):** 캐릭터 이름 `Lucia`/`루시아`(캐릭터 폴더 id·기본 캐릭터·`CharacterPaths.DefaultId`),
`data/lucia.db` 등 기존 사용자 데이터 경로·config 키·DB 스키마, `docs/superpowers/**` 과거 기록 본문
(8/18 OpenMascotte 언급 포함 — 역사 기록), 외부 리포 URL `MelissaJSM/ProjectLucia_Finetuning_Server`,
저작권자 표기. 애매하면 바꾸지 않고 보고.

## 새 리포 구성

- 루트: `C:/Users/USERNAME/Documents/GitHub/OpenMascotAI` — 클라+서버 모노리포, 브랜치 `main`.
- `.gitignore`: 8/18 규칙을 현 폴더명(`OpenMascotAI_Client/`·`OpenMascotAI_Server/`)으로 치환.
  Unity 산출물(Library·Temp·obj·Logs·UserSettings·.idea·*.csproj·*.sln), 서버 런타임
  (venv·Lib·Models·data·audio_files·temp_images·__pycache__·config*.json·*.migrated·mysqldata.sql),
  대용량·라이선스 자산(Live2D·Fonts·StreamingAssets/Keyword·onnxruntime 패키지 3종·CharacterPacks).
  파일은 디스크에 남고 커밋에서만 제외된다.
- `.gitattributes`: 8/18 버전 재사용(eol=lf, 바이너리 지정).
- 비밀 스캔(베이스라인 add 전 필수): config*.json류가 스테이징에 없는지, api key/token 패턴 0건,
  코드 내 절대 경로 0건(docs 제외).
- 홈 리포: `.gitignore`에 `/Documents/GitHub/OpenMascotAI/` 추가(기존 OpenMascotte 줄은 유지),
  Lucia_backup 삭제(~800건) 스테이징해 이사 커밋. 옛 ProjectLucia 폴더는 건드리지 않음.

## 검증

- **기준선(개명 전 실측)**: Unity EditMode — 필터 `ProjectLucia.Layout.Tests|ProjectLucia.Settings.Tests|ProjectLucia.Characters.Tests|ProjectLucia.Audio.Tests|ProjectLucia.Intro.Tests`(테스트 asmdef 5개 전부).
  서버 — `OpenMascotAI_Server/venv/Scripts/python.exe -m pytest -q`(venv가 이동 후에도 동작하는지 먼저 확인).
- **개명 후**: 같은 테스트를 `OpenMascotAI.*` 필터로 재실행 — **total/passed가 기준선과 동일**해야 한다.
  구 필터명으로 돌리면 0건 실행이 "성공"처럼 보이므로 total 수치 확인 필수(8/18 함정).
- 잔재 검사: `grep -rn "ProjectLucia\|LuciaProject" --include=*.cs --include=*.asmdef --include=*.asset
  --include=*.unity --include=*.prefab --include=*.py --include=*.js --include=*.html --include=*.json .`
  → docs 과거 기록·외부 URL 제외 0건.
- Unity 배치 실행 규칙: `-runTests`에 `-quit` 금지, 실행 전 해당 경로를 연 Unity.exe 없는지 확인,
  새 경로 첫 임포트는 10~40분 소요 가능.
- 수동 스모크(사람, 이번 범위 밖 기록만): 빌드 후 창 제목·인트로 타이틀, 서버 `python openmascotai.py`
  실행·클라 연결, settings.json 등 기존 사용자 데이터 호환.

## 에러 처리·롤백

- 모든 개명 단계는 베이스라인 커밋 이후 수행 — 실패 시 `git checkout`으로 파일 단위 복원.
- 테스트 수치가 기준선과 다르면 원인 규명 전 커밋 금지.
- venv가 경로 이동으로 깨져 있으면(pyvenv.cfg 등) 기준선 실측에 시스템 파이썬 폴백을 쓰고 사실을 기록
  (개명과 무관함을 근거와 함께).
