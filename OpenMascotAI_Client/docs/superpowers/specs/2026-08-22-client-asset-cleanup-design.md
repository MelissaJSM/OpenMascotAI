# 클라이언트 에셋 정리 설계 (2026-08-22)

## 배경
서버 2차 정리(2026-08-21) → 클라이언트 코드 정리·최적화(2026-08-22, `2026-08-22-client-cleanup-optimization-design.md`)에 이은 세 번째 단계. 사용자 결정: **미참조로 판정되는 것은 전부 삭제**(NuGetForUnity·미참조 캐릭터 이미지 포함).

## 조사 결과 (2026-08-22)
추적 에셋(스크립트·테스트·TMP 제외) 195개에 대해 GUID 교차 검사(씬·프리팹·ScriptableObject·머티리얼·inputactions·tss·ProjectSettings) + 코드 경로 문자열(`AssetDatabase.LoadAssetAtPath`, `Resources.Load`, `"Assets/…"`) + 앱 아이콘(`ProjectSettings.asset m_Icon` = `Icons/Images/Characters/lucia_intro_idle.png`) + P/Invoke(`LuciaToastListener.dll`) 교차 검사 → **미참조 122개**.

| 대상 | 판정 | 근거 |
|---|---|---|
| `Assets/TextMesh Pro/Examples & Extras/` (284파일, 6.9MB) | **삭제** | 프로젝트 자산에서 참조 0, 서드파티 예제(과거 프로젝트 `using`이 박혀 있던 3파일 포함) |
| `Assets/Icons/` 145개 중 미참조 101개 | **삭제** | 구 light 스킨·구 UI(캘린더 화살표·드롭다운 배경·RAG 옵션·입력창 스킨 등); 현재 UI는 `UiSprites`(런타임 생성)·`UI/Baked/*.png`·베이커 | 참조 중인 44개(Buttons 24·Images 6·Panels 6·Scrolls 4·Toggles 4) 유지 |
| `Icons/Images/Characters/` 13개 중 `Lucia_SD.png`, `lucia_intro_{angry,happy,sad,surprise,think}.png`, `emotion_idle.png` | **삭제**(사용자 결정) | 참조 0(`lucia_intro_idle.png`는 앱 아이콘, 감정 5종은 씬 참조 → 유지) |
| `Icons/Emojis/{emoji_pretty.json, sheet_twitter_64.png}` | 유지 | `TextMesh Pro/Resources/Sprite Assets/emoji_pretty.asset`이 참조 |
| `Assets/Packages/Newtonsoft.Json.13.0.4/` 전체, `Assets/NuGet/`, `Assets/packages.config`, `Assets/NuGet.config` | **삭제** | `grep Newtonsoft Assets/Scripts` 0건 — 직렬화는 `JsonUtility`; NuGetForUnity는 Newtonsoft 설치용이었음. README의 "Newtonsoft.Json" 표기 정정 |
| `Assets/SampleSounds/sample.wav`, `Assets/UI Toolkit/` (UI Toolkit 미사용), `Assets/Scenes/SampleScene_Profiles/`, `Assets/Icons/Sample.ico` | **삭제** | 참조 0 |
| `Assets/csc.rsp`(`-unsafe`), `Assets/mcs.rsp` | **삭제** | Assembly-CSharp에 `unsafe` 0건(Live2D는 자체 asmdef `allowUnsafeCode`) |
| `MainScene` 루트 `dump` GameObject | **삭제** | RectTransform+CanvasRenderer만, 자식 0, 참조 0 — 고아 |
| 프리팹 15개, `Resources/GraphicsPresets*`, `UI/Baked/*`, `Plugins/x86_64/LuciaToastListener.dll`, `InputSystem_Actions.inputactions`, `Live2D/`·`Fonts/`·`StreamingAssets/`(gitignore)·`CharacterPacks/`·`Packages/com.*` | 유지 | 참조 중 또는 범위 밖 |

씬 내 비활성 GameObject 40개는 전부 정상(탭 페이지·드롭다운 Template·NavRail Selected 마커·잠금/캡처 패널) → 손대지 않음.

## 검증
- 태스크마다 배치 컴파일 `error CS` 0 + EditMode 테스트 **899/900 유지** + (마지막) 배치 빌드 `PlayerBuild.Win64` 성공(스트리핑·리소스 누락 회귀) + 빌드 실행 `Player.log` 예외 0.
- 씬 변경은 `dump` 제거 1건만(에디터 스크립트 배치 실행; diff가 해당 3블록 삭제뿐인지 확인).
- 커밋: 삭제 그룹별 독립(`chore(client):`), `main` 직접.

## 후속
저장소 전반 잔여물(루트·서버·클라 공통: `.idea`, `Builds/` 구 산출물 안내, 문서) — 다음 단계.

## 구현 결과 (2026-08-22, 커밋 1ba7518..472964f)
- `4a32504` 미참조 에셋 삭제: `TextMesh Pro/Examples & Extras`(284파일), `Icons/` 100개(남은 45개는 참조 중), `SampleSounds/`, `UI Toolkit/`, `Scenes/SampleScene_Profiles/`, `csc.rsp`/`mcs.rsp`, `NuGet/`+`packages.config`+`NuGet.config`+`Assets/Packages/Newtonsoft.Json.13.0.4`(코드 사용 0 — `JsonUtility`). 544 파일 / 118k줄 삭제.
- `d9d8166` README 직렬화 표기 `JsonUtility`로 정정, `SceneMissingScriptScan.RemoveOrphanRoot(-orphanName)` 추가.
- `472964f` MainScene 고아 루트 `dump` 제거(배치; diff = 해당 3블록 46줄 삭제만).
- 검증: 컴파일 error 0, EditMode **899/900 유지**, IL2CPP 빌드 Succeeded(errors 0, warnings 4→1), 빌드 40s 실행 `Player.log` 예외 0(서버 미기동 상태 — 로드 타임만).
- 판정 보정: 정찰의 "Images 6 referenced"는 경로 공백 글롭 오류였고 실제 참조는 `lucia_intro_idle`(앱 아이콘+씬)·`lucia_intro_{happy,angry,sad,think}`(씬)뿐 → 감정 이미지 5종·`Lucia_SD`·`lucia_intro_surprise`·`emotion_idle` 삭제(사용자 결정). 이름 참조로 보였던 `in_panel2/object_panel/screen_normal`은 `GpuVramItemUI`의 `sprite.name` 판별(민무늬 배경)이라 스프라이트 부재 시 무해 → 삭제.
- 수동 확인(사용자): 설정창·로그창·캡처 뷰·잠금 패널 등 UI 스프라이트 깨짐(흰 사각형/분홍) 없는지 1회 훑기, 앱 아이콘 정상.

