// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/client_list.js
// 접속한 기기 표시 규칙(스펙 2026-10-13 connected-clients-list) — GET /api/server/runtime의 client_list 항목
// {name, kind, host, local, age_sec}를 사람 말로 바꾼다. 기기가 보낸 이름은 사용자 데이터라 부르는 쪽이 textContent·title로만 넣는다.
// 부르는 곳: tabs/monitoring.js(상태 카드 "연결된 캐릭터 앱:" 줄 — clientDisplayName), tabs/devices.js('연결된 기기' 카드 — clientBaseName과
// 따로 둔 "(이 컴퓨터)"). 탭 모듈을 import하지 않는다.
// 기기 종류 이름은 용어대로 PC·안경(스펙 2026-10-13 control-panel-ui §4-4).
// EN: Display rules for connected clients (name, kind, "connected … ago") shared by the home status card's "Connected character
//     apps:" line and the devices tab. Callers must insert device names as text only.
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

/** 기기 이름 — 기기가 보낸 이름, 없으면 안경은 "안경"·그 밖은 접속 주소. "(이 컴퓨터)"는 붙이지 않는다(기기 연결 탭은 이름 칸 밖에 따로 둔다).
 *  c는 객체(부르는 쪽이 정규화). */
export function clientBaseName(c) {
  return (typeof c.name === "string" && c.name) ? c.name
    : (c.kind === "glass") ? t("안경") : (c.host || t("알 수 없는 기기"));
}

/** 표시 이름 — clientBaseName에, 이 컴퓨터(루프백)면 "(이 컴퓨터)"를 붙인다(홈 상태 카드 한 줄). c는 객체(부르는 쪽이 정규화). */
export function clientDisplayName(c) {
  let name = clientBaseName(c);
  if (c.local) name += ` (${t("이 컴퓨터")})`;
  return name;
}
