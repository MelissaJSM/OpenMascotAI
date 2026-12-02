# OpenMascotAI (Client)

<p align="center"><img src="../docs/brand/hero.png" alt="OpenMascotAI" width="960"></p>

바탕화면 위에 Live2D / VRM 캐릭터가 상주하는 **Windows 데스크톱 컴패니언**의 캐릭터 앱입니다.
Unity 6 기반이며, 대화·목소리·기억은 함께 배포되는 [서버](../OpenMascotAI_Server/README.md)가 맡고(대화는 서버 설정에 따라 외부 서비스로 넘길 수도 있습니다)
캐릭터 앱은 캐릭터 표현과 입출력(텍스트·마이크·화면·알림)을 담당합니다.

> **설치하고 쓰는 방법은 [사용설명서](https://melissa-industry.gitbook.io/openmascotai)에 있습니다**
> ([English](https://melissa-industry.gitbook.io/openmascotai/en)).
> 이 문서는 **개발자용**입니다 — 빌드, 테스트, 프로젝트 구조만 다룹니다.

## 개발 환경

| 항목 | 값 |
|---|---|
| Unity | 6000.3.5f2 (Unity 6) |
| 스크립팅 백엔드 | IL2CPP, Windows x64 |
| Live2D | Cubism SDK for Unity 5-r.4.2 (BiRP 유지) |
| VRM | UniVRM 0.131 (VRM 1.0 / VRMA) |
| 로컬 추론 | ONNX Runtime Unity (asus4) + Silero VAD — 발화 구간 검출만 |

### Live2D Cubism SDK — 복제 후 첫 실행

저장소에는 Cubism SDK for Unity **5-r.4.2 (BiRP)** 의 Framework(Live2D Open Software License)가 들어 있습니다.
Core 네이티브 바이너리(Live2D Proprietary Software License)는 저장소에 넣어 배포할 수 없어 빠져 있습니다. 플레이어 빌드에는 들어갑니다(`Plugins/RedistributableFiles.txt` 의 재배포 가능 파일).

1. 저장소를 복제하고 Unity 6000.3.5f2로 `OpenMascotAI_Client`를 엽니다.
2. Core가 없으면 **Live2D Cubism Core 설치** 창이 자동으로 뜹니다(메뉴 `OpenMascotAI > Live2D Cubism Core 설치… (Install Cubism Core)`로도 열 수 있습니다).
3. 라이선스 링크를 읽고 동의 체크 → **다운로드·설치**. Live2D 서버에서 BiRP 5-r.4.2를 직접 받아 `Assets/Live2D/Cubism/Plugins/` 플랫폼 폴더만 채웁니다.
   직접 받아둔 `.unitypackage`가 있으면 **받아둔 .unitypackage 선택**으로 같은 설치를 할 수 있습니다(URP판·다른 버전은 거부됩니다).

Core가 없으면 플레이어 빌드가 명확한 메시지로 실패합니다. 직전 회계연도 매출 1,000만 엔 이상 사업자가 앱을 배포하려면 [Cubism SDK Release License](https://www.live2d.com/en/download/cubism-sdk/release-license/)가 따로 필요합니다(`Assets/Live2D/Cubism/LICENSE.md`). 사용자가 임의의 모델을 가져오는 이 앱이 Live2D의 확장형 앱(Expandable Application)에 해당하는지는 Live2D에 확인해야 합니다 — 루트 [`THIRD_PARTY_NOTICES.md`](../THIRD_PARTY_NOTICES.md) 4절.

```bash
git clone https://github.com/MelissaJSM/OpenMascotAI.git
```

Unity Hub에서 `OpenMascotAI_Client` 를 엽니다. 패키지(UniVRM, ONNX Runtime Unity 등)는
`Packages/manifest.json` 의 scoped registry·git URL로 자동 복원됩니다. ONNX Runtime 세 패키지는 개발 PC에서 `Packages/` 아래 내장 패키지로 쓰지만 git에서 빠져 있어, 새 클론에서는 npm 레지스트리 판(0.4.2)으로 받아집니다.

### 저장소에 없는 것

릴리스 빌드에는 들어 있지만 git에서 뺀 것들입니다. 복제한 저장소로 빌드하면 아래가 빠집니다.

| 빠지는 것 | 경로 | 빠지면 |
|---|---|---|
| 화면 글꼴(DNF Bit Bit v2, Galmuri11 Bold, GalmuriMono9) | `Assets/Fonts/` (`.meta` 포함 git 제외) | 씬과 프리팹이 가리키는 글꼴 에셋이 없어 화면 글꼴이 달라지고 한글이 제대로 나오지 않을 수 있습니다. 글꼴 조건은 `THIRD_PARTY_NOTICES.md` 1절 |
| 기본 캐릭터 팩(`hiyori`, `DefaultVrma`) | `CharacterPacks/` | 빌드 후처리(`Editor/CharacterPackPostBuild.cs`)가 이 두 폴더만 exe 옆에 복사합니다. 없으면 캐릭터 없이 뜨고 캐릭터 목록에 `(캐릭터 없음)` 이 나옵니다 |
| 음성 구간 감지 모델 | `Assets/StreamingAssets/Vad/silero_vad.onnx` | 앱이 시작할 때 없거나 손상됐으면 Hugging Face 커밋 고정 주소에서 받습니다(`Server/Downloads/DownloadInfo.cs`) |
| Live2D Cubism Core | `Assets/Live2D/Cubism/Plugins/` | 위 설치 창으로 받습니다 |

씬은 `Assets/Scenes/MainScene.unity`(메인)와 인트로 씬으로 구성되며,
**설정창 탭 같은 UI는 씬에 직접 그려져 있지 않고 `Assets/Scripts/OpenMascotAI/Editor/*Baker.cs` 가 베이크합니다.**
씬 파일만 봐서는 전체 UI 구성이 보이지 않으니 주의하세요.

## 빌드와 테스트

```bash
# EditMode 테스트 (Test Runner 또는 배치)
Unity.exe -batchmode -projectPath <path> -runTests -testPlatform EditMode -testResults <xml> -quit

# Win64 플레이어 빌드
Unity.exe -batchmode -quit -projectPath <path> \
  -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir <dir>

# 릴리스 패키징 (zip + sha256)
../scripts/package-release.ps1
```

**에디터가 프로젝트를 열고 있으면 배치 실행이 실패합니다.** 닫고 실행하세요.

UI 문구는 번역을 전제로 씁니다 — 자세한 규칙은 [`CLAUDE.md`](CLAUDE.md)를 보세요.
저장소 루트에서 `python -m pytest scripts/i18n` 이 통과해야 합니다.

## 프로젝트 구조

```
Assets/Scripts/OpenMascotAI/
 ├─ Audio, AudioBridge   Audio=Silero VAD 파이프라인·마이크 링 블록 산술(순수 C#, asmdef)
 │                       AudioBridge=마이크 캡처/메인스레드 디스패처(MonoBehaviour)
 ├─ Capture              화면 캡처 · 전역 핫키 · 캡처 갤러리 · 저해상 샘플러(Sampling/, asmdef)
 ├─ Characters           캐릭터 팩 로더(Live2D/VRM) · 자동 매핑 · 감정 이미지
 ├─ Diagnostics          앱 기록 링 버퍼(설정 창 '개발자 도구' 탭)
 ├─ GUI, Layout          GUI=런타임 UI 배선·컨트롤러(MonoBehaviour), 주제별 하위 폴더
 │                       (Bootstrap·Log·Guide·Window·Widgets·Satellite·Lock·CharacterUi·SettingsUi·Localize)
 │                       Layout=설정 창·대화 기록 창·도움말·트레이 메뉴 순수 모델(asmdef)
 ├─ Intro                인트로 흐름 · 업데이트 확인/적용
 ├─ Jarvis, JarvisHost   Jarvis=자비스 도구·디스패처·위험 판정(asmdef)
 │                       JarvisHost=Unity 글루(IJarvisHost 구현·확인 패널)
 ├─ Live2D               Cubism 제어(표정·모션·립싱크)
 ├─ Localization         UI 문구 테이블·Loc.T/Loc.F(asmdef)
 ├─ Native               Win32/COM interop 공용(Win32·Win32Process·CoreAudio, asmdef)
 ├─ Notifications        토스트/카톡 워처
 ├─ Server               서버 클라이언트(WS/HTTP) · 프로토콜 DTO/파서(Protocol/, asmdef) · 다운로드(Downloads/)
 ├─ Settings             설정 서비스 · 그래픽 프리셋 · 마이그레이션(asmdef)
 ├─ Windows              트레이 · 투명 창 · 프로세스/디스플레이 감시(Tray·Process·Display·Watchers·Audio·Shell)
 └─ Editor               씬 베이커(설정 탭·스킨·캐릭터 UI 등)
CharacterPacks/          기본 캐릭터 팩 (git 제외 — 위 "저장소에 없는 것")
Assets/StreamingAssets/  silero_vad.onnx 등 런타임 자산 (git 제외)
NativePlugins/           네이티브 플러그인
```

`asmdef` 로 나뉜 어셈블리는 순수 로직이라 EditMode 테스트 대상입니다.
MonoBehaviour 쪽(GUI·Server·Windows·Capture·Live2D·AudioBridge)은 `Assembly-CSharp` 에 남습니다.
새 코드를 어디에 둘지는 [`CLAUDE.md`](CLAUDE.md)의 규칙을 따르세요.

## 런타임 데이터 위치

포터블 우선입니다. exe 옆에 쓸 수 있으면 그 옆에, 아니면 `%USERPROFILE%\AppData\LocalLow\MelissaIndustry\OpenMascotAI\` 에 둡니다(`Settings/SettingsPaths.cs`).

| 데이터 | 위치 |
|---|---|
| 설정 | `settings.json` (잠금 비밀번호는 SHA256+salt 해시, 서버 접속 코드 `server.accessToken` 은 평문) |
| 캐릭터 작업본 | `Characters\<id>\` · 동봉 원본은 `CharacterPacks\` |
| 자비스 | 설정 파일 옆 `Jarvis\` (메모·타이머·루틴·별칭·확인 기억·파일 색인) |
| 도움말 캐시 · 카톡 알림 캡처 | `LocalLow` 쪽 `guide_cache_*.md`, `Captures\` |
| 업데이트 작업 | `_update\` (stage·backup·apply.log) |

앱의 **도움말 탭은 저장소의 `docs/manual/{ko,en}/client/guide.md` raw 파일을 직접 읽습니다**(`Layout/GuideSource.cs`).
원격 → 캐시 → 내장 요약(`GUI/Guide/GuideViewer.Sections.cs`) 순으로 폴백하므로, 그 문서를 고칠 때는 앱 파서(`Layout/GuideMarkdown.cs`) 제약을 지켜야 합니다. 규칙은 [`docs/manual/README.md`](../docs/manual/README.md)에 있습니다.

## 알아 둘 것

- **투명 창은 DWM 방식입니다.** D3D11 · 플립 모델 끄기가 빌드 가드로 강제됩니다.
- **IL2CPP에는 `Process.UseShellExecute` 가 없습니다.** 새 실행 코드는 BCL `Process` 대신 Win32 인터롭을 씁니다.
- **CanvasGroup 알파 0 프레임을 렌더하지 마세요.** 투명 창에서 흰 번쩍임이 납니다.
- **캐릭터 앱 쪽 DB가 없습니다.** 대화 기록과 서버 설정은 서버 SQLite에 있고 WebSocket RPC로 조회합니다.
- **자비스 도구는 서버가 실행하는 것(웹 검색·페이지 읽기·기억 관리, 문서 읽기)을 빼고 캐릭터 앱이 실행합니다**(`Jarvis/Tools/*.cs`, 등록 수는 `Tests/EditMode/Jarvis/JarvisToolSetTests.cs` 가 고정). 위험 판정·확인 패널은 `Jarvis/JarvisRiskPolicy.cs`·`JarvisHost/JarvisConfirmPanel.cs`, 되돌리기는 `Jarvis/JarvisUndoJournal.cs`.
- **전역 단축키**: 기본은 Pause = 영역 캡처, Shift+Pause = 화면 캡처. 마이크 켜기·끄기, 말 멈추기, 입력창 열기도 설정 창 '일반' 탭 **단축키** 카드에서 정합니다(`Capture/GlobalHotkey.cs`, 키 규칙 `Settings/HotkeyRules.cs`).

## 외부 라이브러리 / 라이선스

**MIT 라이선스**를 따릅니다. 함께 쓰이는 구성요소는 각자의 라이선스를 따릅니다.

| 구성요소 | 용도 | 라이선스 |
| :--- | :--- | :--- |
| [Live2D Cubism SDK for Unity](https://www.live2d.com/en/sdk/download/unity) 5-r.4.2 | Live2D 캐릭터 | Framework: Live2D Open Software License · Core: Live2D Proprietary Software License |
| [UniVRM](https://github.com/vrm-c/UniVRM) 0.131.2 | VRM 1.0 · VRMA | MIT (UniGLTF는 패키지 안 `LICENSE.md`, VRM-1.0은 저장소 루트 `LICENSE.txt`) |
| [ONNX Runtime Unity (asus4)](https://github.com/asus4/onnxruntime-unity) 0.4.2 | VAD 추론 | MIT (ONNX Runtime 본체도 MIT) |
| Emoji Search API for TextMeshPro 1.1.5 | TextMesh Pro 이모지 표시 | MIT 허가문 |
| Silero VAD 모델 (`deepghs/silero-vad-onnx`) | 발화 구간 검출 모델 | MIT (원본 [snakers4/silero-vad](https://github.com/snakers4/silero-vad) `LICENSE`, 받는 저장소의 모델 카드도 MIT) |
| Unity TextMesh Pro · Input System · uGUI | UI | Unity Companion License |

글꼴·이모지 그림·Unity 패키지까지 넣은 전체 목록과 확인이 더 필요한 항목은 루트 [`THIRD_PARTY_NOTICES.md`](../THIRD_PARTY_NOTICES.md)에 있습니다. 이 파일과 `LICENSE` 는 릴리스 zip에도 들어갑니다.

---
*Developed by 멜리사J (MelissaJSM) — jsm930602@gmail.com*
