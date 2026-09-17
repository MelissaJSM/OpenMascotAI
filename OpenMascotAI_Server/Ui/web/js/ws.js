// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/ws.js
// WebSocket 이벤트 버스 구독 — type별 핸들러 등록, 자동 재연결
// 관리 서버의 /ws(Core/manager 이벤트 버스)가 {type, payload} JSON 프레임을 밀어주면 type별로 배분한다
// (status·gpu·log_added 등). 탭 모듈이 init()에서 on()으로 구독하고, main.js boot 끝에 connect()로 연다.
// EN: Tiny pub/sub over the management server's /ws — frames are {type, payload}; tabs subscribe
//     with on(type, fn) during init and main.js calls connect() once at the end of boot.
//     Reconnects after 1.5 s on close and emits a local "reconnect" event so log panes can clear
//     before the server replays its log buffer.
// ──────────────────────────────────────────────────────────────────────────────
const handlers = new Map();   // type → Set<fn>
let everConnected = false;    // 최초 연결을 마친 적이 있는가 (재연결 판정용)

// 서버가 보내지 않는 로컬 전용 이벤트 타입 — 재연결 순간 한 번 발화한다.
const RECONNECT = "reconnect";

/** type 이벤트에 fn(payload)을 등록한다. 해제 API는 없다 — 탭은 부팅 때 한 번만 구독한다. */
export function on(type, fn) {
  if (!handlers.has(type)) handlers.set(type, new Set());
  handlers.get(type).add(fn);
}

/** type의 모든 구독자에게 payload를 전달한다. 구독자가 없으면 조용히 무시. */
function emit(type, payload) {
  (handlers.get(type) || []).forEach((fn) => fn(payload));
}

/**
 * /ws 연결을 연다(같은 호스트, ws://). 끊기면 1.5초 뒤 자기 자신을 다시 불러 재연결하므로
 * 외부에서는 한 번만 부른다(main.js boot). 재연결 성공 시 "reconnect"를 로컬 발화한다.
 */
export function connect() {
  const ws = new WebSocket(`ws://${location.host}/ws`);
  // 관리 서버는 접속 직후 로그 재생 버퍼(최근 N줄)를 다시 보낸다. 재연결마다
  // 그대로 덧붙이면 같은 줄이 창에 중복 누적되므로, 구독자에게 "재연결"을 알려
  // 재생 전에 화면을 비울 기회를 준다. 최초 연결에서는 알리지 않는다.
  ws.onopen = () => {
    if (everConnected) emit(RECONNECT);
    everConnected = true;
  };
  ws.onmessage = (e) => {
    const ev = JSON.parse(e.data);
    emit(ev.type, ev.payload);
  };
  ws.onclose = () => setTimeout(connect, 1500);   // 관리 서버 재기동 대비
  ws.onerror = () => ws.close();
}
