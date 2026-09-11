# 웹 UI GPU 선택 슬롯 — 개수 유연화 설계 (2026-09-11)

## 1. 배경

서버 웹 UI의 GPU **선택** 위젯 세 곳은 옛 PySide `.ui` 위젯 5세트를 그대로 이식해 슬롯 5칸이 고정돼 있다.

| 모듈 | 위젯 | 접두어 |
|---|---|---|
| `Ui/web/js/tabs/llm/gpu.js` | 체크박스 + 비율 + 예상 VRAM 줄 | `llm-gpu-*` |
| `Ui/web/js/tabs/ttsfilter/aux_gpu.js` | 라디오 2그룹(TTS·필터) | `tf-tts-*`, `tf-filter-*` |
| `Ui/web/js/tabs/asr.js` | 라디오 1그룹 | `asr-gpu-*` |

문제:
- GPU가 1장이면 "No GPU" 회색 행 4개가 남는다.
- GPU가 6장 이상이면 6번째부터 화면에 없고 선택도 못 한다(`collectGpuSettings`는 enabled=false로 기록만).

서버 파이썬(`gpu_info`·`gpu_report`·`validate_gpu_config`)과 모니터링 탭 "GPU 사용량" 카드, 클라이언트(Unity) 서버 그래픽카드 카드는 이미 개수 제한이 없다. 이번 범위는 위 세 JS 모듈만이다.

## 2. 목표

- 행 수 = 실제 GPU 수. 1장이면 1행, 8장이면 8행.
- GPU가 0개거나 감지 실패면 회색 아이콘 1행에 "No GPU" / "GPU 감지 실패"(사유는 title)만 남긴다.
- 목록 구성이 바뀌면(기동 직후 Vulkan 지연 감지, 장치 추가·제거) 행을 다시 만들되 사용자의 선택은 **gpu_id 기준으로 보존**한다.
- 저장 포맷(`GPU_INDEX`/`GPU_SPLIT`/`GPU_DEVICES`, `TTS_GPU_INDEX`/`FILTER_GPU_INDEX`/`ASR_GPU_INDEX`)과 서버 검증 규칙은 바꾸지 않는다. 파이썬 수정 없음.

## 3. 설계

### 3-1. 공통 규칙 (세 모듈 동일)

- `GPU_SLOTS` 상수 삭제. 모든 루프는 `gpuList`(현재 목록, 슬롯 순번 = 배열 순번)를 돈다.
- 행 컨테이너를 둔다: `#llm-gpu-slots`(기존), `#tf-{prefix}-slots`(신규), `#asr-gpu-slots`(신규). init 때는 빈 컨테이너만 만들고, `renderXxx()`가 `gpuList`로 행 HTML을 채운다.
- 목록 서명 `gpu_id:gpu_name:gpu_total|…`(모니터링 탭과 동일)을 모듈 상태로 들고, `onGpuTick`에서 서명이 바뀐 틱에만 행을 다시 만든다. 평소 틱은 `*-pct-{i}` 사용량 문구만 갱신한다.
- 재구성 순서: (1) 현재 DOM에서 선택 상태를 gpu_id 키로 스냅샷 → (2) 행 HTML 재생성 → (3) 스냅샷을 gpu_id로 되살림 → (4) 스냅샷에 없는 새 GPU는 기본값(LLM: 체크 ON·비율 100, 라디오: 미선택) → (5) 라디오 그룹은 선택이 하나도 없으면 첫 행 기본 선택.
- 조회 실패 틱(`payload.error`)은 지금처럼 상태·서명을 건드리지 않고 슬롯 0 라벨에 사유만 표시한다(`applyGpuErrorLabel`). 성공 틱이 오면 라벨을 원복한다.
- 빈 목록(0개)일 때 행 HTML은 자리표시 1행: 회색 아이콘, 라벨 "No GPU"(오류가 있으면 "GPU 감지 실패" + title), 입력 위젯은 disabled. id는 순번 0을 쓰므로 `applyGpuErrorLabel`이 그대로 동작한다.
- 기존 `everHadGpu` 스티키 가드는 삭제한다. "한 번 구성하면 다시 안 만든다"는 목적(선택 리셋 방지)은 gpu_id 보존으로 달성되고, 서명이 같으면 어차피 재구성하지 않는다.

### 3-2. llm/gpu.js

- `gpuSlotsHtml()` → 컨테이너 안을 `gpuList` 길이만큼 채우는 `renderGpuSlots()`로 통합. llm.js는 `<div id="llm-gpu-slots"></div>`만 두고 `gpu.renderGpuSlots()`를 그대로 부른다(호출부 변경 없음).
- 체크박스 change 리스너는 행을 새로 만들 때마다 다시 단다(`dataset.wired` 불필요).
- `checkedGpus`·`checkedGpuCount`·`renderEstimate`·`applyGpuConfig`·`collectGpuSettings`의 `slot < GPU_SLOTS` 가드 제거. `collectGpuSettings`의 "6번째 이후는 enabled=false" 분기와 주석도 제거(모든 GPU에 위젯이 있다).
- `applyGpuConfig`는 저장 구성이 유효할 때 각 행을 gpu_id로 찾아 체크·비율을 반영한다(길이 비교는 `gpuConfigValid`가 이미 한다).
- `onListChanged` 콜백(예상 VRAM 재조회)은 기존처럼 서명 변경 시 부른다. 재구성과 같은 조건이므로 한 함수에서 처리한다.

### 3-3. ttsfilter/aux_gpu.js

- `auxSlotsHtml(prefix)`는 빈 컨테이너 `<div id="tf-{prefix}-slots"></div>`만 반환. `renderAuxSlots(prefix)`가 채운다. ttsfilter.js 호출부는 그대로다.
- `onGpuTick`은 서명 변경 시 두 그룹 모두 재구성(각각 선택 보존).
- `collectAuxGpu`·`applyAuxGpu`의 `slot < GPU_SLOTS` 가드 제거.

### 3-4. asr.js

- aux_gpu.js와 같은 변경을 접두어 `asr-`·단일 그룹으로 적용한다(복제 관례 유지).

## 4. 테스트

- `tests/test_web_ui_static.py`에 정적 게이트 추가:
  - 세 모듈 어디에도 `GPU_SLOTS` 문자열이 없다.
  - 세 모듈이 `gpuList`를 순회해 행을 만든다(`gpuList.map(` 또는 `gpuList.forEach(` 존재), 컨테이너 id(`llm-gpu-slots`, `tf-${prefix}-slots`, `asr-gpu-slots`) 존재, 서명 함수 존재.
  - 빈 목록 자리표시 문구 "No GPU"·"GPU 감지 실패" 유지.
  - 행 HTML에 GPU 이름을 넣을 때 템플릿 리터럴 삽입이 아니라 textContent를 쓴다(드라이버 문자열 HTML 주입 차단 — 모니터링 탭과 같은 규칙).
- 브라우저 실측: 현재 기기(GPU 1장)에서 세 탭이 1행만 보이고 선택·저장·복원이 되는지, 그리고 개발자 콘솔에서 ws `gpu` 이벤트를 7장짜리 가짜 목록으로 흘려 7행 생성·선택 보존을 확인한다.

## 5. 범위 밖

- 모니터링 탭·클라이언트 GPU 카드(이미 동적).
- 세 모듈 공용화(asr.js에 명시된 복제 관례를 유지).
- 서버 저장 포맷·검증 규칙 변경.
