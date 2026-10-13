# 접속한 기기 목록 표시 설계 — 모니터링 탭 "클라이언트 연결 (N)" 옆에 누가 붙었는지

작성 2026-10-13. 사용자 요청: "서버에 여러 개가 들어올 수 있는데 개수만 나오고 누가 들어왔는지 모르겠다 — 이것까지 표시가 안 될까?"
사용자 결정 두 가지(2026-10-13): ① 식별은 **기기 이름 + 종류 + IP**(PC 클라이언트도 함께 고친다), ② 표시는 **상태 카드 표시등 아래 한 줄**.

## 1. 배경(코드로 확인한 현재 구조)

- 클라이언트는 `ws://ip:port/ws?client_id=…`로 붙는다. PC 클라의 `client_id`는 `SystemInfo.deviceUniqueIdentifier`(40자 16진수
  해시 — 사람이 읽을 수 없다), 글래스는 `glass-<ANDROID_ID>`. 홀로그램 기기는 PC 클라이언트를 그대로 쓴다(별도 식별 없음).
- 메인 서버 `Core/server/connection.py`의 `ConnectionManager`는 `active: {client_id → WebSocket}`·`last_seen`만 쥔다. 접속 IP·이름·
  접속 시각은 어디에도 없다.
- 개수 경로: 메인 서버 `/hb/state`의 `active_count = len(manager.active)` → 관리 서버 `/api/server/runtime`의 `clients`(정수) →
  `Ui/web/js/tabs/monitoring.js` `renderRuntime`이 "클라이언트 연결" 표시등 옆 `#st-out-count`에 `(N)`을 그린다(5초 주기, 탭이 보일 때만).
- `/hb/state`는 감독자 상태 폴링(`supervisor_health`)·TTS 미리듣기 거절(`tts_preview`)·사용량 라우트(`routes/usage`)도 읽는다 —
  기존 필드는 건드리지 않고 덧붙여야 한다.
- 접속 토큰 가드(`Core/runtime/access_guard.py`)는 WS 핸드셰이크 쿼리에서 `token` 키만 지우고 나머지는 그대로 둔다 — 새 쿼리
  키가 살아남는다(확인).
- 다중 기기 사용 전제(2026-10-06 사용자 결정): 세 기기가 같은 서버에 붙어도 한 번에 하나만 쓴다. 이 작업은 **누가 붙어 있는지
  보이는 것**까지이며, 동시 출력 대책은 제안하지 않는다.

## 2. 결정과 미채택

채택:
- 식별: PC 클라가 접속 URL에 컴퓨터 이름과 종류를 실어 보내고, 서버가 접속 IP·접속 시각을 덧붙인다. 이름을 보내지 않는 옛 클라·글래스는
  서버가 IP와 `client_id` 접두사로 메운다.
- 표시: 상태 카드의 실행 정보 줄("모델: … · 컨텍스트 …") 바로 아래 "접속: …" 한 줄. 세부(종류·주소·접속 시간)는 마우스를 올리면 풍선.

미채택(사용자가 고르지 않음 — 재제안하지 않는다):
- 서버만 고쳐 종류·IP·접속 시각만 보이기(이름 없음).
- PC 클라 서버 탭에 "이 기기 이름" 입력칸(컴퓨터 이름으로 충분, 설정·저장·UI 작업 증가).
- "다른 기기에서 접속" 카드 안의 표, 또는 한 줄과 표 둘 다.

## 3. 범위

포함:
1. PC 클라(Unity): 접속 URL에 `kind`·`name` 쿼리 추가.
2. 메인 서버: 접속별 정보 기록(이름·종류·접속 IP·접속 시각)과 `/hb/state`의 `clients` 목록.
3. 관리 서버: `/api/server/runtime`의 `client_list` 전달.
4. 웹 UI: 모니터링 탭 "접속:" 줄 + 풍선, i18n.
5. 설명서(한·영): 모니터링 페이지의 괄호 숫자 설명 보강, 개인정보 페이지에 컴퓨터 이름 전송 한 줄.
6. 테스트: 서버·관리 서버·웹 정적 계약·Unity EditMode·i18n 게이트.

제외:
- 글래스 쪽 URL 보강(`&kind=glass&name=…`) — 글래스는 공개 저장소 밖(로컬 전용 번외 프로젝트)이라 그쪽 작업 때 한 줄로 붙인다.
  이 스펙에서는 서버 폴백(`glass-` 접두사 → 글래스)으로 보인다.
- `(N)` 숫자와 "진단 정보 복사"의 "실행 정보: 클라이언트 N" 문구 변경 — 그대로 둔다(문의 글에 기기 이름·LAN 주소가 섞이지 않게).
- 서버 로그 `[WS] connected: {client_id}` 줄 변경 — 그대로 둔다(진단 묶음에 System 로그 끝 300줄이 들어가므로 이름·주소를 찍지 않는다). uvicorn 접근 로그(`"WebSocket /ws?…" [accepted]`)는 scope 쿼리를 그대로 찍으므로, 진입점이 accept 전에 `name`을 scope 쿼리에서 지운다(접속 토큰과 같은 처리 — §5-4).
- 접속 기기별 조작(끊기·이름 바꾸기), 접속 이력 저장, 동시 출력 대책.

## 4. PC 클라(Unity)

### 4-1. `ServerUrls.Build`(`Assets/Scripts/OpenMascotAI/Server/Protocol/ServerUrls.cs`)

- 시그니처: `Build(string ip, string port, string clientId, string kind = null, string name = null)`. 기존 3인자 호출은 그대로 컴파일되고
  결과도 같다(지금 EditMode 테스트가 그대로 통과해야 한다).
- `kind`가 공백이 아니면 `&kind={Uri.EscapeDataString(kind.Trim())}`, `name`이 공백이 아니면 `&name={Uri.EscapeDataString(name.Trim())}`을
  `client_id` 뒤에 그 순서로 덧붙인다. 공백·null은 생략(키 자체를 넣지 않는다).
- `ServerUrls.WithToken`은 지금처럼 끝에 `&token=`을 덧붙인다 — 순서는 서버가 보지 않는다.

### 4-2. `ServerClient.BuildUrlsFromSettings`

- `kind = "pc"`, `name = SystemInfo.deviceName`(윈도우 standalone에서는 컴퓨터 이름). 값이 공백이거나 `SystemInfo.unsupportedIdentifier`와
  같으면 `name`을 생략한다.
- 새 설정 항목·UI는 없다. 컴퓨터 이름은 비밀값이 아니므로 접속 토큰과 달리 URL 묶음(`wsUrl`)에 넣어도 된다.
- 홀로그램 기기도 PC 클라이언트이므로 그 미니 PC의 컴퓨터 이름으로, 종류 `pc`로 보인다.

## 5. 메인 서버 등록부(`Core/server/connection.py`)

### 5-1. 기록

- `ConnectionManager.connect(websocket, client_id, *, name: str = "", kind: str = "")`. 기존 2인자 호출은 그대로 동작한다.
- 접속별 정보 `info: Dict[str, dict]`에 `{"name", "kind", "host", "connected_at"}`를 넣는다.
  - `host`: `websocket.client.host`(Starlette `Address`). `client` 속성이 없거나 None이면 `""`(테스트의 FakeWS 호환).
  - `connected_at`: `time.time()`.
- 같은 `client_id` 재접속은 옛 소켓을 닫고(기존 동작) 정보도 새 값으로 교체한다(접속 시각도 새로). `disconnect`는 `active`·`last_seen`과
  함께 `info`도 지운다(뒤늦은 옛 disconnect가 새 등록을 지우지 않는 기존 가드 그대로).
- `heartbeat_tick`·`mark_seen`·`client_states`는 바뀌지 않는다.

### 5-2. 정리 규칙

- 이름: 제어문자(코드 32 미만과 127) 제거 → 연속 공백은 한 칸 → 앞뒤 공백 제거 → 40자 초과는 잘라낸다. 결과가 비면 `""`.
- 종류: 소문자·공백 제거 뒤 `"pc"`·`"glass"`만 받는다. 그 밖(없음 포함)은 `client_id`가 `glass-`로 시작하면 `"glass"`, 아니면 `"pc"`.
- 루프백 판정 `local`: 접속 토큰 면제와 같은 정의 `access_guard.is_loopback`(ipaddress 기반 — 127.x·::1·IPv4 사상 ::ffff:127.x, `%zone` 제거)에 `localhost`만 더한다. 두 정의가 갈라지면 "이 컴퓨터"로 보이는데 토큰을 요구하는 식의 어긋남이 생긴다(코드 검토 2026-10-13).

### 5-3. `snapshot()`

- 접속 순(`connected_at` 오름차순) 리스트. 항목: `{"client_id", "name", "kind", "host", "local", "connected_at", "age_sec"}`.
  `age_sec`는 호출 시점 기준 정수(초, 0 이상). 순수 딕셔너리 순회라 이벤트 루프에서 바로 부른다(스레드 불필요).

### 5-4. 진입점(`Core/server/app.py` `websocket_endpoint`)

- `kind = websocket.query_params.get("kind") or ""`와 `name`(아래 bullet의 `strip_query_key`가 돌려주는 값, 없으면 `""`)을 `manager.connect`에 넘긴다. 정리는
  등록부가 한다(진입점은 꺼내 넘기기만).
- `name`은 읽은 직후, 서비스 대기(`wait_for_services`)보다 앞서 `websocket.scope["query_string"]`에서 지운다(`access_guard.strip_query_key` — 토큰 제거 함수 `strip_query_token`을 일반화). 그래야 1013 거절이든 accept든 uvicorn의 수락/거절 로그(`"WebSocket /ws?…" [accepted]`·`… 403`)가 scope 쿼리를 그대로 찍어도 이름이 남지 않는다 — 그 줄이 System 로그 → 진단 묶음(끝 300줄)에 들어가기 때문이다. `client_id`·`kind`는 남긴다(전부터 찍히던 값·비밀 아님). 줄 앞머리의 접속 IP:포트(전부터 찍히던 값)도 그대로다.
- 예외: 접속 토큰이 켜져 있을 때 토큰이 없거나 틀린 다른 기기의 핸드셰이크는 미들웨어가 진입점 전에 거절하므로 그 403 줄에는 쿼리(이름 포함)가 그대로 남는다. 어느 기기가 잘못된 토큰으로 두드렸는지는 서버 주인에게 유용한 정보이고 드문 사건이라 그대로 둔다(사용자 결정 2026-10-13). 교차 출처 거절(Origin 가드가 진입점 전에 1008로 닫음 → uvicorn 403 줄)도 마찬가지로 원래 쿼리가 그대로 남는다. 다만 우리 PC·글래스 클라이언트는 Origin 머리글을 보내지 않아(Origin 가드는 Origin이 없으면 언제나 통과시킨다) 그 줄에 이름이 실릴 일이 없다.
- `{op:"hello"}` 응답과 `run_connection` 호출은 그대로.

## 6. 전달 경로

- `/hb/state`(`app.hb_state`): 기본 응답에 `"clients": manager.snapshot()` 추가. `active_count`·`observe_guard`·`turn_active`·`tts_busy`는
  그대로(기존 소비자 무영향). `?gpu=1` 동작도 그대로.
- `/api/server/runtime`(`Core/manager/routes/system.py`): 응답에 `"client_list"` 추가. 기본 `[]`. hb 응답의 `clients`가 리스트면 그중
  dict인 항목만 그대로 담는다(키를 바꾸지 않는다). 메인 서버가 꺼져 있거나 hb 조회 실패면 `[]`. 정수 `clients`는 그대로 둔다(웹 `(N)`·
  진단 정보가 쓴다).

## 7. 웹 UI(`Ui/web/js/tabs/monitoring.js`)

### 7-1. 마크업

실행 정보 행(`#mon-runtime`이 든 `.row`) 바로 아래에 한 행을 둔다:

```
<div class="row" id="mon-clients-row" hidden>
  <span id="mon-clients" class="muted mon-runtime"
        title="…메인 서버에 붙어 있는 기기. 이름은 기기가 보낸 컴퓨터 이름, 없으면 접속 주소. 마우스를 올리면 종류·주소·접속 시간…"></span>
</div>
```

### 7-2. 그리기(`renderRuntime` → `renderClients`)

- `renderRuntime(d)`가 `up && Array.isArray(d.client_list) ? d.client_list : []`를 `renderClients`에 넘긴다.
- 목록이 비면 행에 `hidden`을 주고 내용을 비운다. 있으면 `hidden`을 풀고 "접속: " 뒤에 항목을 " · "로 이어 그린다.
- 항목은 `<span class="mon-client">` 하나씩. **표시 이름과 풍선은 `textContent`·`setAttribute("title", …)`로만 넣는다** — LAN 기기가 보낸
  이름이 HTML로 해석되면 안 된다. 구분자 " · "와 "접속: "은 텍스트 노드.
- 표시 이름 규칙: `name`이 있으면 `name`; 없으면 `kind === "glass"`면 t("글래스"), 아니면 `host`(그것도 없으면 t("알 수 없는 기기")).
  `local`이 참이면 뒤에 ` (${t("이 컴퓨터")})`.
- 풍선: `${종류} · ${host || "-"} · ${접속 시간}`. 종류는 `pc` → "PC"(한글 없음, 번역 불필요), `glass` → t("글래스"), 그 밖 → t("알 수 없는 기기").
  접속 시간은 `age_sec`로: 60초 미만 t("방금 접속"), 1시간 미만 t("{0}분 전 접속"), 1일 미만 t("{0}시간 전 접속"), 그 밖 t("{0}일 전 접속").
- 서버가 꺼져 있으면(`up` 거짓) 목록은 빈 것으로 본다. 갱신 주기는 기존 `refreshRuntime`(5초, 탭이 보일 때·상태 변화 때) 그대로 — 새 요청 없음.
- `#st-out-count`의 `(N)`과 풍선 문구, 진단 정보 복사 글은 바꾸지 않는다.

### 7-3. i18n

- 새 고정 문구는 전부 `t()` 리터럴: "접속:", "글래스", "이 컴퓨터", "알 수 없는 기기", "방금 접속", "{0}분 전 접속", "{0}시간 전 접속",
  "{0}일 전 접속", 그리고 7-1의 풍선 문구. `scripts/i18n/i18n_scan.py missing`으로 뽑아 `fill`로 `Ui/web/i18n/en.json`에 영어를 넣는다.
- 저장소 루트에서 `python -m pytest scripts/i18n` 통과(개발 PC는 `.conda\envs\projectLucia\python.exe` 절대경로).

## 8. 설명서(`docs/manual`)

- `ko/server/monitoring.md`·`en/server/monitoring.md`: "서버가 켜져 있으면 **클라이언트 연결** 옆 괄호에 … 컨텍스트 크기가 나옵니다." 문단에
  이어 붙인다 — 그 아래 **접속:** 줄에 붙어 있는 기기가 컴퓨터 이름으로 나열되고(이 컴퓨터에서 붙은 것은 `(이 컴퓨터)`, 이름을 보내지 않는
  기기는 주소, 글래스는 `글래스`), 이름에 마우스를 올리면 종류·주소·접속한 지 얼마나 됐는지가 보인다는 것. 글래스 표기는 "이름을 보내지 않는 기기" 규칙의 괄호 보기로 쓰고, 붙은 기기가 없으면 줄이 숨겨진다는 한 문장을 더한다(문서 검토 2026-10-13). 영어판은 영어 화면 이름
  (`Client connection`, `Connected:`, `(this computer)`, `Glasses`)으로 쓴다.
- `ko/privacy.md`·`en/privacy.md` "컴퓨터 안에서의 통신"/"Traffic inside the computer": 클라이언트는 접속할 때 기기 구분용 고유 식별자와
  컴퓨터 이름을 서버에 보내며, 컴퓨터 이름은 관리 패널 모니터링 탭의 접속 기기 줄에 보이기 위한 것으로 서버는 연결이 살아 있는 동안만
  기억한다는 한 문단. 같은 문단에 §5-4의 예외(토큰이 없거나 틀린 기기의 거절 기록에 그 기기의 컴퓨터 이름이 System 로그에 남고, 그 끝 300줄이 진단 묶음에 들어간다)를 함께 밝힌다(문서 검토 2026-10-13).
- 설명서 작성 규칙(`docs/manual/README.md`: 이모지 없음, 표 3열 이하, 상대 링크)과 설명서 검사기를 그대로 지킨다.

## 9. 테스트

- `tests/server/test_connection.py`: ① `connect(name, kind)`와 FakeWS의 `client` 속성(host)으로 `snapshot()` 항목이 채워진다. ② 이름 정리
  (제어문자·연속 공백·40자). ③ 종류 폴백(`glass-` 접두사 → glass, 그 밖 → pc, 모르는 값 → 폴백). ④ `local` 판정(127.0.0.1·::1·
  ::ffff:127.0.0.1 참, 192.168.x 거짓, host 없음 거짓). ⑤ 재접속이 정보를 교체하고, disconnect(뒤늦은 옛 disconnect 포함)가 `info`를 올바르게
  다룬다. ⑥ `snapshot()`이 접속 순이고 `age_sec`가 0 이상 정수.
- `tests/server/test_hb_state_activity.py`(또는 새 파일): `/hb/state`에 `clients` 리스트가 있고 기존 필드가 그대로다.
- `tests/server/test_access_token_app.py`의 `fake_ws` 패턴으로 `/ws?client_id=t1&kind=pc&name=My%20PC` 접속 뒤 `manager.snapshot()`에
  이름·종류가 기록되는지(진입점이 쿼리를 넘기는지) 확인한다.
- `tests/manager/test_manager_app.py`: `/api/server/runtime`이 hb의 `clients`를 `client_list`로 전달하고(dict만), hb 실패·꺼짐이면 `[]`,
  `clients` 정수는 그대로.
- `tests/manager/test_web_ui_static.py`: `monitoring.js`에 `id="mon-clients"`·`mon-clients-row`가 있고, `renderRuntime`이 `d.client_list`를
  읽으며, 기기 이름을 그리는 함수가 `textContent`를 쓰고 `innerHTML`을 쓰지 않는다.
- Unity EditMode `ServerUrlsTests`: `Build("h","1","cid","pc","My PC").Ws == "ws://h:1/ws?client_id=cid&kind=pc&name=My%20PC"`, 공백·null은
  생략, 기존 3인자 결과 불변.
- i18n 게이트(§7-3).

## 10. 실측 점검표(구현 뒤 사용자)

1. 서버 PC 혼자 붙었을 때: "접속: <컴퓨터 이름> (이 컴퓨터)".
2. 다른 PC(또는 홀로그램 미니 PC)가 붙었을 때: 그 컴퓨터 이름이 나오고, 풍선에 "PC · 192.168.x.x · N분 전 접속".
3. 글래스가 붙었을 때: "글래스"로 나오고 풍선에 주소.
4. 클라를 끄면 5초 안에 줄에서 사라지고, 모두 끊기면 줄이 숨겨진다.
5. 영어 패널에서 "Connected: … (this computer)" 번역.

## 11. 후속(이 스펙 밖)

- 글래스 `ServerLink` URL에 `&kind=glass&name=<기기 모델>` 붙이기(글래스 작업 때).
