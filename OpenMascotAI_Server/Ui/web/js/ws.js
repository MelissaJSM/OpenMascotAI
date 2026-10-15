// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/ws.js
// WebSocket 이벤트 버스 구독 — type별 핸들러 등록, 자동 재연결
// 관리 서버의 /ws(Core/manager 이벤트 버스)가 {type, payload} JSON 프레임을 밀어주면 type별로 배분한다
// (status·gpu·log_added 등). 탭 모듈이 init()에서 on()으로 구독하고, main.js boot 끝에 connect()로 연다.
// 핸들러 하나가 예외를 던져도 다른 핸들러·다음 프레임은 계속 받는다(보고서 U16 — 한 탭의 오류가 화면 전체를 멈추지 않게).
// 로컬 전용 이벤트 셋(서버가 보내지 않는다): "disconnect"(끊김마다 한 번), "reconnect"(다시 붙을 때), "open"(열릴 때마다 — 처음 연결 포함,
// 재연결이면 "reconnect" 다음. 부팅 때 /api/state를 읽은 뒤 연결되기까지·끊긴 동안 놓친 프레임을 맞출 때 — 다운로드 탭).
// EN: Tiny pub/sub over the management server's /ws — frames are {type, payload}; tabs subscribe
//     with on(type, fn) during init and main.js calls connect() once at the end of boot.
//     Reconnects after 1.5 s on close, emits a local "disconnect" once per outage (main.js shows a banner),
//     a local "reconnect" when it comes back so log panes can clear before the server replays its log
//     buffer, and a local "open" on every successful open (the first one included) so a tab can re-read
//     what it may have missed. Each handler runs in its own try/catch.
// ──────────────────────────────────────────────────────────────────────────────
const handlers = new Map();   // type → Set<fn>
let everConnected = false;    // 최초 연결을 마친 적이 있는가 (재연결 판정용)
let down = false;             // 끊김을 이미 알렸는가 — 1.5초마다 도는 재시도마다 반복해서 알리지 않는다
let leaving = false;          // 페이지를 떠나는 중(새로 읽기·닫기) — 그때 닫히는 소켓은 끊김이 아니다

// 재연결 간격(ms) — 관리 서버 재기동(업데이트 적용 등)을 기다리는 동안의 재시도 주기.
const RETRY_MS = 1500;
// 서버가 보내지 않는 로컬 전용 이벤트 타입 — 재연결 순간 한 번 발화한다.
const RECONNECT = "reconnect";
// 서버가 보내지 않는 로컬 전용 이벤트 타입 — 연결이 끊기면(또는 처음 연결이 실패하면) 끊김마다 한 번 발화한다.
// 다시 붙으면 서버가 status 스냅샷부터 보내므로 main.js는 그 프레임에서 배너를 내린다.
const DISCONNECT = "disconnect";
// 서버가 보내지 않는 로컬 전용 이벤트 타입 — 열릴 때마다(처음 연결 포함) 한 번 발화한다. 서버는 이 순간 이미 구독을 마쳤으므로, 이 뒤에
// 읽는 /api/state는 놓친 프레임을 담는다(다운로드 탭이 줄을 맞춘다).
const OPEN = "open";

window.addEventListener("pagehide", () => { leaving = true; });
// 뒤로 가기 캐시에서 되살아난 페이지 — 떠날 때 닫힌 소켓을 다시 연다(재시도 타이머는 멈춰 있다)
window.addEventListener("pageshow", (e) => { if (e.persisted && leaving) { leaving = false; connect(); } });

/** type 이벤트에 fn(payload)을 등록한다. 해제 API는 없다 — 탭은 부팅 때 한 번만 구독한다. */
export function on(type, fn) {
  if (!handlers.has(type)) handlers.set(type, new Set());
  handlers.get(type).add(fn);
}

/** type의 모든 구독자에게 payload를 전달한다. 구독자가 없으면 조용히 무시. 핸들러 예외는 콘솔에만 남기고 다음 핸들러로 간다. */
function emit(type, payload) {
  for (const fn of handlers.get(type) || []) {
    try {
      fn(payload);
    } catch (err) {
      console.error(`ws: '${type}' 핸들러 오류`, err);
    }
  }
}

/**
 * /ws 연결을 연다(같은 호스트, ws://). 끊기면 RETRY_MS 뒤 자기 자신을 다시 불러 재연결하므로
 * 외부에서는 한 번만 부른다(main.js boot). 끊기면 "disconnect", 재연결 성공 시 "reconnect", 열릴 때마다(처음 포함) "open"을 로컬 발화한다.
 */
export function connect() {
  const ws = new WebSocket(`ws://${location.host}/ws`);
  // 관리 서버는 접속 직후 로그 재생 버퍼(최근 N줄)를 다시 보낸다. 재연결마다
  // 그대로 덧붙이면 같은 줄이 창에 중복 누적되므로, 구독자에게 "재연결"을 알려
  // 재생 전에 화면을 비울 기회를 준다. 최초 연결에서는 알리지 않는다.
  ws.onopen = () => {
    down = false;
    if (everConnected) emit(RECONNECT);
    everConnected = true;
    emit(OPEN);
  };
  ws.onmessage = (e) => {
    let ev;
    try {
      ev = JSON.parse(e.data);
    } catch (err) {
      console.error("ws: 프레임 해석 실패", err);
      return;
    }
    emit(ev.type, ev.payload);
  };
  ws.onclose = () => {
    if (leaving) return;                     // 새로 읽기·닫기 중 — 배너도 재시도도 필요 없다
    if (!down) { down = true; emit(DISCONNECT); }
    setTimeout(connect, RETRY_MS);           // 관리 서버 재기동 대비
  };
  ws.onerror = () => ws.close();
}
