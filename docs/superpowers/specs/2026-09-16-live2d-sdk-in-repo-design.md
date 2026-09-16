# Live2D Cubism SDK 저장소 공개·Core 자동 설치기 — 설계

- 작성: 2026-09-16
- 상태: 구현 완료(2026-09-16) — 헤드리스 설치·빌드 가드 실측 OK(가드가 빌드 차단, 설치 12초·47엔트리·백업과 바이트 동일, 정상 빌드 성공). 창 UI(§6 수동 1~2)는 사용자 실측 대기.
- 배경: 이전 프로젝트에서 "복제한 뒤 Live2D SDK를 따로 받아 임포트하라"는 안내에 문의가 많았다. 저장소를 복제해 Unity로 열면 바로 굴러가게 하되, Live2D의 배포 조건을 어기지 않는 선을 찾는다.

## 1. 라이선스 사실 (원문 기준)

SDK 5-r.4.2(BiRP)의 `Assets/Live2D/Cubism/LICENSE.md`는 구성요소를 둘로 나눈다.

| 구성 | 라이선스 | 소스 저장소 공개 |
|---|---|---|
| Cubism Unity Components — `Core/`(C# 래퍼)·`Framework/`·`Rendering/`·`Editor/`·`Plugins/Editor/` | Live2D Open Software License | **가능**. §2.2.3 "받는 제3자가 이 계약을 승계하는 조건으로 배포 가능". §5.1·5.7 라이선스 표기·저작권 고지를 지우지 말 것. Live2D 자신도 이 부분을 GitHub(CubismUnityComponents)에 공개한다. |
| Cubism Core — `Plugins/{Android,Experimental,HarmonyOS,iOS,Linux,macOS,Windows}/` 네이티브 바이너리 (`Plugins/RedistributableFiles.txt`의 19개) | Live2D Proprietary Software License | **불가**. §6.2 "소프트웨어 전부 또는 일부를 배포·공개하지 못한다". §5.1 재배포는 "최종 사용자에게 제공하는 파생 저작물(앱) 안에 포함된 형태"에 한한다. 소스 저장소의 dll은 앱이 아니다. |
| `Samples/`(샘플 모델 67MB) | Free Material License + 모델별 약관 | 올리지 않는다. 프로젝트 코드·씬이 참조하지 않음(확인). |

배포용 exe(Releases)에 Core를 넣는 것은 "파생 저작물 안에 포함"이라 정상이며 이 스펙의 범위 밖이다.

다운로드 페이지(`https://www.live2d.com/en/sdk/download/unity/`)의 문구: **"Downloading or launching this software shall constitute consent to the Software License Agreement."** 동의는 체크박스가 아니라 행위로 성립한다. 실제 파일은 `https://cubism.live2d.com/sdk-unity/bin/CubismSdkForUnity-5-r.4.2.unitypackage`에 인증 없이 공개돼 있고(200 OK, 24,958,148바이트), 구버전도 전부 남아 있어 버전 고정이 가능하다.

**BiRP 주의**: 다운로드 목록에서 BiRP 최신은 5-r.4.2, 5-r.5 정식은 URP 전용이다. 두 계열이 같은 폴더에 버전 이름만 다르게 놓여 있으므로 "최신"을 받으면 안 되고 파일명을 고정한다.

## 2. 결정

1. `Assets/Live2D/Cubism/`을 저장소에 넣는다. 단 **Core 바이너리 7개 플랫폼 폴더**와 **Samples/**(각각의 폴더 `.meta` 포함)는 제외한다. LICENSE.md·NOTICE·README·CHANGELOG·cubism-info.yml·`Plugins/LICENSE.md`·`Plugins/RedistributableFiles.txt`는 그대로 포함한다(§5.1).
2. 에디터 설치기가 Core를 **Live2D 서버에서 직접** 받아 Plugins 플랫폼 폴더만 채운다. 저장소는 Core를 한 바이트도 담지 않는다.
3. 설치기는 우리 창에서 라이선스 동의를 명시적으로 받은 뒤에만 다운로드한다. 다운로드 페이지 열기·받아둔 파일 선택 경로도 제공한다.
4. 버전은 **BiRP 5-r.4.2로 고정**하고 설치 전에 패키지 안의 `cubism-info.yml`로 검증한다.

남는 회색 지대: Live2D의 집계 페이지(`sdk_dl/`)를 거치지 않아 그쪽 다운로드 통계에 잡히지 않는다. 라이선스 조항 위반은 아니다. 사용자가 이를 알고 자동 다운로드까지 넣기로 결정했다.

## 3. .gitignore

기존 `OpenMascotAI_Client/Assets/Live2D/`·`Assets/Live2D.meta` 두 줄을 지우고 아래로 바꾼다.

```
# Live2D Cubism SDK — Framework(Open Software License)는 추적, Core 바이너리(Proprietary)·샘플은 제외.
# Core는 Editor 설치기(OpenMascotAI/Live2D Cubism Core 설치)가 Live2D 서버에서 받아 채운다.
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/Android/
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/Android.meta
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/Experimental/
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/Experimental.meta
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/HarmonyOS/
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/HarmonyOS.meta
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/iOS/
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/iOS.meta
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/Linux/
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/Linux.meta
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/macOS/
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/macOS.meta
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/Windows/
OpenMascotAI_Client/Assets/Live2D/Cubism/Plugins/Windows.meta
OpenMascotAI_Client/Assets/Live2D/Cubism/Samples/
OpenMascotAI_Client/Assets/Live2D/Cubism/Samples.meta
```

폴더 `.meta`까지 제외하는 이유: 폴더만 없고 `.meta`가 있으면 Unity가 고아 meta를 지우고, 설치기가 폴더를 만들 때 새 GUID를 만든다. 설치기가 패키지의 폴더 엔트리(`.meta` 포함)를 함께 쓰면 GUID가 SDK 원본과 같아진다.

## 4. 설치기 (Editor 전용)

위치: `Assets/Scripts/OpenMascotAI/Editor/Live2DSdk/`, asmdef `OpenMascotAI.Live2DSdk.Installer`(includePlatforms Editor, 참조 없음). Live2D 어셈블리를 참조하지 않으므로 Framework 컴파일 여부와 무관하게 뜬다. EditMode 테스트가 asmdef 참조로 순수 부분을 검증한다.

### 4.1 구성

| 단위 | 역할 | 의존 |
|---|---|---|
| `CubismSdkSpec` | 상수: 버전 `5-r.4.2`, 파일명, 다운로드 URL, 페이지 URL, 라이선스 URL 2개, Windows x64 dll의 SHA-256 `c4599835b0349fcae774cedc6dbd0057743fa503d4cc0af8f9022ca3dd845634`(240,656바이트), 대상 플랫폼 폴더 7개 | 없음 |
| `UnityPackageReader` (순수) | gzip+tar 스트림 → 엔트리 목록 `{guid, pathname, asset(byte[] 또는 null=폴더), meta(string)}`. 512바이트 헤더·ustar name+prefix·8진 크기·타입 '0'/'5'만 처리(패키지는 `guid/asset`, `guid/asset.meta`, `guid/pathname` 세 파일뿐이라 longname 불필요). `pathname` 첫 줄만 쓴다(줄바꿈·"00" 꼬리 무시). | 없음 |
| `CubismCorePlan` (순수) | 엔트리 목록 → 설치 목록. 규칙: pathname이 `Assets/Live2D/Cubism/Plugins/<7개 중 하나>` 또는 그 하위이면 채택(폴더 엔트리 포함). 그 외(Framework·Plugins/Editor·LICENSE·Samples)는 버린다. 패키지의 `Assets/Live2D/Cubism/cubism-info.yml`에서 `version:` 줄을 읽어 `5-r.4.2`가 아니면 실패(`WrongVersion`, 실제 버전 문자열 포함). 없으면 실패(`NoInfo`). | 없음 |
| `CubismCoreStatus` (순수 판정 + IO 얇은 껍질) | `Missing`(dll 없음) / `Installed`(dll 있고 해시 일치) / `Unverified`(dll 있고 해시 불일치). 판정 함수는 `(exists, sha256)`를 받는 순수 함수. | 없음 |
| `CubismCoreInstaller` | 다운로드(`UnityWebRequest` + `DownloadHandlerFile`, 임시 파일은 OS 임시 폴더(`Path.GetTempPath()`)에 무작위 이름으로 두고 성공·실패 모두 지운다) → `UnityPackageReader` → `CubismCorePlan` → 파일 쓰기(폴더 엔트리는 mkdir + `.meta`) → `AssetDatabase.Refresh()` → 상태 재판정. 진행률은 `EditorUtility.DisplayProgressBar`. 실패는 예외 대신 `InstallResult{ok, message}`. | Reader·Plan·Status |
| `CubismCoreSetupWindow` (EditorWindow) | §4.2 | Installer |
| `CubismCoreAutoPrompt` (`[InitializeOnLoad]`) | 도메인 리로드 뒤 `delayCall`에서 상태가 `Missing`이고(`Unverified`는 경고 로그만) `Application.isBatchMode`가 아니면 창을 연다. `SessionState`로 에디터 세션당 1회만 자동으로 띄운다(수동은 메뉴). | Status·Window |
| `CubismCoreBuildGuard` (`IPreprocessBuildWithReport`) | 상태 `Missing`이면 빌드를 `BuildFailedException`으로 막는다(안 막으면 플레이어가 Live2D 로드에서 죽는다). `Unverified`는 경고만. | Status |

`CubismCoreStatus`의 `Installed`는 "알려진 Core 빌드"임을 뜻할 뿐 "정확히 5-r.4.2"를 보장하지 않는다 — 5-r.4.1의 Windows x64 dll도 같은 SHA-256이라 dll 해시만으론 두 버전을 구분할 수 없다. 실제 버전 판정(5-r.4.2인지 거부할지)은 설치 시점에 `cubism-info.yml`을 읽는 `CubismCorePlan`이 담당한다.

메뉴: `OpenMascotAI/Live2D Cubism Core 설치…` → 창.

### 4.2 창

문구는 한국어·영어를 나란히 둔다(복제하는 사람이 한국어 사용자가 아닐 수 있다. Editor 폴더는 i18n 스캔 대상이 아니라 `t()`를 쓰지 않는다).

1. 제목: "Live2D Cubism Core 설치 / Install Live2D Cubism Core".
2. 설명: 이 프로젝트는 **Cubism SDK for Unity 5-r.4.2 (BiRP)** 의 Core 바이너리가 필요하다. Framework는 저장소에 있고, Core는 Live2D 배포 조건상 저장소에 넣을 수 없어 Live2D 서버에서 직접 받는다.
3. 링크 버튼 2개: Proprietary Software License / Open Software License (각각 `Application.OpenURL`).
4. 체크박스: "Live2D 사용권 계약에 동의합니다 / I agree to the Live2D license agreements". 세션 간 저장하지 않는다(창을 열 때마다 다시 켠다).
5. 주 버튼 "다운로드·설치 / Download & Install" — 체크박스가 켜졌을 때만 활성. 누르면 §4.1 Installer 실행.
6. 보조 버튼 "다운로드 페이지 열기 / Open download page" — 페이지 URL. 안내: "BiRP 5-r.4.2를 받으세요".
7. 보조 버튼 "받아둔 unitypackage 선택… / Use a downloaded .unitypackage" — `EditorUtility.OpenFilePanel` → 같은 Reader·Plan 경로. 이 경로도 체크박스가 켜져야 활성(파일을 받았다는 것 자체가 동의이지만 창의 규칙을 하나로 둔다).
8. 상태 줄: 현재 상태(`Missing`/`Installed`/`Unverified`)와 마지막 결과 메시지. `Installed`면 주 버튼을 "재설치"로 바꾼다.
9. 매출 1,000만 엔 이상 사업자는 Cubism SDK Release License가 필요하다는 한 줄과 링크.

### 4.3 검증 순서 (Installer)

1. 다운로드 완료(또는 파일 선택) → gzip 해제 오류(deflate 손상·끝까지 읽은 뒤의 CRC 불일치)는 "손상된 파일"로 실패 — 리더가 끝 표식 뒤를 끝까지 비워 CRC가 검사되게 한다.
2. `cubism-info.yml`의 `version:`이 `5-r.4.2`가 아니면 실패. 메시지에 실제 버전과 "URP판이나 다른 버전일 수 있습니다 — BiRP 5-r.4.2를 받으세요"를 넣는다.
3. 설치 목록이 비어 있으면(플랫폼 폴더가 하나도 없음) 실패.
4. 파일 쓰기 → Refresh → Windows x64 dll SHA-256 대조. 불일치는 **경고**(`Unverified`)로 남기고 설치는 성공으로 친다(Live2D가 같은 버전을 재배포할 수 있으므로 막지 않는다). 성공 메시지에 "여전히 안 뜨면 에디터 재시작" 안내를 넣는다(네이티브 플러그인은 세션당 1회 로드).

패키지 전체 해시는 고정하지 않는다(재배포 시 영영 실패하는 것을 피한다). gzip CRC가 전송 손상을 잡는다.

## 5. 문서

- `OpenMascotAI_Client/README.md`: "시작하기" 자리에 "복제 → Unity 6000.3.5f2로 열기 → 자동으로 뜨는 Live2D Cubism Core 설치 창에서 동의·설치(또는 메뉴)" 3줄과 BiRP 5-r.4.2 명시, 사업자 Release License 한 줄.
- 루트 `README.md` 라이선스 문단은 이미 Live2D 배포 조건을 언급하므로 유지.
- `OpenMascotAI_Client/CLAUDE.md`에 "Live2D Framework는 추적, Core 바이너리·Samples는 미추적(설치기)" 한 줄.

## 6. 테스트

### EditMode 신규 — `Tests/EditMode/Live2DSdk/` (asmdef `OpenMascotAI.Live2DSdk.Installer.Tests`)

테스트 헬퍼 `TinyTarWriter`로 메모리 안에서 tar.gz를 만든다(엔트리 이름·바이트만 받는 40줄짜리).

`UnityPackageReader`
1. 파일 엔트리(asset·asset.meta·pathname) → guid·pathname·바이트·meta가 그대로 나온다.
2. 폴더 엔트리(asset 없음) → asset이 null이다.
3. pathname에 줄바꿈과 "00" 꼬리가 있어도 첫 줄만 쓴다.
4. 512바이트 경계에 걸치지 않는 크기(예: 700바이트)도 패딩을 건너뛰고 다음 엔트리를 읽는다.

`CubismCorePlan`
5. 7개 플랫폼 폴더 아래 파일·폴더 엔트리만 채택하고 Framework·Plugins/Editor·Plugins/LICENSE.md·Samples는 버린다.
6. `cubism-info.yml`의 version이 `5-r.5`면 `WrongVersion`과 그 문자열을 돌려준다.
7. `cubism-info.yml`이 없으면 `NoInfo`.
8. 채택 목록이 비면 실패.
9. 대상 경로는 pathname 그대로(프로젝트 상대)다.

`CubismCoreStatus`
10. `(exists=false)` → Missing, `(true, 일치)` → Installed, `(true, 불일치)` → Unverified.

### 수동

1. Core 플랫폼 폴더 7개를 지우고 Unity를 열면 설치 창이 자동으로 뜬다. 체크박스 전엔 설치 버튼이 비활성이다.
2. 동의 → 다운로드·설치 → 진행률 → "설치 완료", 상태 `Installed`, `Plugins/Windows/x86_64/Live2DCubismCore.dll`이 생기고 Live2D 캐릭터가 Play에서 정상 표시된다.
3. 파일 선택 경로로 URP 5-r.5 패키지를 고르면 버전 불일치로 거부된다.
4. Core가 없는 상태에서 Win64 빌드를 돌리면 빌드가 명확한 메시지로 실패한다.
5. 저장소를 새 폴더에 복제해 열었을 때 Framework 컴파일 오류가 없고(`error CS` 0) 설치 창이 뜬다.

## 7. 범위 밖

- URP판 지원, 다른 SDK 버전 선택 UI.
- Live2D 집계 페이지 경유.
- 배포 exe 패키징(이미 Core 포함).
- Core 버전 인상 시의 "기존 7개 폴더 선삭제" 단계(지금은 5-r.4.2 고정이라 파일 집합이 늘 같다).
