# OpenMascotAI

<p align="center"><img src="docs/brand/hero.png" alt="OpenMascotAI" width="960"></p>

바탕화면 위에 Live2D / VRM 캐릭터가 상주하며 사용자와 실시간으로 대화하는 **Windows 데스크톱 컴패니언**(클라이언트)과,
모든 AI 추론(LLM · STT · TTS · 감정 분석 · 화면 관찰 · 웹 검색 RAG)을 로컬 GPU에서 처리하는 **백엔드 서버**의 모노레포입니다.

| 구성 | 경로 | 기술 | 문서 |
|---|---|---|---|
| 클라이언트 | [`OpenMascotAI_Client/`](OpenMascotAI_Client/) | Unity 6 (IL2CPP, Win64), Live2D Cubism, UniVRM | [README](OpenMascotAI_Client/README.md) · [작업 규칙](OpenMascotAI_Client/CLAUDE.md) |
| 서버 | [`OpenMascotAI_Server/`](OpenMascotAI_Server/) | Python / FastAPI, llama.cpp(Vulkan), pywebview 관리 UI | [README](OpenMascotAI_Server/README.md) · [작업 규칙](OpenMascotAI_Server/CLAUDE.md) |
| 릴리스 패키징 | [`scripts/package-release.ps1`](scripts/package-release.ps1) | PowerShell | 스크립트 머리 주석 |

클라이언트와 서버는 **같은 버전 문자열**(`ProjectSettings.asset`의 `bundleVersion` = `Core/__version__.py`)을 쓰며,
`package-release.ps1`이 빌드 zip·sha256을 만들 때 일치 여부를 검사합니다.

## 빠른 시작
1. 서버: `OpenMascotAI_Server/README.md`의 설치 절차(venv · llama.cpp 프리빌드 · 모델)대로 준비한 뒤 `python openmascotai.py` 실행.
2. 클라이언트: `OpenMascotAI_Client/`를 Unity 6000.3.x로 열거나 GitHub Release의 포터블 빌드를 실행. 인트로 화면에서 서버 주소를 지정합니다.

## 설계·작업 기록
- 브랜드 에셋(아이콘·히어로 SVG 원본과 생성기): `docs/brand/` · 설계: `docs/superpowers/specs/2026-09-04-brand-icons-design.md`
- 클라이언트: `OpenMascotAI_Client/docs/superpowers/{specs,plans}/`
- 서버: `OpenMascotAI_Server/docs/superpowers/{specs,plans}/`

## 라이선스
각 하위 프로젝트의 `LICENSE`를 따릅니다. 서드파티 라이선스 목록은 각 README의 해당 절을 참고하세요.
