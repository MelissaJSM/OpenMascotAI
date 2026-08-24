# 자비스 자기 제어 확장 · LoRA 재학습 실행 계획 (2026-08-24)

> 플랜 ①~③(자비스 모드 본체)은 구현 완료 상태(`feature/jarvis-mode`). 이 문서는 그 위에서
> 2026-08-23~24 검토로 결정된 **자기 제어(self) 범위 확정 · 앱 종료/재시작 추가 · 도구 호출 LoRA 재학습**을
> 실행 순서로 정리한 것이다. 결정 배경은 스펙 `2026-08-22-jarvis-mode-design.md` 부록 A(모델 실측) 참고.

---

## 1. 확정된 결정

### 1.1 클라이언트 자기 제어(`self` 카테고리) — 유지한다
- 이유: 음성 우선 UX에서 가장 캐릭터다운 동작이고(설정·로그·숨기기), 전부 로컬·가역이라 15개 카테고리 중 위험이 가장 낮다.
  이미 구현·테스트·데이터셋 반영이 끝나 있고, 사용자가 자비스 탭에서 카테고리째 끌 수 있다(= 기본값 결정일 뿐 잠금이 아니다).
- 단, **자기 안전장치는 절대 모델이 못 건드린다**: 자비스 모드 on/off, 카테고리 허용 토글, 확인 등급 토글, 잠금(lock) 해제.
- 이 카테고리에 무언가 추가할 때의 규칙: **"실행한 뒤에도 사용자가 되돌릴 수단이 남는가?"** 를 먼저 확인한다.
  (`hide`에서 두 번 걸렸다 — 숨은 창 뒤의 확인 패널, 잠금 중 복구 불가. 둘 다 수정 완료.)

### 1.2 민감한 두 액션에 확인 게이트 — `mascot_mode` 그룹 신설
| 액션 | 이유 |
|---|---|
| `set_character` | 대화 도중 페르소나·음성이 통째로 바뀐다. 오인식 한 번이면 캐릭터가 갈아치워진다 |
| `toggle_think` | 모델이 자기 생성 방식을 스스로 바꾸는 자율 루프. 실측상 think ON은 오호출이 늘고 대화 지연 6.1s→19.9s(중앙값) |
- `confirm_master`를 따른다(되돌릴 수 있는 동작이므로 `app_exit`처럼 독립시키지 않는다).
- 나머지(`open_settings`/`open_tab`/`open_log`/`hide`/`show`/`mascot_status`)는 무확인 유지.
  `toggle_observe`는 마이크가 아니라 화면 관찰(DesktopObserver)을 켜고 끄므로 음성으로 되돌릴 수 있어 무확인 유지.

### 1.3 마스코트 앱 종료·재시작 — `mascot` 액션에 추가, `app_exit` 그룹
- 새 도구를 만들지 않고 `mascot` enum에 `quit`·`restart`를 넣는다(`restart_app`은 이미 *다른 앱* 재시작 도구라 충돌).
- `app_exit`는 **`confirm_master`와 무관하게 항상 물어본다**(`powershell`과 같은 취급). 어시스턴트로 되돌릴 수 없는 유일한 동작이기 때문.
- 실행 뒤 결과를 보고할 수 없으므로 **도구 결과를 먼저 반환 → 작별 발화·TTS가 끝나 유휴가 되면 실제 종료**(상한 30초).
- 확인 문구에 복구 방법을 적는다: "다시 부르려면 바탕화면에서 직접 실행해야 해요."

### 1.4 윈도우 전원(`power`) — 이미 있음, 변경 없음
`lock`(무확인) / `sleep`·`hibernate`·`shutdown`·`restart`·`sign_out`(확인, `power` 그룹) + `cancel_shutdown`.
`mascot quit/restart`(앱만)와 혼동될 수 있으므로 **데이터셋에 대조 샘플**을 넣는다.

### 1.5 LoRA 전략
- **단기**: 자비스 턴만 요청 단위로 LoRA를 끈다(`lora:[{id, scale:0}]`). 클라 토글 `use_lora` 기본 꺼짐.
  실측: LoRA 8.0 = 도구 호출 0/20(+허위 보고), 요청별 해제 = 20/20(순정과 동일). 하이브리드(최종 답변만 LoRA) 기각.
- **장기**: 툴콜 샘플을 섞어 LoRA 재학습 → 검증 후 `use_lora`를 켠다.

### 1.6 RAG 웹검색
당장 유지. `web_search`/`read_webpage`를 **서버 실행 도구**로 추가한 뒤(후속), 재학습 LoRA로 정밀도·지연을 RAG와 비교해
이기면 RAG 자동 경로를 제거한다. 데이터셋에는 이미 두 도구가 포함돼 있다.

---

## 2. 작업 항목

### A. 서버 (완료)
- [x] `mascot` enum + `quit`/`restart`, `app_exit` 그룹(마스터 독립), 테스트 8건, README — `ecc667e`
- [x] `mascot_mode` 그룹 + `set_character`/`toggle_think` 동적 위험 + 테스트 — `f864a34` (pytest 1119 passed)

### B. 클라이언트 (완료)
- [x] `app_exit`: 위험 그룹·설정(`confirmAppExit`, 기본 켜짐)·payload·자비스 탭 행·확인 문구·지연 종료(트레이와 같은 경로 재사용) — `9708749`
- [x] `mascot_mode`: 위험 그룹·설정(`confirmMascotMode`)·payload·탭 행·확인 문구 — `f52c6e2`
- [x] EditMode 1263/1262(기존 ONNX 1건만 실패), 배치 컴파일 0 에러

### C. 데이터셋 (완료 — 2026-08-24 푸시: 루시아 `c060f58`, 히요리 `a5d48b1`)
- [x] 기존 행의 `mascot` 스키마를 새 enum(11개)으로 갱신 — 페르소나별 853행
- [x] 신규 96행/페르소나: `quit`/`restart` 40 + 거부 6 + 하드 네거티브 30
- [x] 대조 샘플 20행/페르소나(PC 11 + 앱 6 + 애매 3)
- [x] 심판 신규 96행 표시 0건 → 검증 통과 → 푸시 완료(총 4,571 train / 243 eval)

### C-2. 파일 내용 검색 `search_in_files` (2026-08-24 추가 결정)
- 이름이 아니라 **내용**을 기억하는 요청("계약 들어간 파일 찾아줘")을 위한 grep 도구. 읽기 전용이라 확인 없음.
- [x] 서버 카탈로그 + `find_files` 설명을 '이름 기준'으로 명확화 + 테스트 — `5aa89a9` (도구 86개, 토큰 가드 7500→7700)
- [x] 클라 구현: 스트리밍 grep, 5MB 초과·바이너리 건너뛰기, 8초/2만 파일 상한을 **문구로 정직하게 보고**, 권한 오류는 건너뛰기 — `df76787`
- [x] 데이터셋 45행/페르소나(내용 검색 22 + 이름↔내용 대조 15 + 다단계 5 + 애매 3) + `find_files` 스키마 갱신
      + 전체 카탈로그 행 443개에 새 도구 삽입 → 푸시 완료(루시아 `4ae0907`·히요리 `1bc247d`, 4,612 train / 247 eval, 88 tools)

### D. 재학습 (사용자)
- [ ] 노트북 실행: 루시아 `Gemma4_Lucia_jarvis_unsloth_gguf` / `_local` / `Qwen38_Lucia_jarvis_unsloth_gguf`,
      히요리 `Gemma4_Hiyori_unsloth_gguf` / `_local` / `Qwen38_Hiyori_unsloth_gguf`
      (tools config 자동 로드, `transformers==5.14.1` 고정, Gemma4 thought 스캐폴드 정합성 반영)
- [ ] 새 LoRA를 서버에 얹고 자비스 탭 **"도구 턴에 페르소나 LoRA 사용" ON**
- [ ] 하네스로 50발화 재측정 + `web_search` vs RAG 비교 → 스펙 부록 A에 추가

### E. 마무리
- [ ] `web_search`/`read_webpage` 서버 실행 도구 구현(기존 RAG 모듈 재사용)
- [ ] PlayMode 체크리스트 31항목 실측(`2026-08-23-jarvis-mode-playmode-checklist.md`) → 버그 수정
- [ ] `feature/jarvis-mode` → main 병합

### 보류(후속)
잠금 비밀번호 요구 옵션 · OCR · 클립보드 기록 · 블루투스/야간모드 직접 토글 · `mascot move_to` ·
캡처 취소 시 서버 임시 이미지 정리.

---

## 3. 순서
1. 서버 `mascot_mode` → 2. 클라 `app_exit`+`mascot_mode` → 3. 데이터셋 추가분 → 4. push 승인 → 5. 재학습(사용자) →
6. 재측정 → 7. `web_search` 서버 도구 → 8. PlayMode 실측 → 9. main 병합.
(2와 3은 서로 독립이라 병행한다.)
