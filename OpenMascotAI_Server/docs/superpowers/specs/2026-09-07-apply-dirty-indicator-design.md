# 설정 적용 버튼: 미적용 변경 표시·재시작 확인창 설계

작성일: 2026-09-07
대상: `OpenMascotAI_Server/Ui/web` (관리 패널 웹 UI). 서버 코드 변경 없음.

## 1. 배경·문제

관리 패널의 설정은 각 탭의 폼을 고친 뒤 사이드바의 **설정 적용** 버튼을 눌러야
저장된다(`PUT /api/config`, `Ui/web/js/main.js`). 메인 서버가 살아 있으면
관리 서버가 자식 프로세스(main/llm/tts/asr)를 전부 재시작해 반영한다
(`Core/manager/routes/config.py` `put_config`).

문제는 이 두 사실을 UI가 전혀 알려주지 않는다는 점이다.

- 값을 바꿔 놓고 적용을 안 누른 채 "왜 안 바뀌지?" 하게 된다. 폼과 저장값이
  다르다는 표시가 어디에도 없다.
- 실행 중에 적용을 누르면 예고 없이 전 프로세스가 재시작되고 마스코트 클라이언트
  연결이 끊긴다. 확인창도 없고, 응답의 `restarted: true`는 버려진다.
- 버튼에 연타 방지가 없어 재시작이 여러 번 큐잉될 수 있다.

## 2. 결정

- **탭이나 버튼을 잠그지 않는다.** 서버 실행 중에도 모든 탭·설정 적용 버튼은 그대로
  쓸 수 있다. 기억 탭처럼 재시작 없이 반영되는 작업과 라이브러리 다운로드·DB
  백업·업데이트 확인은 실행 중에 하는 것이 자연스럽다.
- **미적용 변경을 버튼에 표시한다.** 폼 상태가 마지막 저장 시점과 다르면 설정 적용
  버튼이 강조되고 라벨이 바뀐다. 어느 탭에 있든 사이드바 버튼은 항상 보이므로 탭별
  표시는 두지 않는다.
- **실행 중 적용은 확인창을 거친다.** 재시작과 대화 끊김을 명시하고 취소할 수 있게
  한다. 정지 상태에서는 확인창 없이 바로 저장한다.
- **재시작 중·요청 중에는 버튼을 비활성화한다.** 연타 큐잉을 막는다.
- **저장 결과를 System 로그에 남긴다.** 재시작이 걸렸는지, 다음 시작 때 반영되는지.

검토 후 버린 안:

- 실행 중 설정 적용 버튼 잠금: 사용자가 중지→적용→시작을 직접 하게 될 뿐이고
  결과는 자동 재시작과 같다. "왜 안 눌리지"라는 혼란만 더한다.
- 실행 중 모니터링·About 외 전 탭 잠금: 재시작 없이 되는 작업까지 막아 서버를 켜 둔
  대부분의 시간 동안 패널이 쓸모없어진다.
- 값 변경 즉시 자동 적용: 실행 중엔 값 하나마다 전체 재시작이 걸린다.
- 미적용 변경이 없을 때 버튼 비활성화: 감지에 구멍이 있으면 적용 자체가 막힌다.
  강조만 끄고 버튼은 항상 눌리게 둔다.

## 3. 동작 명세

### 3-1. 미적용(dirty) 판정

- 기준선(baseline) = 모든 탭의 `collectConfig()`를 합친 객체를 정규화한 문자열.
  정규화는 키를 재귀적으로 정렬한 `JSON.stringify`. 탭 모듈의 반환 키 순서에
  의존하지 않기 위해서다.
- 현재값 = 같은 방법으로 지금 폼에서 모은 문자열. `dirty = (현재값 !== 기준선)`.
- 기준선을 다시 잡는(rebase) 시점:
  1. `boot()`에서 모든 탭의 `init`·`applyConfig`가 끝난 직후.
  2. `PUT /api/config` 성공 직후. 실패(400·네트워크)면 그대로 dirty 유지.
  3. LLM 모델 목록이 뒤늦게 도착해 보류해 둔 `applyConfig` 값을 적용한 직후
     (`Ui/web/js/tabs/llm/model_select.js` `refresh()`의 `pending` 분기).
     boot 시점 기준선은 저장된 문자열 그대로다(목록 전엔 `collect()`가 `last`를
     돌려준다). 목록이 오면 `collect()`가 폴더 스캔에서 다시 만든 값(구분자·대소문자
     정규화, MTP 파일 유무에 따른 `MTP_ENABLED`)으로 바뀌어, 다시 잡지 않으면
     사용자가 아무것도 안 건드려도 dirty가 된다. 이 rebase는 그런 "저장값 보정"도
     함께 삼킨다. 단, 목록 도착 전에 사용자가 이미 폼을 고쳤으면(`recheck()` 후
     dirty) 그 편집을 삼키지 않도록 clean일 때만 다시 잡는다.
     참조 음성 기본값 로드는 사용자 지정 행을 보존하므로 `collectRefOverrides()`
     결과가 바뀌지 않는다.
- 재판정(recheck) 시점:
  1. `#content` 안에서 발생한 `input`·`change` 이벤트 중 `isTrusted`인 것. 즉시.
  2. 1초 주기 폴링. 버튼 클릭이나 비동기 작업이 폼을 프로그램적으로 바꾸는
     경우(컨셉 자동 생성이 컨셉·특성 칸을 채움, 참조 음성 찾아보기·전체 초기화,
     모델 새로고침 뒤 선택 소실)를 훅 없이 잡기 위한 안전망이다. 비용은 DOM 읽기
     몇십 개라 무시할 수 있다.
- 기억 탭의 메모·사실 기억 편집, DB 탭 셀 편집, RAG 진단 입력처럼 자체 API로 즉시
  저장되는 입력은 `collectConfig()`에 들어가지 않으므로 비교 결과가 같아 dirty가
  되지 않는다. 제외 목록을 따로 두지 않는다.

### 3-2. 설정 적용 버튼 상태

`overall`은 WS `status` 이벤트의 값(`stopped` / `running(...)` / `restarting` /
`오류 발생`), `running`은 같은 이벤트의 `running`(메인 프로세스 생존).

| 조건 | 라벨 (첫 줄 / 둘째 줄) | 활성 | 강조 |
|---|---|---|---|
| clean | `설정 적용` | 예 | 없음 |
| dirty, running=false | `설정 적용` / `변경 있음` | 예 | 있음 |
| dirty, running=true | `설정 적용` / `변경 있음 (재시작)` | 예 | 있음 |
| `overall === "restarting"` | `재시작 중…` | 아니오 | 없음 |
| PUT 요청 진행 중 | `저장 중…` | 아니오 | 없음 |

둘째 줄은 `<small>`로 작게(11px) 붙인다. 사이드바가 180px이라 한 줄 라벨은 들어가지
않는다.

- 강조는 `#apply-btn.dirty` 규칙 하나로 처리한다. 배경은 그대로 두고 밝은 테두리와
  느린 펄스(1.6초, 투명도 진동)를 준다. `prefers-reduced-motion: reduce`면 펄스를
  끄고 테두리만 남긴다.
- `restarting` 상태가 끝나면 dirty 여부에 따라 위 표대로 돌아간다.

### 3-3. 클릭 시 흐름

1. `running === true`면 `window.confirm` 한 번:
   ```
   설정을 저장하고 메인 서버를 재시작합니다.
   진행 중인 대화·음성은 끊기고, 모델을 다시 불러오는 데 수십 초가 걸립니다.
   계속할까요?
   ```
   취소하면 아무것도 하지 않는다. dirty 상태도 그대로다.
   `running === false`면 확인창 없이 진행한다.
2. 버튼을 `저장 중…`으로 비활성화하고 `PUT /api/config`.
3. 성공: `warnings`를 지금처럼 로그에 남기고, 결과 한 줄을 System 로그에 남긴다.
   - `result.restarted === true` → `설정 저장됨 — 메인 서버를 재시작합니다`
   - 그 외 → `설정 저장됨 — 다음 서버 시작 시 반영됩니다`
   그다음 각 탭의 `onSaved(result)` 호출(기존 동작), 마지막에 기준선을 다시 잡는다.
   `onSaved`가 폼을 고치는 경우가 생겨도 그 결과가 기준선에 포함되게 하기 위한 순서다.
4. 실패: 지금처럼 `설정 저장 실패: …`를 로그에 남기고 `onSaved({ok:false,…})`.
   dirty는 유지된다.
5. 버튼을 다시 활성화하고 3-2 표대로 라벨을 갱신한다. 재시작이 걸렸다면 곧
   `status`로 `restarting`이 와서 다시 비활성화된다.

### 3-4. 창 닫기 경고

dirty 상태에서 `beforeunload`가 오면 `preventDefault` + `returnValue`로 브라우저
경고를 띄운다. pywebview(WebView2) 창의 네이티브 닫기에서는 이 경고가 뜨지 않을 수
있다. 그 경우를 보완하려 들지 않는다. 핵심 신호는 버튼 강조이고 이건 덤이다.

## 4. 구조

### 4-1. 새 모듈 `Ui/web/js/dirty.js`

`ws.js`처럼 어디서든 import할 수 있는 독립 모듈. 탭 모듈을 import하지 않는다.

```js
export function install(collectAll)   // main.js가 한 번 호출 — 수집 함수 주입, 이벤트·폴링 시작
export function rebase()              // 현재 폼 상태를 기준선으로
export function recheck()             // 즉시 재판정 (변화 있으면 리스너 호출)
export function isDirty()
export function onChange(fn)          // dirty 값이 바뀔 때만 fn(dirty)
```

- `collectAll`은 main.js의 `tabs` 순회를 그대로 함수로 감싼 것. 탭 목록을 아는 쪽은
  main.js 하나로 유지한다.
- 정규화 stringify는 이 모듈 안의 private 헬퍼.
- `install`에서 `#content`의 `input`/`change` 리스너와 1초 `setInterval`을 건다.

### 4-2. `main.js`

- `dirty.install(collectAll)`, boot 끝에 `dirty.rebase()`.
- `on("status", …)`로 `running`·`overall`을 보관. boot에서 `/api/state`의 `status`
  스냅샷으로 먼저 채운다. WS 첫 프레임 전(또는 WS 실패 시)에도 확인창 판단이 맞아야 한다.
- `dirty.onChange`와 `status` 양쪽에서 `updateApplyButton()`을 불러 3-2 표를 적용.
- 클릭 핸들러를 3-3대로 재구성. 진행 중 플래그(`applying`)는 이 파일의 지역 상태.
- `beforeunload` 리스너.

### 4-3. `tabs/llm/model_select.js`

`refresh()`의 `pending` 적용 분기 끝에 `dirty.rebase()` 한 줄. 파일 상단 주석의
boot 순서 설명에 "적용 뒤 기준선을 다시 잡는다"를 덧붙인다.

`collect()`는 순수 읽기여야 한다. 원래는 `collect()`가 폴백용 `last`를 갱신했는데,
dirty 폴링이 매초 부르면 `last`가 저장값이 아니라 현재 DOM을 따라가 "폴더를 옮겼다
돌아올 때 저장된 LoRA 복원"이 깨진다. 갱신은 `markSaved()`로 옮기고 `tabs/llm.js`의
`onSaved(result)`가 `result.ok`일 때만 부른다.

### 4-4. `css/style.css`

`#apply-btn.dirty` 규칙과 `@keyframes apply-pulse`, `prefers-reduced-motion`
미디어 블록.

### 4-5. 바뀌지 않는 것

- 서버(`routes/config.py`, `supervisor.py`): 그대로. 응답의 `restarted`는 이미 있다.
- 탭 모듈의 `collectConfig`/`applyConfig`/`onSaved` 계약: 그대로.
- 캐릭터 탭의 컨셉 생성 잠금(`serverRunning`): 그대로. 이건 "실행 중 하면 위험한
  개별 동작"의 게이트이고 이 스펙과 무관하다.

## 5. 엣지 케이스

- **boot 직후 모델 목록 지연**: 3-1의 rebase 3번으로 해결. 목록 조회가 실패하면
  `pending`이 남고 `collect()`는 계속 `last`(저장값)를 돌려주므로 clean이다.
- **boot 시 GPU 목록이 비어 있다가 나중에 채워짐**(`tabs/llm/gpu.js` `onGpuTick`의
  `everHadGpu` 분기): 슬롯이 전부 켜짐·100으로 다시 그려지고 저장된 `GPU_DEVICES`는
  다시 적용되지 않는다. 폼이 실제로 저장값과 달라진 것이므로 강조가 켜지는 게 맞다.
  드문 경우라 따로 처리하지 않는다.
- **사용자가 바꿨다가 원래대로 되돌림**: 문자열 비교라 clean으로 돌아간다.
- **컨셉 자동 생성**: 결과가 폼에 들어가면 폴링이 잡아 dirty. 사용자가 적용을 눌러야
  저장된다는 신호가 되므로 의도대로다.
- **DB 탭 설정 초기화(`tabs/sql.js` `onResetSettings`)**: 서버 설정은 기본값으로
  바뀌지만 폼은 옛 값 그대로다(초기화 후 폼을 다시 불러오지 않는다. 기존 동작).
  기준선도 폼 기준이라 clean으로 남는다. 이 불일치는 이 스펙 이전부터 있던 것이고
  여기서 고치지 않는다(§7). dirty 표시는 "폼 ≠ 마지막 저장 폼"만 뜻한다.
- **PUT이 400으로 거부(참조 음성 검증)**: dirty 유지, 버튼 재활성, 탭이 사유 표시.
- **확인창 취소**: 아무 부작용 없음.
- **프로그램 종료 버튼**: 종료 핸들러 첫 줄에서 `dirty.rebase()`로 미적용 상태를 지운다.
  사용자가 종료를 택한 직후 `beforeunload` 경고가 뜨면 안 된다. 본문이 비워진 뒤 폴링이
  돌아도 `updateApplyButton`은 버튼이 없으면 그냥 돌아온다.
- **재시작 중 폼 편집**: 허용. dirty 판정은 계속 돌고, `restarting`이 끝나면 버튼이
  강조된다.

## 6. 테스트

웹 UI는 pytest로 실행할 수 없으므로 `tests/test_web_ui_static.py` 관례대로 계약
문자열을 정적으로 지킨다.

- `dirty.js`가 존재하고 `install`/`rebase`/`recheck`/`isDirty`/`onChange`를 export.
- `main.js`가 `dirty.js`를 import하고 `dirty.rebase()`를 두 번 이상 호출(boot·저장
  성공), 저장 성공의 `rebase()`가 `onSaved` 루프 뒤에 있음, `/api/state`의
  `status.running`으로 시드, `window.confirm(` 호출과 `"메인 서버를 재시작합니다"`
  문구 포함, `beforeunload` 리스너 포함.
- `model_select.js`의 `pending` 분기에 `dirty.recheck()`·`wasClean` 가드·`dirty.rebase()`
  존재, `collect()` 안에 `last =` 없음, `markSaved` export, `llm.js`의 `onSaved`.
- `style.css`에 `#apply-btn.dirty` 규칙과 `prefers-reduced-motion` 블록 존재.
- 기존 `main.js`의 실패 경로 계약(`설정 저장 실패`, `onSaved({ ok: false`)이
  남아 있음.

수동 확인 체크리스트(구현 후 사용자 실측):

1. 패널을 열고 아무것도 안 건드렸을 때 버튼이 강조되지 않는다(모델 목록 로드 뒤에도).
2. LLM 탭 컨텍스트 값을 바꾸면 즉시 강조·라벨 변경. 원래 값으로 되돌리면 해제.
3. 서버 정지 상태에서 적용: 확인창 없이 저장, 로그에 "다음 서버 시작 시 반영".
4. 서버 실행 상태에서 적용: 확인창 표시. 취소하면 강조 유지. 확인하면 저장,
   로그에 "재시작합니다", 버튼이 `재시작 중…`으로 비활성, 준비 완료 후 복귀.
5. 캐릭터 탭 컨셉 생성 완료 후 1초 안에 버튼 강조.
6. 참조 음성 "전체 초기화" 클릭 후 강조.
7. 참조 음성 검증 실패(존재하지 않는 파일)로 400이 나면 강조가 남는다.
8. 기억 탭 메모 저장·사실 기억 편집은 강조를 일으키지 않는다.

## 7. 범위 밖

- 실행 중 탭·버튼 잠금.
- 설정 키별 핫 리로드/재시작 필요 분류와 부분 재시작.
- 값 변경 즉시 자동 저장.
- 재시작 전 클라이언트 드레인(진행 중 턴 완료 대기).
- `PUT /api/config` 응답의 `db_saved` 표시. `save_command()`는 실패와 "변경 없음"을 모두
  `False`로 돌려주므로 지금 구조로는 오류로 띄울 수 없다. 서버 쪽 구분이 생기면 별도 건.
- DB 탭 설정 초기화 후 폼 재동기화(초기화 뒤 `/api/config`를 다시 받아 전 탭
  `applyConfig` → `dirty.rebase()`). 필요해지면 별도 건으로.
