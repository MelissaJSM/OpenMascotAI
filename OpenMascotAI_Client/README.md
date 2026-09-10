# OpenMascotAI (Client)

<p align="center"><img src="../docs/brand/hero.png" alt="OpenMascotAI" width="960"></p>

**OpenMascotAI**는 바탕화면 위에 Live2D / VRM 캐릭터가 상주하며 사용자와 실시간으로 대화하는 **Windows 데스크톱 컴패니언**입니다.
Unity 6 기반 클라이언트로, 모든 AI 추론(LLM · 음성인식 · 음성합성 · 감정 분석 · 화면 관찰 · 웹 검색)은 함께 배포되는
[OpenMascotAI Server](../OpenMascotAI_Server/README.md)가 로컬 GPU에서 처리하고, 클라이언트는 캐릭터 표현과 입출력(텍스트·마이크·화면·알림)을 담당합니다.

---

## 📖 목차
1. [소개](#-소개)
2. [주요 기능](#-주요-기능)
3. [기술 스택](#-기술-스택)
4. [설치 및 실행](#-설치-및-실행)
5. [사용법](#-사용법)
6. [프로젝트 구조](#-프로젝트-구조)
7. [외부 라이브러리 / 라이선스](#-외부-라이브러리--라이선스)

---

## 📝 소개

작업표시줄에는 나타나지 않고 **시스템 트레이**에 상주하며, 캐릭터와 UI가 없는 영역의 클릭은 바탕화면으로 그대로 통과하는 투명 창 앱입니다.
캐릭터 곁의 입력창 또는 마이크로 말을 걸면 서버가 답변을 생성하고, 감정에 맞는 표정·모션·음성으로 반응합니다.
사용자의 화면·알림을 관찰해 먼저 말을 거는 능동적 상호작용(리얼톡)도 지원합니다.

---

## ✨ 주요 기능

### 1. 캐릭터 (Live2D · VRM)
- **Live2D Cubism** 모델(`*.model3.json`)과 **VRM 1.0** 모델(`*.vrm`, VRMA 모션)을 모두 런타임에 가져와 교체할 수 있습니다 (캐릭터 팩).
- 감정에 따른 표정·모션, 터치 반응, 립싱크, 시선 추적, 깜빡임·호흡(VRM).
- 드래그 이동, Ctrl+휠 크기 조절, 캐릭터별 감정 이미지(말풍선·로그 프로필) 설정.

### 2. 음성 대화
- 마이크 입력을 **Silero VAD(ONNX, 로컬)**로 발화 구간만 잘라 서버 `/asr`(Qwen3-ASR)로 보내 전사합니다. 화자 인증·로컬 전사 모델은 제거되었습니다 — 서버 ASR로 일원화.
- 서버의 GPT-SoVITS 음성을 받아 재생하며, 재생 중 립싱크가 동작합니다.

### 3. 관찰 · 알림 (리얼톡)
- 화면 캡처(전체/영역, 전역 핫키) 및 주기적 데스크톱 관찰 이미지를 서버로 보내 상황에 맞는 말을 먼저 걸게 합니다.
- Windows 토스트 알림·카카오톡 팝업을 프로세스 내부 워처로 감시해 대화에 반영합니다 (설정에서 끄기/윈도우만/윈도우+카톡).

### 4. 설정 · 운영
- 설정 창 탭: Live2D · 그래픽 · 서버 · 음성 · 기타 · 잠금 · 비밀번호 · 가이드 · About me · 초기화 · 업데이트 · 디버그.
- 잠금 화면(비밀번호), 로그 창(대화 기록·삭제), 내장 가이드 뷰어.
- **자동 업데이트**: 시작 시 GitHub Release(`MelissaJSM/OpenMascotAI`)를 확인해 새 버전을 내려받아 적용·재기동합니다. 설정의 '업데이트' 탭에서 수동 확인도 가능합니다.
- 대화 로그·설정은 서버의 SQLite에 저장되며 클라이언트는 WebSocket RPC로 조회합니다 (클라이언트 측 DB 없음).

---

## 🛠 기술 스택

| 분류 | 기술 | 비고 |
| :--- | :--- | :--- |
| **Engine** | **Unity 6** (6000.3.x, C#, IL2CPP) | Windows x64 |
| **캐릭터** | **Live2D Cubism SDK for Unity** 5-r.4.2 (BiRP 유지선) | Live2D 모델 렌더링·모션·립싱크 |
| | **UniVRM** 0.131 (VRM 1.0 / VRMA) | VRM 모델·애니메이션 |
| **AI (로컬)** | **ONNX Runtime Unity** (asus4) + **Silero VAD** | 발화 구간 검출만 로컬 — 나머지 추론은 서버 |
| **통신** | WebSocket(`/ws`) + HTTP(`/health`, `/asr`, `/upload/image`, `/audio/*`) | UnityWebRequest / System.Net |
| **직렬화** | `JsonUtility`(Unity 내장) | 설정·프로토콜 |
| **Windows 연동** | Win32 (트레이, 전역 핫키, GDI 캡처, 토스트/카톡 워처, 투명 창) | `LuciaToastListener` 네이티브 플러그인 |
| **UI** | uGUI + TextMesh Pro, Input System | 트레이 상주 / 와이드 창 / 도킹 |

---

## 📦 설치 및 실행

### 사용자 (릴리스 빌드)
1. [GitHub Releases](https://github.com/MelissaJSM/OpenMascotAI/releases)에서 최신 클라이언트 zip(win64)을 내려받아 압축을 풉니다.
2. 같은 릴리스의 **서버**를 먼저 설치·실행합니다 (서버 README 참고).
3. `OpenMascotAI.exe`를 실행합니다. 인트로에서 업데이트 확인 → 서버 `/health` 확인 → VAD 모델(없으면 자동 다운로드) 순으로 준비한 뒤 메인 화면으로 진입합니다.

### 개발자 (Unity 프로젝트)
1. 저장소를 클론하고 Unity Hub에서 `OpenMascotAI_Client`를 **Unity 6000.3.5f2**로 엽니다.
   ```bash
   git clone https://github.com/MelissaJSM/OpenMascotAI.git
   ```
2. 패키지(UniVRM, ONNX Runtime Unity 등)는 `Packages/manifest.json`의 scoped registry/git URL로 자동 복원됩니다.
3. `Assets/Scenes/MainScene.unity`(메인) · 인트로 씬으로 구성되며, 설정창 탭 등은 `Assets/Scripts/OpenMascotAI/Editor/*Baker.cs`로 베이크되어 있습니다.
4. EditMode 테스트: `Assets/Tests/EditMode` (Test Runner). 릴리스 패키징: `../scripts/package-release.ps1`.

---

## 🎮 사용법

- **대화**: 캐릭터 곁 입력창에 입력하거나, 트레이 메뉴에서 '마이크'를 켜고 말을 겁니다.
- **트레이 메뉴(우클릭)**: 설정 / 로그 / 마이크 / 리얼톡 / 생각 모드 / 상태등 위치 / 잠금 / 가이드 / About me / 비밀번호 관리 / 설정 초기화 / 업데이트 / 재시작 / 종료.
- **서버 연결**: 설정 > 서버에서 주소·포트를 지정합니다. 화면 하단 상태등이 연결 상태를 표시합니다.
- **캐릭터 교체**: 설정 > Live2D > 캐릭터에서 Live2D(`*.model3.json`) 또는 VRM(`*.vrm`)을 가져와 드롭다운으로 교체, '매핑 편집'에서 표정·모션·터치 파츠를 조정합니다.
- **로그 창**: 행 우클릭으로 삭제 / 위치 초기화. 자세한 조작법은 앱 내 **가이드**를 참고하세요.

---

## 🗂 프로젝트 구조

```
Assets/Scripts/OpenMascotAI/
 ├─ Audio, AudioBridge   Audio=Silero VAD 파이프라인·마이크 링 블록 산술(순수 C#, asmdef) · AudioBridge=마이크 캡처/메인스레드 디스패처(MonoBehaviour)
 ├─ Capture              화면 캡처 · 전역 핫키 · 캡처 갤러리 · 저해상 샘플러(Sampling/, asmdef)
 ├─ Characters           캐릭터 팩 로더(Live2D/VRM) · 자동 매핑 · 감정 이미지
 ├─ Diagnostics          디버그 로그 링 버퍼(디버그 탭)
 ├─ GUI, Layout          GUI=런타임 UI 배선·컨트롤러(MonoBehaviour, 열거형/상수 포함) · Layout=설정창/로그창/가이드/트레이 메뉴 순수 모델(asmdef)
 ├─ Intro                인트로 흐름 · 업데이트 확인/적용
 ├─ Jarvis, JarvisHost   Jarvis=자비스 모드 도구 85종·디스패처·위험 판정·Win32/COM 인터롭(Tools/, Tools/Native/, asmdef) · JarvisHost=Unity 글루(IJarvisHost 구현·확인 패널)
 ├─ Live2D               Cubism 제어(표정·모션·립싱크)
 ├─ Notifications, Windows  토스트/카톡 워처 · 트레이 · 투명 창 · Win32 유틸
 ├─ Server               서버 클라이언트(WS/HTTP) · 프로토콜 DTO/파서(Protocol/, asmdef) · 설정 컨트롤러 · 모델 다운로더
 ├─ Settings             설정 서비스 · 그래픽 프리셋 · 마이그레이션(asmdef)
 └─ Editor               씬 베이커(설정 탭·스킨·캐릭터 UI 등)
CharacterPacks/          기본 캐릭터 팩(Lucia, RadDoll, DefaultVrma)
Assets/StreamingAssets/  silero_vad.onnx 등 런타임 자산
```

---

## 📜 외부 라이브러리 / 라이선스

이 프로젝트는 **MIT 라이선스**를 따릅니다. 함께 쓰이는 외부 구성요소는 각자의 라이선스를 따릅니다.

| 구성요소 | 용도 | 라이선스 |
| :--- | :--- | :--- |
| [Live2D Cubism SDK for Unity](https://www.live2d.com/en/sdk/download/unity) | Live2D 캐릭터 | Live2D Proprietary / Open Software License |
| [UniVRM](https://github.com/vrm-c/UniVRM) | VRM 1.0 · VRMA | MIT |
| [ONNX Runtime Unity (asus4)](https://github.com/asus4/onnxruntime-unity) | VAD 추론 | MIT |
| [Silero VAD](https://github.com/snakers4/silero-vad) | 발화 구간 검출 모델 | MIT |
| Unity TextMesh Pro · Input System · uGUI | UI | Unity Companion License |

서버 측 모델·라이브러리(Gemma 4, Qwen3-ASR, GPT-SoVITS, KoELECTRA, llama.cpp 등)는 서버 관리 UI의 **About Me** 탭과 서버 README를 참고하세요.

---
*Developed by 멜리사J (MelissaJSM) — jsm930602@gmail.com*
