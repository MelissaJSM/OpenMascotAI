# 크로스플랫폼 환경 세팅 스크립트 설계

날짜: 2026-08-05
상태: 설계 확정 (사용자 승인)

## 목적

윈도우 10/11과 우분투 데스크톱에서 ProjectLucia 서버를 돌리기 위한
라이브러리·환경 세팅을 스크립트 한 번 실행으로 끝낼 수 있게 한다.

- 형태: 자동 설치 스크립트 (README도 스크립트 중심으로 갱신)
- 시스템 의존성(MySQL, Vulkan 드라이버, apt 패키지)은 **점검+안내만** — 설치하지 않는다
- Python은 **3.11~3.13 허용, 3.13 권장** (설치된 버전 중 범위 내 최신을 자동 선택)
- 재실행 안전(멱등): 문제 해결 후 다시 돌리는 사용 패턴을 전제

## 구성 요소

### 새로 만드는 파일

```
setup.bat                  # 윈도우 런처 (더블클릭 가능)
setup.sh                   # 우분투 런처 (bash setup.sh)
scripts/setup_env.py       # 공통 본체 — 표준 라이브러리만 사용 (pip 설치 전에도 동작)
tests/test_setup_env.py    # 본체 로직 테스트
```

### 복원·수정하는 파일

- `Lib/GptSoVits/requirements_onnx.txt` — git에서 복원하면서 한국어 mecab
  백엔드를 플랫폼 마커로 분기:
  - `eunjeon ; sys_platform == "win32"` (윈도우 전용 mecab 백엔드)
  - `python-mecab-ko ; sys_platform == "linux"` (mecab 바이너리·사전 동봉 휠 — apt 불필요)
- `Lib/GptSoVits/README.md` — git에서 그대로 복원
- `README.md` — 설치 방법 섹션을 "스크립트 실행" 중심으로 갱신

## 실행 흐름

### 1. 런처 (setup.bat / setup.sh)

역할은 세 가지뿐. 복잡한 로직 금지.

1. Python 3.11~3.13 탐색 — 3.13 우선
   - 윈도우: `py -3.13` → `py -3.12` → `py -3.11` → `python`
   - 우분투: `python3.13` → `python3.12` → `python3.11` → `python3`
   - 범위 내 버전이 없으면 한국어 안내 후 종료
2. `venv/`가 없으면 생성 (우분투에서 `python3-venv` 미설치로 실패하면
   `sudo apt install python3.x-venv` 안내 후 종료)
3. venv의 python으로 `scripts/setup_env.py` 실행 (런처의 종료 코드는 본체를 따름)

### 2. 본체 (scripts/setup_env.py)

표준 라이브러리만 사용한다 (pip 패키지 설치 전에 실행되므로).

1. Python 버전 재확인 (3.11~3.13 밖이면 오류 종료)
2. pip 업그레이드
3. `requirements.txt` 설치
4. `Lib/GptSoVits/requirements_onnx.txt` 설치
5. NLTK 데이터 프리페치 (averaged_perceptron_tagger, cmudict — 영어 g2p용;
   첫 TTS 기동 시 네트워크 다운로드로 멈칫하는 것 방지. 실패해도 경고만)
6. 시스템 의존성 점검 (아래 표)
7. ✅/⚠️ 요약표 출력 — 빠진 항목과 설치 명령을 한눈에

## 시스템 점검 항목 (감지+안내만)

| 항목 | 감지 방법 | 미비 시 안내 | 등급 |
|---|---|---|---|
| MySQL 서버 | 3306 포트 소켓 연결 시도 (인증 없음) | 윈도우: 공식 인스톨러 링크 / 우분투: `sudo apt install mysql-server` | 필수 |
| Vulkan 로더 | 윈도우: `vulkan-1.dll` 존재 / 우분투: `ldconfig -p`에 `libvulkan.so.1` | GPU 드라이버 설치 안내, 우분투는 `sudo apt install libvulkan1` | 필수 |
| ffmpeg (우분투만) | `shutil.which("ffmpeg")` | `sudo apt install ffmpeg` | 필수 |
| pywebview 네이티브 창 (우분투만) | `dpkg -s python3-gi gir1.2-webkit2-4.1` | `sudo apt install python3-gi gir1.2-webkit2-4.1` — 미설치여도 브라우저 폴백 | 선택 |
| llama.cpp·GptSoVits·ffmpeg(윈도우)·감정/검색 모델 | `Core/essential_check.py` 로직 재사용(가능하면), 아니면 키 파일 존재 확인 | "관리 UI의 필수 파일 탭에서 일괄 다운로드" 안내 | 안내 |

윈도우의 ffmpeg·llama.cpp·GptSoVits 코어파일은 관리 UI(필수 파일 탭)
다운로드 담당이므로 setup 스크립트는 안내만 한다.

## 에러 처리

- **pip 설치 실패**: 어느 requirements 파일의 어느 단계에서 실패했는지 +
  pip 오류 마지막 부분을 출력하고 종료 코드 1. 재실행하면 이어서 진행.
- **시스템 점검 미비**: 경고와 설치 명령만 출력, 종료 코드 0
  (점검+안내 방침이므로 스크립트 자체는 성공으로 취급).
- **런처 단계 실패** (Python 없음, venv 생성 실패): 해당 지점에서 한국어 안내 후 종료.

## 테스트

- `setup_env.py`는 점검 함수를 잘게 분리(버전 판정, 포트 점검, 파일 존재 점검,
  요약 생성)하고 `tests/test_setup_env.py`에서 모킹으로 검증한다.
- `requirements_onnx.txt`의 `sys_platform` 마커 분기 정합성도 테스트로 확인한다.
- 런처(bat/sh)는 자동 테스트 대상에서 제외 — 구현 완료 후 수동 스모크 항목:
  - 윈도우: `setup.bat` 실행 → 요약표 확인
  - 우분투: `bash setup.sh` 실행 → 요약표 확인 → `python lucia_manager.py` 기동

## 검토한 대안

- **OS별 네이티브 스크립트 2벌**: 파일 수는 적지만 점검 로직을 배치/배시로
  이중 유지해야 하고 자동 테스트 불가 → 기각.
- **관리 UI 통합**: 관리 UI 자체가 pip 의존성 설치를 전제하므로 부트스트랩
  문제 미해결 → 기각.
- **TTS 의존성의 requirements.txt 통합**: GptSoVits.zip 재패키징 시 목록이
  따로 안 따라가는 문제 → 기각, 파일 복원+플랫폼 분기로 결정.
