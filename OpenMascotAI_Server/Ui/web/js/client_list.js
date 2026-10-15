// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/client_list.js
// 접속한 기기 표시 규칙(스펙 2026-10-13 connected-clients-list) — GET /api/server/runtime의 client_list 항목
// {name, kind, host, local, age_sec}를 사람 말로 바꾼다. 기기가 보낸 이름은 사용자 데이터라 부르는 쪽이 textContent·title로만 넣는다.
// 부르는 곳: tabs/monitoring.js(상태 카드 "연결된 캐릭터 앱:" 줄 — clientDisplayName·clientTooltip), tabs/devices.js('연결된 기기' 카드 —
// clientBaseName과 따로 둔 "(이 컴퓨터)"(clientHere), 이름이 우리 글인지(clientNameIsOurs), clientTooltip). 탭 모듈을 import하지 않는다.
// 기기 종류 이름은 용어대로 PC·안경(스펙 2026-10-13 control-panel-ui §4-4). 이름 없는 이 컴퓨터(루프백)는 "이 컴퓨터"(따로 표시 없이 — 예전
// "127.0.0.1 (이 컴퓨터)"), 이 컴퓨터에서 붙은 기기의 풍선 도움말에는 루프백 주소를 쓰지 않는다(5b 마무리).
// EN: Display rules for connected clients (name, kind, "connected … ago", tooltip) shared by the home status card's "Connected
//     character apps:" line and the devices tab. A nameless local client is "This computer"; local tooltips leave out the loopback
//     address. Callers must insert device names as text only.
// ──────────────────────────────────────────────────────────────────────────────
import { t } from "./i18n.js";

/** 접속 시간 문구 — age_sec(초)를 방금/N분 전/N시간 전/N일 전으로. */
export function connectedAgoText(sec) {
  const s = Math.max(0, Number(sec) || 0);
  if (s < 60) return t("방금 접속");
  if (s < 3600) return t("{0}분 전 접속", Math.floor(s / 60));
  if (s < 86400) return t("{0}시간 전 접속", Math.floor(s / 3600));
  return t("{0}일 전 접속", Math.floor(s / 86400));
}

/** 기기 종류 라벨 — pc는 "PC"(한글 없음, 번역 불필요), glass는 안경, 그 밖은 알 수 없는 기기. */
export function clientKindLabel(kind) {
  if (kind === "pc") return "PC";
  if (kind === "glass") return t("안경");
  return t("알 수 없는 기기");
}

/** 기기가 이름을 보냈는가. c는 객체(부르는 쪽이 정규화). */
function hasName(c) {
  return typeof c.name === "string" && c.name !== "";
}

/** 기기 이름 — 기기가 보낸 이름, 없으면 안경은 "안경", 이 컴퓨터(루프백)는 "이 컴퓨터", 그 밖은 접속 주소. "(이 컴퓨터)"는 붙이지 않는다
 *  (clientHere — 기기 연결 탭은 이름 칸 밖에 따로 둔다). 이 컴퓨터를 거쳐 붙은 안경(adb 포트 넘기기 — 루프백으로 보인다)은 "안경"으로 둔다.
 *  c는 객체(부르는 쪽이 정규화). */
export function clientBaseName(c) {
  if (hasName(c)) return c.name;
  if (c.kind === "glass") return t("안경");
  if (c.local) return t("이 컴퓨터", { ctx: "기기 이름" });
  return c.host || t("알 수 없는 기기");
}

/** 이름(clientBaseName)이 우리 글인가 — 기기가 보낸 이름·접속 주소가 아니면 참(기본 화면 글 검사에 넣는다 — data-user-text를 달지 않는다). */
export function clientNameIsOurs(c) {
  return !hasName(c) && (c.kind === "glass" || Boolean(c.local) || !c.host);
}

/** 이름 뒤에 "(이 컴퓨터)"를 붙이는가 — 이 컴퓨터에서 붙었고 이름이 "이 컴퓨터"가 아닐 때(기기가 보낸 이름·안경). */
export function clientHere(c) {
  return Boolean(c.local) && (hasName(c) || c.kind === "glass");
}

/** 표시 이름 — clientBaseName에, clientHere면 "(이 컴퓨터)"를 붙인다(홈 상태 카드 한 줄). c는 객체(부르는 쪽이 정규화). */
export function clientDisplayName(c) {
  let name = clientBaseName(c);
  if (clientHere(c)) name += ` (${t("이 컴퓨터")})`;
  return name;
}

/** 줄 풍선 도움말 — "종류 · 접속 주소 · 접속 시각". 이 컴퓨터에서 붙은 기기는 주소를 뺀다(루프백 주소는 사용자에게 뜻이 없다). */
export function clientTooltip(c) {
  const parts = [clientKindLabel(c.kind)];
  if (!c.local) parts.push(c.host || "-");
  parts.push(connectedAgoText(c.age_sec));
  return parts.join(" · ");
}
