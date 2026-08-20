# GptSoVits 설치 판정 수리 + zip 재패키징 설계

날짜: 2026-08-05
상태: 설계 확정 (사용자 승인)

## 배경 (결함)

`Lib/GptSoVits`의 일부 파일(api_v2.py, README.md, requirements_onnx.txt,
GPT_SoVITS/onnx_infer/loader.py, pipeline.py — 5종)은 git에 추적되고, 나머지
대용량 산출물(GPT_SoVITS/text/, tools/, Emotions/ 등)은 GitHub Release의
GptSoVits.zip에서만 온다. 이 경계가 어긋나 두 결함이 생겼다:

1. **다운로드 오판**: `Core/manager/downloads.py:311`이 "extract_dir이 비어있지
   않으면 이미 설치됨"으로 판정 — 신규 클론(추적 파일 5종만 존재)에서 TTS가
   불완전한데도 다운로드가 시작되지 않는다. `Core/essential_check.py`도
   api_v2.py 존재만 봐서 기동 점검이 같은 오판을 한다.
2. **추적 파일 소실**: 다운로드 해제가 `Lib/GptSoVits`를 통째로 rmtree 후 zip
   내용으로 교체하는데, 현재 배포 zip에 추적 파일 5종이 없어(또는 구버전)
   다운로드하면 requirements_onnx.txt 등이 사라지고 최신 추적 코드가 덮인다.

## 결정 사항

- **zip을 자기완결로**: 새 zip에 추적 파일 5종의 최신본을 포함한다. 해제가
  폴더를 교체해도 내용이 동일해 손실·git 오염이 없다. (추적 파일 수정 시
  zip 재업로드 필요 — 드물어서 허용, 재패키징 스크립트로 반복 가능하게 함)
- **판정을 단일 출처로**: "설치됨" 판정 함수를 `Core/essential_check.py`에
  두고 downloads.py가 재사용한다. `scripts/setup_env.py`는 이미 같은 기준.
- **재패키징·검증까지 이번 작업에서 수행, 업로드는 사용자가 직접** — 검증된
  zip 파일을 만들어 전달하면 사용자가 GitHub Release에 올리고 주소를 알려준다.
  주소가 기존 `GPTSOVITS_URL`과 다르면 `Core/manager/registry.py` 상수를 갱신한다.

## 1. 설치 판정 수리

### 단일 출처 함수 (Core/essential_check.py)

```python
def gptsovits_installed(extract_dir: str) -> bool:
    """api_v2.py는 리포에 추적되므로 zip 산출물(GPT_SoVITS/text/)까지 확인한다."""
    return (os.path.isfile(os.path.join(extract_dir, "api_v2.py"))
            and os.path.isdir(os.path.join(extract_dir, "GPT_SoVITS", "text")))
```

### 소비자 3곳

| 소비자 | 현재 | 변경 |
|---|---|---|
| `Core/essential_check.py` (기동 점검) | api_v2.py 존재만 | 위 함수 사용. 신규 클론 상태(text/ 없음)는 **"missing"** + "리포 기본 파일만 있음 — 필수 파일 탭에서 다운로드" 상세. text/는 있는데 api_v2.py 없는 경우만 "damaged" |
| `Core/manager/downloads.py` | 줄 311: extract_dir 비어있지 않으면 "이미 설치됨" | direct_archive 항목에 `already_installed` 훅 연결(기존 llama.cpp 패턴 재사용): GptSoVits→위 함수, Ffmpeg→ffmpeg.exe 존재. **줄 311 일반 판정 제거** (소비자가 그 두 항목뿐이었음). 해제 rmtree는 유지 (zip 자기완결로 무해화) |
| `scripts/setup_env.py` | 이미 같은 기준 (api_v2.py AND text/) | 변경 없음. 드리프트 가드 테스트만 추가 |

## 2. zip 재패키징·검증·업로드

### 재패키징 스크립트 (scripts/repackage_gptsovits.py)

- 입력: 로컬 `Lib/GptSoVits` (완전한 상태)
- 제외: `__pycache__/`, `*.pyc`, `TEMP/`, `*.part`
- zip 구조: 기존과 동일 — zip 루트 = extract_dir 내용 (api_v2.py 등이 루트에 바로)
- 출력: `--out` 인자 (기본 스크래치 영역 — zip을 리포에 커밋하지 않음)

### 업로드 전 검증 (스크립트가 수행)

1. 현재 릴리즈 zip(`https://github.com/MelissaJSM/ProjectLucia_Finetuning_Server`
   `/releases/download/gptsovits/GptSoVits.zip`)을 임시로 받아 파일 목록 비교 —
   새 zip에서 **빠지는 파일이 있으면 목록 출력 후 중단**. 추가 파일은 정상.
   릴리즈 zip 다운로드 실패(네트워크) 시에도 중단 — 검증 없이 업로드하지 않는다.
2. 새 zip을 임시 폴더에 해제해 `gptsovits_installed()` 통과 확인.

### 업로드 (사용자 직접 수행)

검증 통과한 zip의 경로를 사용자에게 전달한다. 사용자가 GitHub Release에
업로드한 뒤 최종 다운로드 주소를 알려주면:
- 주소가 기존 `GPTSOVITS_URL`(registry.py)과 같으면 코드 변경 없음
- 다르면 `GPTSOVITS_URL` 상수를 새 주소로 갱신하고 커밋

## 테스트

- `gptsovits_installed()` 3케이스: 신규 클론 트리(추적 파일만)→False /
  완전 트리→True / text/만 있고 api_v2.py 없음→False
- essential_check GptSoVits 상태 전이: missing(+상세 문구) / ok / damaged
- downloads: GptSoVits·Ffmpeg 잡에 already_installed 훅이 연결되고 올바른
  판정을 반환하는지
- 드리프트 가드: 같은 가짜 트리에 대해 setup_env(check_essentials)와
  essential_check가 동일 판정
- 재패키징 스크립트: 제외 필터·목록 비교 로직 단위 테스트
- 수동 스모크(업로드 후): `Lib/GptSoVits` 통째 삭제 → 관리 UI에서 실제
  다운로드 → 추적 파일 5종 복원 확인 → TTS 기동

## 검토한 대안

- **강제 재설치 버튼**: 오판을 사용자가 인지해야만 복구 가능 — 근본 해결 아님, 기각.
- **zip 제외 + 해제 시 추적 파일 보존**: 해제 코드 복잡화 + 보존 목록 이중 관리, 기각.
- **git 추적 해제 + zip 일원화**: 신규 클론 직후 setup이 requirements_onnx.txt를
  못 찾아 TTS 의존성 설치가 UI 다운로드 뒤로 밀림, 기각.
