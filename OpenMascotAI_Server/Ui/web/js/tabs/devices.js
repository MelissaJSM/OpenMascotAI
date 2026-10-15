// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/devices.js
// '기기 연결' 탭(스펙 2026-10-13 control-panel-ui §2·§4-4) — 모니터링 탭에서 옮겨 온 "다른 기기에서 접속" 카드(devices/remote.js —
// 허용 토글은 [설정 적용], 캐릭터 앱에 넣을 주소·접속 코드는 바로)와 고급 '받을 주소' 카드(두 바인드 주소 — 같은 모듈), '연결된 기기' 카드(GET /api/server/runtime의 client_list — 이 탭이
// 보이는 동안 5초마다, 탭을 열 때·가려졌던 창이 다시 보일 때 바로 읽는다. 첫 응답 전엔 빈 칸. 홈 상태 카드의 "연결된 캐릭터 앱:" 줄과
// 같은 자료·같은 표시 규칙 client_list.js).
// 기기 이름은 기기가 보낸 글이라 textContent·title로만 넣고 data-user-text를 붙인다(기본 화면 글 검사에서 뺀다 — 같은 스펙 §9-1).
// main.js가 init·applyConfig·collectConfig·validateConfig·onSaved를 부른다(설정 키는 다른 기기 접속 몫 — ALLOW_REMOTE·두 주소).
// EN: "Devices" tab — the remote-access card (moved from monitoring; Apply-saved toggle and addresses, instant
//     access token) and the "Connected devices" list from /api/server/runtime, refreshed while the tab is visible.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { clientDisplayName, clientKindLabel, connectedAgoText } from "../client_list.js";
import { notify } from "../notice.js";
import { appendLog } from "./logs.js";
import * as remote from "./devices/remote.js";
import { t } from "../i18n.js";

const REFRESH_MS = 5000;          // 이 탭이 보이는 동안 연결된 기기 목록을 다시 읽는 주기(모니터링 실행 정보와 같다)
let refreshTimer = null;
let refreshSeq = 0;               // 응답 순번 — 늦게 온 옛 응답이 새 목록을 덮지 않게
let listSig = "";                 // 지금 그려진 목록의 서명 — 같으면 DOM을 건드리지 않는다(떠 있는 풍선을 지우지 않게)

/** 결과 한 줄(System 로그 + 사이드바 알림) — 다른 기기 접속 카드가 접속 토큰 결과를 알릴 때 쓴다(보고서 U1). */
function report(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  notify(message, css);
}

/** 탭 DOM을 조립하고 다른 기기 접속 카드·연결된 기기 목록 갱신을 배선한다. main.js가 부팅 때 한 번 부른다. */
export function init() {
  document.getElementById("tab-devices").innerHTML = `
    ${remote.cardHtml()}
    ${remote.hostsCardHtml()}
    <div class="card" id="dev-clients-card">
      <h3>${t("연결된 기기")}</h3>
      <div id="dev-clients"></div>
    </div>`;
  remote.init({ report });           // 토글·받을 주소는 [설정 적용], 접속 코드는 바로
  // 목록은 첫 응답이 올 때까지 빈 칸으로 둔다 — 미리 "연결된 기기 없음"을 그리면 탭을 열 때마다 잠깐 '없음'이 깜박인다
  // 탭을 열면 바로 한 번, 보이는 동안은 5초마다(창이 가려져 있으면 쉬고, 다시 보이면 바로 한 번) — main.js가 탭 전환마다 oma:tab-shown을 쏜다
  window.addEventListener("oma:tab-shown", (e) => {
    if (e.detail && e.detail.tab === "devices") refreshClients();
  });
  if (refreshTimer === null) {
    refreshTimer = setInterval(() => { if (!document.hidden && devicesShown()) refreshClients(); }, REFRESH_MS);
    document.addEventListener("visibilitychange", () => { if (!document.hidden && devicesShown()) refreshClients(); });
  }
}

/** '기기 연결' 탭이 지금 보이는가(사이드바 활성 탭). */
function devicesShown() {
  const section = document.getElementById("tab-devices");
  return Boolean(section && section.classList.contains("active"));
}

/** GET /api/server/runtime의 client_list로 목록을 다시 그린다. 서버가 꺼져 있으면 빈 목록. 실패는 조용히 넘긴다(다음 주기에 다시 읽는다). */
async function refreshClients() {
  const seq = ++refreshSeq;
  let data;
  try {
    data = await api.get("/api/server/runtime");
  } catch (_) {
    return;
  }
  if (seq !== refreshSeq) return;
  renderClients(data && data.running && Array.isArray(data.client_list) ? data.client_list : []);
}

/** 연결된 기기 줄들 — 이름(사용자 데이터)·종류·접속 시각, 주소는 줄의 풍선 도움말. 비면 "연결된 기기 없음". 서명이 같으면 다시 만들지 않는다.
 *  첫 응답 전에는 부르지 않는다(빈 칸 — listSig ""는 어떤 목록과도 달라 첫 응답은 빈 목록이어도 그린다). */
function renderClients(list) {
  const box = document.getElementById("dev-clients");
  if (!box) return;
  const items = list.map((raw) => {
    const c = raw && typeof raw === "object" ? raw : {};
    return { name: clientDisplayName(c), kind: clientKindLabel(c.kind), host: c.host || "-", ago: connectedAgoText(c.age_sec) };
  });
  const sig = JSON.stringify(items);
  if (sig === listSig) return;
  listSig = sig;
  box.replaceChildren();
  if (!items.length) {
    const empty = document.createElement("div");
    empty.className = "muted";
    empty.textContent = t("연결된 기기 없음");
    box.append(empty);
    return;
  }
  for (const it of items) {
    const row = document.createElement("div");
    row.className = "row dev-client";
    row.title = `${it.kind} · ${it.host} · ${it.ago}`;
    const name = document.createElement("span");
    name.className = "grow";
    name.dataset.userText = "";        // 기기가 보낸 이름 — 기본 화면 글 검사에서 뺀다(스펙 §9-1)
    name.textContent = it.name;
    const kind = document.createElement("span");
    kind.className = "muted";
    kind.textContent = it.kind;
    const ago = document.createElement("span");
    ago.className = "muted";
    ago.textContent = it.ago;
    row.append(name, kind, ago);
    box.append(row);
  }
}

// ── 모듈 계약(main.js) — 다른 기기 접속 카드(devices/remote.js)로 넘긴다 ──────────────
/** 설정 로드 값 중 이 탭 몫(다른 기기 접속 허용·두 바인드 주소·접속 토큰 상태)을 카드에 반영한다(있는 키만). */
export function applyConfig(data) {
  remote.applyConfig(data);
}

/** 이 탭의 저장 키(ALLOW_REMOTE·MAIN_SERVER_HOST·AUDIO_SERVER_HOST). 접속 토큰은 싣지 않는다. 순수 읽기. */
export function collectConfig() {
  return remote.collect();
}

/** 적용 전 검사(바꾼 바인드 주소가 주소 모양인가). 문제면 [{message, reveal}]. */
export function validateConfig() {
  return remote.validate();
}

/** 저장 결과 — 저장한 바인드 주소를 다른 기기 접속 카드의 새 기준으로 삼는다(바꾼 값만 검사하는 규칙). */
export function onSaved(result) {
  remote.onSaved(result);
}
