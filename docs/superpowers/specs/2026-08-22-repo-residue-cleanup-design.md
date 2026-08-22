# 저장소 전반 잔여물 정리 (2026-08-22)

## 배경
서버 2차 정리(08-21) → 클라 코드 정리(08-22) → 클라 에셋 정리(08-22)에 이은 네 번째·마지막 단계. 범위는 두 하위 프로젝트 바깥(루트)과 하위 프로젝트 루트의 비-소스 잔여물.

## 조사 결과
- **추적 파일(루트)**: `.gitattributes`, `.gitignore`, `scripts/package-release.ps1` 뿐. 루트 README 없음.
- **`.gitignore`**: 서버 로컬 데이터(`data/`, `audio_files/`, `temp_images/`, `config*.json`, `*.migrated`, `mysqldata.sql`), 클라 Unity 생성물·`Builds/`·`Live2D/`·`Fonts/`·`StreamingAssets/`·`CharacterPacks/`·`Packages/com.*`·`NativePlugins` 중간 산출물, 공통(`.superpowers/`, `*.log`, `/dist/`)을 이미 전부 덮음 → 추적 대상에 잔여물 0.
- **로컬 디스크(미추적, 전부 gitignore 대상)**: 아래 표. 사용자 데이터·빌드 산출물이라 **자동 삭제하지 않고 안내만** 한다(합의 원칙: 저장소 정리는 추적 상태 기준, 로컬 데이터는 사용자 결정).

| 위치 | 내용 | 판정 |
|---|---|---|
| `OpenMascotAI_Client/Builds/` (2.4GB) | 현재 `OpenMascotAI.exe` 빌드 + 구 `LuciaProject.exe`·`LuciaProject_Data`·`LuciaProject_BackUpThisFolder_*`·`LuciaProject_BurstDebugInformation_DoNotShip` | 구 `LuciaProject*` 4개는 삭제 가능(패키징 스크립트가 이미 제외) — **사용자 결정** |
| `OpenMascotAI_Client/*.csproj`, `*.sln` | Unity가 재생성. 그중 `VadDotNet.csproj`·`GameManager.csproj`·`com.whisper.unity*.csproj`·`Unity.GraphicTests.Performance.Universal.Runtime.csproj`는 제거된 asmdef의 stale 파일 | 삭제 가능(에디터가 다시 만들지 않음) — **사용자 결정** |
| `OpenMascotAI_Client/NativePlugins/LuciaToastListener/{.obj,.exp,.lib,spike_test.ps1}` | 네이티브 DLL 빌드 중간 산출물(소스 `.cpp`·빌드 `.cmd`·`.dll`만 필요) | 삭제 가능 — **사용자 결정** |
| `OpenMascotAI_Server/config_hiyori.json`, `config.json.migrated`, `mysqldata.sql` | 구 설정 백업·DB 마이그레이션 이전 덤프 | 사용자 데이터 — **사용자 결정** |
| `OpenMascotAI_Client/.superpowers/` | 브레인스토밍 시각 컴패니언 임시물 | 삭제 가능 |

## 설계(추적 변경)
1. 루트 `README.md` 신설 — 모노레포 안내(구성 표·버전 일치 규칙·빠른 시작·설계 문서 위치·라이선스). 하위 README 내용은 중복하지 않고 링크.
2. 그 외 추적 변경 없음(`.gitignore`·`.gitattributes`·`scripts/`는 현행 유지).

## 검증
- `git status` clean, `git ls-files | grep -v "^OpenMascotAI_"` = `.gitattributes .gitignore README.md scripts/package-release.ps1 docs/...`.
- 루트 README의 링크 대상 파일 존재 확인.

## 구현 결과
- 루트 `README.md` 추가(이 spec과 같은 커밋).
- 로컬 잔여물 표는 사용자 안내용 — 삭제 여부는 사용자가 결정.
