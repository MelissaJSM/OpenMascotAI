// WebSocket 이벤트 버스 구독 — type별 핸들러 등록, 자동 재연결
const handlers = new Map();   // type → Set<fn>
let everConnected = false;    // 최초 연결을 마친 적이 있는가 (재연결 판정용)

// 서버가 보내지 않는 로컬 전용 이벤트 타입 — 재연결 순간 한 번 발화한다.
const RECONNECT = "reconnect";

export function on(type, fn) {
  if (!handlers.has(type)) handlers.set(type, new Set());
  handlers.get(type).add(fn);
}

// 내보내는 이유: 서버가 프레임을 보내지 않는 순간(주 프로세스가 내려가 있을 때의 설정 저장)에
// main.js가 /api/state 스냅샷을 같은 구독자에게 돌리기 위해서다 — 구독자는 출처를 구분하지 않는다.
export function emit(type, payload) {
  (handlers.get(type) || []).forEach((fn) => fn(payload));
}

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
