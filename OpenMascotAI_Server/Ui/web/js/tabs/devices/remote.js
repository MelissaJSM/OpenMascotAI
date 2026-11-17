// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/devices/remote.js
// '기기 연결' 탭 "다른 기기에서 접속" 카드(보안 S2 2단계, 결정 G4 — 관리 패널 2단계에서 모니터링 탭에서 옮김, 기본 화면은 스펙 2026-10-13
// control-panel-ui §4-4·§8) — 설명서 server/devices.md "다른 기기에서 접속" 절의 화면.
//   · [다른 기기에서 접속 허용] 토글과 두 바인드 주소(메인 서버·음성 파일 서버)는 설정 키라 [설정 적용]으로 저장된다(재시작 필요).
//     서버(config_service.apply_allow_remote)는 같은 요청에서 바꾼 주소가 토글보다 이기므로, 폼이 늘 토글과 같은 주소를 보내게
//     한다 — 끄면 주소 칸을 비활성화하고 127.0.0.1로, 켜면 저장돼 있던 다른 기기용 주소(없으면 0.0.0.0)로 채운다. 켜 둔 동안
//     직접 넣은 LAN 주소는 그대로 저장된다. 바꾼 주소가 IP·컴퓨터 이름 모양이 아니면 적용을 막는다(서버가 뜨지 못한다) — 관리 서버의
//     PUT /api/config도 같은 규칙(config_service.host_issue)으로 바꾼 값을 거부한다(7단계 최종 검토 — 이 화면만 보던 규칙이었다).
//     두 주소 칸은 '고급 설정 보기'를 켜야 보이는 '받을 주소' 카드(hostsCardHtml)에 있다 — 설정 키 단계는 기본(levels.js — 기본 화면의 토글이
//     바꿔 쓰는 값)이라 숨긴 값 알림에는 세지 않고, 직접 정한 주소는 아래 '캐릭터 앱에 넣을 주소'가 그 주소만 보여 준다.
//   · "캐릭터 앱에 넣을 주소" — GET /api/config의 LAN_ADDRESSES(이 PC의 사설 IPv4 — [{address, interface, primary}], 서버가 기본 경로 주소를
//     맨 앞에 primary로)를 주소마다 어댑터 이름(Wi-Fi·이더넷·VPN 이름 — data-user-text)과 [복사]로 보인다. 둘 이상이면 primary에 '보통 이것'과
//     VPN 안내 한 줄. 받을 주소를 특정 주소로 정해 두었으면(고급) 그 주소만 — 그 사실과 바꾸는 곳 한 줄("'고급 설정 보기'를 켜고 '받을 주소'
//     카드에서", 고급을 켜 두었으면 "아래 '받을 주소' 카드에서"), 그 주소가 이 컴퓨터의 주소 목록에 없으면 찾지 못했다는 경고로. 저장된 설정이
//     아직 이 컴퓨터만 받으면 그 사실과 할 일 한 줄(토글을 켜 두었으면 "[설정 적용]을 누르면 …").
//     주소·어댑터 이름은 진단 정보 복사·진단 묶음에 싣지 않는다(이 화면에서만).
//   · 카드 제목 줄 오른쪽의 [방화벽 여는 방법 ↗]는 설명서 "방화벽 열기"(docs.docUrl("firewall") — 현재 언어의 깃북 페이지)를 새 창으로 연다
//     (토글 줄 끝에 두면 긴 설명 문구 때문에 줄바꿈돼 왼쪽으로 내려간다 — 2026-10-12 playwright 실측).
//     프로그램이 방화벽을 대신 등록하지는 않는다(사용자 결정 2026-10-12, 스펙 firewall-guide §1). 언어 전환은 페이지 새로 읽기라
//     렌더 시점의 언어면 된다.
//   · 접속 코드(예전 이름 '접속 토큰' — 서버 키·DOM id는 그대로)는 [설정 적용]을 거치지 않는다(재시작 없음 — 메인 서버가 요청마다 읽는다).
//     [만들기]는 브라우저 crypto로 32자(영문·숫자·. _ ~ -)를 만들어 PUT /api/access-token하고, 원문은 그 자리에서만 보여 준다([복사]).
//     닫으면 화면에서 지우고 끝 4자 힌트만 남는다(저장된 코드를 다시 볼 API는 없다). [끄기]는 패널 안 창으로 확인 뒤 DELETE(이미 켜져 있을 때의
//     [새로 만들기]도 창으로 먼저 묻는다 — dialog.js, 창 글은 rotateTokenDialog·tokenOffDialog). 꺼져 있는데 서버가 다른 기기를
//     받거나(저장된 허용) 적용하면 받게 되면(토글) 경고 — 지금 받는지·[설정 적용]을 누르면 어떻게 되는지를 저장값과 토글로 가려 말한다(둘이
//     어긋난 말을 하지 않게). 경고는 늘 있는 알림 영역(role=status) 안이라 화면 낭독기가 바뀔 때 읽는다. 이미 연결된 다른 기기는 다시 접속할
//     때까지 그대로다. 코드 원문은 설정 저장 본문(collect)·로그·알림·콘솔에 싣지 않는다. 요청 중에는 두 코드 버튼([만들기]·[끄기])을 함께
//     공용 js/busy.js로 바쁨(aria-disabled — 포커스 유지 — 요청이 겹치지 않게), 누른 버튼이 숨으면 짝 버튼으로 포커스를 옮긴다(키보드 사용자가
//     body로 떨어지지 않게). 원문 [복사]는 공용 js/clipboard.js — 막혀 있으면 대체 경로 뒤 포커스를 [복사]로 되돌리고, 그것도 실패할 때만 칸을
//     골라 둔다(Ctrl+C).
// 부르는 곳: tabs/devices.js(cardHtml·hostsCardHtml·init, 모듈 계약 collectConfig/applyConfig/validateConfig/onSaved를 이리로 넘긴다).
// DOM id는 mon-* 그대로 — 다른 코드·CSS·테스트가 쓴다(2단계에서 탭만 옮김). 새 칸만 dev-*.
// EN: "Connecting from other devices" card — the Allow toggle (Apply-saved; the two bind addresses live in the advanced "Listening
//     addresses" card and always follow the toggle), the addresses to enter in the character app (LAN_ADDRESSES with adapter names,
//     a copy button each, "usually this one", a VPN hint, a note when a fixed listening address is set — or missing on this PC),
//     and the access code: created in the browser (crypto, 32 chars), PUT right away, shown once with a copy button and then reduced
//     to its last-four hint; with no code, a warning in an always-present status region says whether anyone can connect now or
//     after [Apply settings] (saved value vs. toggle); turning it off asks first, and the two code buttons lock each other while a
//     request runs. The code never goes into the settings body, logs, notices or the console log. A "How to open the firewall"
//     link on the right of the card title opens the manual page (docs.docUrl) in a new window.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { isBusy, setBusy } from "../../busy.js";
import { confirmDialog } from "../../dialog.js";
import * as dirty from "../../dirty.js";
import { copyText } from "../../clipboard.js";
import { CLIENT_SCREENS } from "../../client_screens.js";
import { settingAttrs } from "../../levels.js";
import { revealField } from "../../num_field.js";
import { language, t, tErr } from "../../i18n.js";
import { docUrl } from "../../docs.js";
import { isAdvanced } from "../../view.js";

// 접속 코드 문자 집합 — 서버 config_service._ACCESS_TOKEN_RE([A-Za-z0-9._~-])와 같다(URL 쿼리·Bearer 머리글에 그대로 실린다)
const TOKEN_CHARS = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789._~-";
const TOKEN_LENGTH = 32;
const ANY_HOST = "0.0.0.0";        // 다른 기기에서 접속 허용 — 모든 네트워크(서버 REMOTE_BIND_HOST)
const LOCAL_HOST = "127.0.0.1";    // 이 컴퓨터만(서버 LOCAL_BIND_HOST)
// 주소 칸 두 개 — 설정 키·칸 id·라벨(원문 키 — 그릴 때 t())·포트 키
const HOSTS = [
  { key: "MAIN_SERVER_HOST", id: "mon-main-host", label: "메인 서버 주소", port: "MAIN_SERVER_PORT" }, // loc-key
  { key: "AUDIO_SERVER_HOST", id: "mon-audio-host", label: "음성 파일 서버 주소", port: "AUDIO_SERVER_PORT" }, // loc-key
];

let report = () => {};             // 결과 한 줄(서버 기록 + 사이드바 알림) — init이 받는다
let savedHosts = {};               // 마지막으로 불러온 주소(키 → 값) — 바꾼 값만 검사한다
let remoteHosts = {};              // 다른 기기용으로 저장돼 있던 주소 — 끈 뒤 다시 켜면 되살린다
let tokenSet = false;              // GET /api/config의 SERVER_ACCESS_TOKEN_SET(이번 세션의 만들기·끄기로 갱신)
let tokenHint = "";                // 끝 4자 힌트(••••abcd)
let lanAddresses = [];             // GET /api/config의 LAN_ADDRESSES — [{address, interface, primary}]
let lanKnown = false;              // LAN_ADDRESSES를 받았는가(옛 서버는 싣지 않는다) — 정해 둔 받을 주소가 목록에 없다는 경고는 받았을 때만
let savedAllow = null;             // 저장된 ALLOW_REMOTE(불러오기·저장 뒤) — 주소 줄의 "지금은 이 컴퓨터만" 안내·접속 코드 경고
let mainPort = "";                 // 저장된 MAIN_SERVER_PORT — 캐릭터 앱에 넣을 포트
let addressSig = "";               // 지금 그려진 주소 목록의 서명 — 같으면 다시 만들지 않는다(글자 선택·포커스 유지)

/**
 * 바인드 주소가 이 컴퓨터만 받는 주소인가 — 서버 access_guard.bind_allows_remote의 반대와 같은 규칙(검토 W3 #3): 앞뒤 공백·대소문자·
 * 대괄호를 떼고 localhost, IPv4 127.0.0.0/8(앞자리 0·256 이상은 IP가 아니다), IPv6 ::1의 모든 표기와 IPv4 대응(::ffff:127.x.x.x),
 * 영역 표기(%n)는 떼고 본다. 빈 값·0.0.0.0·LAN 주소·이름은 아니다.
 */
export function isLoopback(host) {
  let v = String(host ?? "").trim().toLowerCase();
  if (v.startsWith("[") && v.endsWith("]")) v = v.slice(1, -1);
  if (v === "localhost") return true;
  return isLoopbackIPv4(v) || isLoopbackIPv6(v);
}

/** 점 네 마디 IPv4 → 숫자 네 개, 아니면 null — 마디마다 0~255, 앞자리 0 금지(파이썬 ipaddress와 같다). */
function ipv4Parts(v) {
  const parts = String(v).split(".");
  if (parts.length !== 4 || !parts.every((p) => /^(0|[1-9]\d{0,2})$/.test(p) && Number(p) <= 255)) return null;
  return parts.map(Number);
}

/** IPv4 루프백(127.0.0.0/8)인가. */
function isLoopbackIPv4(v) {
  const p = ipv4Parts(v);
  return Boolean(p) && p[0] === 127;
}

/** 사설 IPv4(10/8·172.16/12·192.168/16)인가 — 서버 lan_addresses.is_private_ipv4와 같은 범위(LAN_ADDRESSES가 고르는 주소). */
function isPrivateIPv4(v) {
  const p = ipv4Parts(String(v ?? "").trim());
  return Boolean(p) && (p[0] === 10 || (p[0] === 172 && p[1] >= 16 && p[1] <= 31) || (p[0] === 192 && p[1] === 168));
}

/** IPv6 글 → 16비트 묶음 8개, 아니면 null — ::·끝의 IPv4 표기(::ffff:127.0.0.1)를 펼친다. */
function ipv6Groups(v) {
  let text = v;
  const tail = text.slice(text.lastIndexOf(":") + 1);
  if (tail.includes(".")) {                     // 끝이 IPv4 표기면 16비트 두 묶음으로 바꾼다
    const p = ipv4Parts(tail);
    if (!p) return null;
    text = text.slice(0, text.length - tail.length) + ((p[0] << 8) | p[1]).toString(16) + ":" + ((p[2] << 8) | p[3]).toString(16);
  }
  const halves = text.split("::");
  if (halves.length > 2) return null;
  const head = halves[0] ? halves[0].split(":") : [];
  const back = halves.length === 2 && halves[1] ? halves[1].split(":") : [];
  if (![...head, ...back].every((g) => /^[0-9a-f]{1,4}$/.test(g))) return null;
  const missing = 8 - head.length - back.length;
  if (halves.length === 1 ? missing !== 0 : missing < 1) return null;
  return [...head, ...Array(halves.length === 2 ? missing : 0).fill("0"), ...back].map((g) => parseInt(g, 16));
}

/** IPv6 루프백인가 — ::1의 모든 표기, 또는 IPv4 대응 주소의 127.0.0.0/8(::ffff:127.x.x.x). 영역 표기(%n)는 떼고 본다. */
function isLoopbackIPv6(v) {
  if (!v.includes(":")) return false;
  const g = ipv6Groups(v.includes("%") ? v.slice(0, v.indexOf("%")) : v);
  if (!g) return false;
  if (g.slice(0, 7).every((x) => x === 0) && g[7] === 1) return true;
  return g.slice(0, 5).every((x) => x === 0) && g[5] === 0xffff && (g[6] >> 8) === 127;
}

/** 카드 HTML — 고정 문구뿐(주소 목록·코드 상태는 applyConfig·renderAddresses·renderToken이 값으로 넣는다). 두 주소 칸은 hostsCardHtml. */
export function cardHtml() {
  return `
    <div class="card" id="mon-remote">
      <div class="row card-head"><h3>${t("다른 기기에서 접속")}</h3><span class="spacer"></span>
        <a class="docs-inline" href="${docUrl("firewall", language())}" target="_blank" rel="noopener"
           title="${t("서버 컴퓨터의 방화벽에서 3545·3546 포트를 여는 방법(Windows·Windows 서버·우분투)을 설명서에서 봅니다")}">${t("방화벽 여는 방법")} ↗</a></div>
      <div class="row" ${settingAttrs("MAIN_SERVER_HOST", "AUDIO_SERVER_HOST")}>
        <label><input type="checkbox" id="mon-allow-remote"> ${t("다른 기기에서 접속 허용")}</label>
      </div>
      <div class="card-note">${t("켜고 [설정 적용]을 누르면 서버가 다시 시작되고, 같은 네트워크의 다른 기기(다른 PC·안경)도 캐릭터 앱으로 접속할 수 있습니다. 끄면 이 컴퓨터의 캐릭터 앱만 접속합니다.")}</div>
      <div class="card-sub" id="dev-address-box">
        <h4>${t("캐릭터 앱에 넣을 주소")}</h4>
        <div id="dev-addresses" class="dev-addresses"></div>
        <div id="dev-address-note" class="card-note">${t("캐릭터 앱 설정 창 '{0}' 탭의 '{1}' 칸에 넣으세요", t(CLIENT_SCREENS.serverTab), t(CLIENT_SCREENS.serverIp))}<span id="dev-address-port"></span></div>
        <div id="dev-vpn-hint" class="card-note" hidden>${t("VPN을 쓰고 있다면 VPN이 아닌 Wi-Fi나 이더넷 쪽 주소를 넣으세요")}</div>
        <div id="dev-address-fixed" class="card-note" hidden></div>
        <div id="dev-address-off" class="card-note" hidden></div>
      </div>
      <div class="row card-sub">
        <h4>${t("접속 코드")}</h4>
        <span id="mon-token-state" class="muted"></span><span class="spacer"></span>
        <button type="button" id="mon-token-create">${t("만들기")}</button>
        <button type="button" id="mon-token-off" class="danger" hidden>${t("끄기")}</button>
      </div>
      <div id="dev-code-warn-live" role="status"><div id="dev-code-warn" class="card-note card-warn" hidden></div></div>
      <div id="mon-token-reveal" class="token-reveal" role="group" aria-label="${t("새 접속 코드")}" hidden>
        <div class="row">
          <input type="text" id="mon-token-value" class="grow" readonly spellcheck="false" autocomplete="off"
                 aria-label="${t("새 접속 코드")}" aria-describedby="mon-token-reveal-note">
          <button type="button" id="mon-token-copy" class="accent" aria-describedby="mon-token-reveal-note">${t("복사")}</button>
          <button type="button" id="mon-token-close">${t("닫기")}</button>
        </div>
        <div id="mon-token-reveal-note" class="muted">${t("이 코드는 지금만 볼 수 있습니다 — 복사해서 다른 기기의 캐릭터 앱 설정 창 '{0}' 탭에 넣으세요. 닫으면 끝 네 글자만 남습니다.", t(CLIENT_SCREENS.serverTab))}</div>
      </div>
      <div class="card-note">${t("접속 코드를 켜면 다른 기기는 코드를 알아야 접속할 수 있습니다. 이 컴퓨터의 캐릭터 앱은 코드 없이 접속합니다. 켜고 끄는 데 다시 시작은 필요 없고, 이미 연결된 기기는 다시 접속할 때부터 코드를 확인합니다.")}</div>
    </div>`;
}

/** '받을 주소' 카드 HTML(고급 — '고급 설정 보기'를 켜야 보인다) — 메인 서버·음성 파일 서버가 받을 주소 칸과 0.0.0.0 안내. 고정 문구뿐. */
export function hostsCardHtml() {
  // 칸 묶음마다 설정 키 표시(levels.js settingAttrs — 칸 정의 f.key). 두 키 모두 기본 단계(토글이 바꿔 쓰는 값)라 카드에만 data-level을 단다
  const hostField = (f) => `<div class="field" ${settingAttrs(f.key)}><label for="${f.id}">${t(f.label)}</label>` +
    `<input type="text" id="${f.id}" style="width:150px" spellcheck="false" autocomplete="off" aria-describedby="mon-host-reason">` +
    `<span id="${f.id}-port" class="field-unit"></span></div>`;
  return `
    <div class="card" id="dev-hosts-card" data-level="advanced">
      <h3>${t("받을 주소")}</h3>
      <div class="row">${HOSTS.map(hostField).join("")}<span id="mon-host-reason" class="num-reason"></span></div>
      <div class="card-note">${t("0.0.0.0은 이 컴퓨터의 모든 네트워크에서 받는다는 뜻이고, 127.0.0.1은 이 컴퓨터만 받는다는 뜻입니다. '다른 기기에서 접속 허용'이 두 칸을 함께 바꿉니다.")}</div>
    </div>`;
}

/** 토글·주소 칸·코드 버튼을 배선한다. opts.report(message, css) — 결과 한 줄(서버 기록 + 사이드바 알림). */
export function init(opts = {}) {
  if (typeof opts.report === "function") report = opts.report;
  document.getElementById("mon-allow-remote").addEventListener("change", onToggle);
  for (const h of HOSTS) {
    document.getElementById(h.id).addEventListener("change", () => renderHostReason());
  }
  document.getElementById("mon-token-create").addEventListener("click", createToken);
  document.getElementById("mon-token-off").addEventListener("click", turnTokenOff);
  document.getElementById("mon-token-copy").addEventListener("click", copyToken);
  document.getElementById("mon-token-close").addEventListener("click", () => closeReveal(true));
  document.getElementById("mon-token-reveal").addEventListener("keydown", (e) => {
    if (e.key === "Escape") { e.preventDefault(); closeReveal(true); }
  });
  // '고급 설정 보기'를 켜고 끄면 정해 둔 받을 주소 안내가 가리키는 곳("'고급 설정 보기'를 켜고 …"·"아래 …")이 달라진다
  window.addEventListener("oma:view-changed", () => renderAddresses());
  renderToken();
  renderAddresses();
}

/** 토글을 사용자가 바꿨다 — 주소 칸을 토글에 맞춰 채우고(서버 규칙과 같게) 미적용 판정·주소 줄 안내·코드 경고를 다시 본다. */
function onToggle() {
  const allow = document.getElementById("mon-allow-remote").checked;
  for (const h of HOSTS) {
    const input = document.getElementById(h.id);
    if (allow) {
      if (isLoopback(input.value)) input.value = remoteHosts[h.key] || ANY_HOST;
    } else {
      if (!isLoopback(input.value) && input.value.trim()) remoteHosts[h.key] = input.value.trim();
      input.value = LOCAL_HOST;
    }
  }
  syncHostFields();
  renderHostReason();
  renderAddresses();
  renderToken();
  dirty.recheck();
}

/** 토글이 꺼져 있으면 주소 칸을 비활성화한다(끈 동안은 127.0.0.1 고정 — 직접 넣은 주소가 토글보다 이기지 않게). */
function syncHostFields() {
  const allow = document.getElementById("mon-allow-remote").checked;
  for (const h of HOSTS) document.getElementById(h.id).disabled = !allow;
}

/**
 * 주소 하나의 문제(번역된 사유) 또는 null — IPv4·IPv6·컴퓨터 이름(영문·숫자·- 마디를 .으로 이음, 253자까지) 모양만 받는다.
 * 빈 값도 문제다(서버가 어느 주소로 뜰지 알 수 없다). 관리 서버의 config_service.host_issue가 같은 규칙이다(정적 테스트가 대조한다 — 하나를
 * 고치면 다른 쪽도).
 */
function hostProblem(value) {
  const v = String(value ?? "").trim();
  if (!v) return t("주소를 넣으세요");
  const inner = v.startsWith("[") && v.endsWith("]") ? v.slice(1, -1) : v;
  if (inner.includes(":")) {
    return inner.split(":").length >= 3 && /^[0-9A-Fa-f:.]+(%[0-9A-Za-z]+)?$/.test(inner)
      ? null : t("IPv6 주소 형식이 아닙니다");
  }
  if (/^[\d.]+$/.test(v)) {
    const ok = v.split(".").length === 4 && v.split(".").every((p) => /^\d{1,3}$/.test(p) && Number(p) <= 255);
    return ok ? null : t("IP 주소 형식이 아닙니다 — 예: 0.0.0.0, 192.168.0.10");
  }
  const label = /^[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?$/;
  return v.length <= 253 && v.split(".").every((p) => label.test(p))
    ? null : t("주소는 IP 주소(예: 0.0.0.0, 192.168.0.10)나 컴퓨터 이름만 쓸 수 있습니다");
}

/** 바꾼 주소 칸의 문제 목록 [{h, input, problem}] — 저장돼 있던 값을 그대로 둔 칸은 보지 않는다(막지 않는다). 끈 동안은 없음. */
function hostProblems() {
  if (!document.getElementById("mon-allow-remote").checked) return [];
  const out = [];
  for (const h of HOSTS) {
    const input = document.getElementById(h.id);
    if (input.value.trim() === String(savedHosts[h.key] ?? "").trim()) continue;
    const problem = hostProblem(input.value);
    if (problem) out.push({ h, input, problem });
  }
  return out;
}

/** 주소 칸 옆 사유 줄과 칸 테두리를 다시 그린다. */
function renderHostReason() {
  const reason = document.getElementById("mon-host-reason");
  const problems = hostProblems();
  for (const h of HOSTS) {
    document.getElementById(h.id).classList.toggle("bad", problems.some((p) => p.h === h));
  }
  if (!reason) return;
  reason.classList.toggle("bad", problems.length > 0);
  reason.textContent = problems.map((p) => t("{0}: {1}", t(p.h.label), p.problem)).join(" · ");
}

// ── 캐릭터 앱에 넣을 주소 ────────────────────────────────────────────────────────
/** 받을 주소(저장값)가 특정 주소인가 — 0.0.0.0·::(모든 네트워크)·이 컴퓨터만·빈 값이 아니면 그 주소로만 받는다. */
function fixedHost() {
  const v = String(savedHosts.MAIN_SERVER_HOST ?? "").trim();
  return v && v !== ANY_HOST && v !== "::" && v !== "[::]" && !isLoopback(v) ? v : "";
}

/**
 * 주소 목록을 그린다 — 주소마다 주소·어댑터 이름(사용자 데이터 — textContent)·(둘 이상이면 첫 줄에)'보통 이것'·[복사]. 받을 주소를 특정
 * 주소로 정해 두었으면 그 주소만(아래 안내 줄이 그 사실과 바꾸는 곳을 말한다). 서명이 같으면 다시 만들지 않는다. 주소가 없으면 할 일 한 줄.
 * 아래 안내 줄(포트·VPN·정해 둔 받을 주소·이 컴퓨터만)은 매번 맞춘다.
 */
function renderAddresses() {
  const box = document.getElementById("dev-addresses");
  if (!box) return;
  const fixed = fixedHost();
  const found = lanAddresses.find((a) => a.address === fixed);
  const list = fixed ? [{ address: fixed, interface: (found || {}).interface || "", primary: true }] : lanAddresses;
  const sig = JSON.stringify([fixed, list]);
  if (sig !== addressSig) {
    addressSig = sig;
    box.replaceChildren();
    if (!list.length) {
      const empty = document.createElement("div");
      empty.className = "muted";
      empty.textContent = t("이 컴퓨터의 네트워크 주소를 찾지 못했습니다 — 네트워크(Wi-Fi·랜선) 연결을 확인하세요");
      box.append(empty);
    }
    for (const a of list) {
      const row = document.createElement("div");
      row.className = "row dev-address";
      const addr = document.createElement("code");
      addr.dataset.userText = "";          // 이 PC의 주소·어댑터 이름 — 기본 화면 글 검사에서 뺀다(스펙 §9-1)
      addr.textContent = a.address;
      const iface = document.createElement("span");
      iface.className = "muted";
      iface.dataset.userText = "";
      iface.textContent = a.interface || "";
      row.append(addr, iface);
      if (a.primary && list.length > 1) {
        const usual = document.createElement("span");
        usual.className = "dev-usual";
        usual.textContent = t("보통 이것");
        row.append(usual);
      }
      const spacer = document.createElement("span");
      spacer.className = "spacer";
      const copy = document.createElement("button");
      copy.type = "button";
      copy.textContent = t("복사");
      copy.setAttribute("aria-label", t("{0} 복사", a.address));
      copy.addEventListener("click", () => copyAddress(a.address, copy));
      row.append(spacer, copy);
      box.append(row);
    }
  }
  document.getElementById("dev-address-port").textContent = mainPort ? " " + t("(포트 {0})", mainPort) : "";
  document.getElementById("dev-vpn-hint").hidden = list.length < 2;
  // 정해 둔 받을 주소 — 그 사실과 바꾸는 곳(고급 '받을 주소' 카드). 사설 IPv4인데 이 컴퓨터의 주소 목록(LAN_ADDRESSES)에 없으면 찾지 못했다는
  // 경고로(네트워크가 바뀌었으면 서버가 그 주소로 뜨지 못한다). 이름·공인 주소·IPv6는 목록과 비교할 수 없어 경고하지 않는다
  const missing = Boolean(fixed) && lanKnown && !found && isPrivateIPv4(fixed);
  const advanced = isAdvanced();          // '받을 주소' 카드는 고급 전용 — 꺼져 있으면 "'고급 설정 보기'를 켜고"부터
  let fixedText = "";
  if (missing) {
    fixedText = advanced ? t("정해 둔 받을 주소를 이 컴퓨터에서 찾지 못했습니다 — 네트워크가 바뀌었으면 아래 '받을 주소' 카드에서 고치세요")
      : t("정해 둔 받을 주소를 이 컴퓨터에서 찾지 못했습니다 — 네트워크가 바뀌었으면 '고급 설정 보기'를 켜고 '받을 주소' 카드에서 고치세요");
  } else if (fixed) {
    fixedText = advanced ? t("받을 주소를 이 주소로 정해 두었습니다 — 바꾸려면 아래 '받을 주소' 카드에서 고치세요")
      : t("받을 주소를 이 주소로 정해 두었습니다 — 바꾸려면 '고급 설정 보기'를 켜고 '받을 주소' 카드에서 고치세요");
  }
  const fixedNote = document.getElementById("dev-address-fixed");
  setText(fixedNote, fixedText);
  fixedNote.classList.toggle("card-warn", missing);
  fixedNote.hidden = !fixedText;
  // 저장된 설정이 아직 이 컴퓨터만 받는다 — 토글을 켜 두었으면 [설정 적용]을 누른 뒤의 일로 말한다(코드 경고와 같은 때를 말하게)
  const allow = document.getElementById("mon-allow-remote").checked;
  const off = document.getElementById("dev-address-off");
  setText(off, savedAllow !== false ? ""
    : allow ? t("[설정 적용]을 누르면 다른 기기에서 위 주소로 접속할 수 있습니다")
      : t("지금은 이 컴퓨터만 접속할 수 있습니다 — 위에서 접속을 허용하고 [설정 적용]을 누르세요"));
  off.hidden = !off.textContent;
}

/** el의 글이 text와 다를 때만 바꾼다(같은 글을 다시 넣으면 끌어 잡은 선택·화면 낭독기 위치가 풀린다). */
function setText(el, text) {
  if (el && el.textContent !== text) el.textContent = text;
}

/** 주소 [복사] — 클립보드로(막혀 있으면 공용 도우미의 대체 경로). 복사하는 동안 바쁨(js/busy.js — 누름 무시), 결과는 사이드바 알림,
 *  포커스는 누른 버튼에 둔다. */
async function copyAddress(address, button) {
  if (isBusy(button)) return;
  setBusy(button, true);
  try {
    await copyText(address);
    report(t("주소 {0}을(를) 복사했습니다", address), "log-success");
  } catch (_) {
    report(t("복사하지 못했습니다 — 주소를 끌어 선택한 뒤 Ctrl+C로 복사하세요"), "log-warning");
  } finally {
    setBusy(button, false);
  }
  if (button && document.activeElement !== button) button.focus();
}

// ── 모듈 계약(tabs/devices.js가 그대로 넘긴다) ─────────────────────────────────────
/** 설정 로드 값 → 토글·주소·포트·코드 상태·넣을 주소(있는 키만). 토글은 서버가 계산한 ALLOW_REMOTE를 따른다. */
export function applyConfig(data) {
  if (!data) return;
  for (const h of HOSTS) {
    const input = document.getElementById(h.id);
    if (data[h.key] !== undefined && data[h.key] !== null) {
      input.value = String(data[h.key]);
      savedHosts[h.key] = input.value;
      if (!isLoopback(input.value) && input.value.trim()) remoteHosts[h.key] = input.value.trim();
    }
    const port = data[h.port];
    if (port !== undefined && port !== null) document.getElementById(`${h.id}-port`).textContent = t("포트 {0}", port);
  }
  if (typeof data.ALLOW_REMOTE === "boolean") {
    document.getElementById("mon-allow-remote").checked = data.ALLOW_REMOTE;
    savedAllow = data.ALLOW_REMOTE;
  }
  if (typeof data.SERVER_ACCESS_TOKEN_SET === "boolean") {
    tokenSet = data.SERVER_ACCESS_TOKEN_SET;
    tokenHint = String(data.SERVER_ACCESS_TOKEN_HINT || "");
  }
  if (Array.isArray(data.LAN_ADDRESSES)) {
    lanAddresses = data.LAN_ADDRESSES.filter((a) => a && typeof a.address === "string" && a.address)
      .map((a) => ({ address: a.address, interface: typeof a.interface === "string" ? a.interface : "", primary: Boolean(a.primary) }));
    lanKnown = true;
  }
  if (data.MAIN_SERVER_PORT !== undefined && data.MAIN_SERVER_PORT !== null) mainPort = String(data.MAIN_SERVER_PORT);
  syncHostFields();
  renderHostReason();
  renderToken();
  renderAddresses();
}

/** 저장 본문 몫 — 토글과 두 바인드 주소만(코드는 싣지 않는다 — PUT /api/access-token으로만). 순수 읽기(폴링이 매초 부른다). */
export function collect() {
  const out = { ALLOW_REMOTE: document.getElementById("mon-allow-remote").checked };
  for (const h of HOSTS) out[h.key] = document.getElementById(h.id).value.trim();
  return out;
}

/** 적용 전 검사 — 바꾼 주소가 주소 모양이 아니면 [{message, reveal}]. main.js가 저장을 막고 그 칸을 보인다. */
export function validate() {
  renderHostReason();
  return hostProblems().map((p) => ({ message: t("{0}: {1}", t(p.h.label), p.problem), reveal: () => revealField(p.input) }));
}

/** 저장이 끝난 뒤 — 이번에 저장한 주소·허용을 새 기준으로(바꾼 값만 검사하는 규칙, 넣을 주소 줄의 안내, 접속 코드 경고 — 이제 '지금'의 일).
 *  저장된 값은 보낸 폼(sent — main.js가 PUT 본문으로 보낸 설정, 이 카드 몫은 collect()와 같은 꼴)이다: 지금 칸을 다시 읽으면 저장하는 동안 고친
 *  주소(미적용으로 남는다)가 기준이 되어 다음 [설정 적용]이 모양 검사 없이 보냈다(7단계 최종 검토 — 'bad host!'가 저장됐다). 없으면(옛 호출) 지금 칸. */
export function onSaved(result, sent) {
  if (!result || !result.ok) return;
  const form = sent || collect();
  for (const h of HOSTS) if (form[h.key] !== undefined) savedHosts[h.key] = String(form[h.key]).trim();
  if (typeof form.ALLOW_REMOTE === "boolean") savedAllow = form.ALLOW_REMOTE;
  renderHostReason();
  renderAddresses();
  renderToken();
}

// ── 접속 코드 ─────────────────────────────────────────────────────────────────
/**
 * 접속 코드 원문 — TOKEN_CHARS에서 length자를 고른다. rand(n)은 n바이트 난수(기본 crypto.getRandomValues). 나머지 편향이 없게
 * 256을 문자 수로 나눈 나머지 위쪽 바이트는 버린다(거부 표본).
 */
export function makeToken(length = TOKEN_LENGTH, rand = (n) => crypto.getRandomValues(new Uint8Array(n))) {
  const limit = 256 - (256 % TOKEN_CHARS.length);
  const out = [];
  while (out.length < length) {
    for (const b of rand(length * 2)) {
      if (b >= limit) continue;
      out.push(TOKEN_CHARS[b % TOKEN_CHARS.length]);
      if (out.length === length) break;
    }
  }
  return out.join("");
}

/**
 * 코드 상태 줄·버튼·경고 — 켜짐이면 끝 4자 힌트와 [새로 만들기]·[끄기], 꺼짐이면 [만들기], 항목은 있는데 이 계정이 못 읽으면 그 사유.
 * 꺼져 있으면 codeWarning(지금·[설정 적용] 뒤 누구나 접속할 수 있는가)을 늘 있는 알림 영역 안의 경고 줄에. [끄기]가 포커스를 든 채 숨으면 [만들기]로.
 */
function renderToken() {
  const state = document.getElementById("mon-token-state");
  const create = document.getElementById("mon-token-create");
  const off = document.getElementById("mon-token-off");
  const warn = document.getElementById("dev-code-warn");
  if (!state || !create || !off) return;
  if (!tokenSet) state.textContent = t("꺼짐", { ctx: "접속 코드" });
  else if (tokenHint) state.textContent = t("켜짐 ({0})", tokenHint);
  else state.textContent = t("켜짐 — 이 계정에서 읽을 수 없는 코드입니다. 새로 만들거나 끄세요");
  create.textContent = tokenSet ? t("새로 만들기") : t("만들기");
  const hadOff = document.activeElement === off;
  off.hidden = !tokenSet;
  if (hadOff && off.hidden) create.focus();
  if (warn) {
    setText(warn, codeWarning());
    warn.hidden = !warn.textContent;
  }
}

/**
 * 접속 코드가 꺼져 있을 때의 경고 한 줄(없으면 "") — 서버가 지금 다른 기기를 받는가(저장된 허용 savedAllow)와 [설정 적용]을 누르면 받게 되는가
 * (토글)를 함께 본다. 둘 다 켜짐: 지금 누구나 접속할 수 있다. 저장은 켜짐인데 토글을 끔: 지금은 누구나 — [설정 적용]을 누르면 이 컴퓨터만.
 * 저장은 꺼짐인데 토글을 켬: [설정 적용]을 누르면 누구나 접속하게 된다(코드를 먼저). 주소 줄의 "지금은 이 컴퓨터만" 안내와 같은 때를 말한다.
 * 저장값을 아직 모르면 토글만 본다.
 */
function codeWarning() {
  if (tokenSet) return "";
  const toggle = document.getElementById("mon-allow-remote").checked;
  const saved = savedAllow === null ? toggle : savedAllow;
  // 무엇이 열리는지까지 말한다 — 코드가 없으면 같은 네트워크의 기기·프로그램이 캐릭터 앱처럼 접속해 대화 기록을 읽고 지우고 서버를 다시
  // 시작할 수 있다(예전 한 줄은 "누구나 접속할 수 있습니다"뿐이었다 — 2026-11-17 점검 S-3). 할 일은 이 카드의 [만들기](코드가 없을 때의 버튼 이름)
  if (saved && toggle) return t("접속 코드가 없어 같은 네트워크의 다른 기기와 프로그램 누구나 서버에 접속할 수 있습니다 — 대화 기록을 읽고 지우거나 서버를 다시 시작할 수도 있습니다. [만들기]를 눌러 접속 코드를 켜 두세요");
  if (saved) return t("지금은 접속 코드 없이 같은 네트워크의 다른 기기와 프로그램 누구나 접속할 수 있습니다(대화 기록을 읽고 지우거나 서버를 다시 시작할 수도 있습니다) — [설정 적용]을 누르면 이 컴퓨터만 접속합니다");
  if (toggle) return t("[설정 적용]을 누르면 같은 네트워크의 다른 기기와 프로그램 누구나 접속할 수 있게 됩니다(대화 기록을 읽고 지우거나 서버를 다시 시작할 수도 있습니다) — [만들기]로 접속 코드를 먼저 켜 두세요");
  return "";
}

/** 접속 코드 두 버튼([만들기]·[끄기])을 함께 바쁨으로 두거나 푼다(js/busy.js — 포커스 유지) — 한 요청이 도는 동안 다른 쪽을 눌러 요청이
 *  겹치지 않게(누름은 각 함수의 isBusy 검사가 무시한다). */
function lockCodeButtons(on) {
  for (const id of ["mon-token-create", "mon-token-off"]) setBusy(document.getElementById(id), on);
}

/**
 * [만들기]/[새로 만들기] — 이미 켜져 있으면 바꿀지 먼저 묻는다. 브라우저에서 만든 원문을 PUT /api/access-token으로 저장하고
 * 그 자리에서만 보여 준다. 원문은 로그·알림에 싣지 않는다(알림은 서버가 준 끝 4자 힌트만).
 */
async function createToken() {
  const button = document.getElementById("mon-token-create");
  if (isBusy(button)) return;
  if (tokenSet) {
    if (!(await confirmDialog(rotateTokenDialog()))) return;
    // 창이 열린 동안 바뀌는 것 없음 — 코드 두 버튼은 요청이 하나씩이라 함께 잠기고, 코드 상태는 이 화면의 요청만 바꾼다
  }
  lockCodeButtons(true);
  const token = makeToken();
  try {
    const out = await api.put("/api/access-token", { token });
    tokenSet = true;
    tokenHint = String((out && out.hint) || "");
    renderToken();
    showReveal(token);
    report(t("접속 코드를 만들었습니다 — 지금 복사해 두세요 ({0})", tokenHint), "log-success");
  } catch (err) {
    report(t("접속 코드를 만들지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    lockCodeButtons(false);
  }
}

/** 이미 켜진 접속 코드의 [새로 만들기] 창 — 지금 코드로는 새로 접속할 수 없게 되고(이미 연결된 기기는 다시 접속할 때까지 그대로) 새 코드는
 *  한 번만 보인다는 것, 되돌릴 수 없다는 것. */
function rotateTokenDialog() {
  return {
    title: t("접속 코드를 새로 만들까요?"),
    items: [t("지금 코드로는 새로 접속할 수 없게 됩니다 — 이미 연결된 기기는 그대로지만, 다시 접속할 때 새 코드가 필요합니다."),
            t("새 코드는 만든 자리에서 한 번만 보이니 바로 복사해 두세요."),
            t("되돌릴 수 없습니다.")],
    confirm: t("새로 만들기"),
    danger: true,
  };
}

/** 접속 코드 [끄기] 창 — 지금 코드가 지워진다는 것, 다른 기기 접속이 허용돼 있거나 허용하려는 중이면 코드 없이 들어올 수 있게 된다는 것,
 *  다시 켜는 길(새 코드 — 그 버튼 [만들기]는 끈 뒤에야 화면에 나오므로 대괄호 없이 말한다. 지금 화면의 버튼은 [새로 만들기]). */
function tokenOffDialog() {
  const allow = savedAllow === true || document.getElementById("mon-allow-remote").checked;
  return {
    title: t("접속 코드를 끌까요?"),
    items: [t("지금 코드는 지워집니다."),
            allow && t("다른 기기에서 접속이 허용돼 있으면 같은 네트워크의 기기가 코드 없이 들어올 수 있습니다."),
            t("다시 켜려면 새 코드를 만들어 다른 기기에 넣어야 합니다.")],
    confirm: t("끄기"),
    danger: true,
  };
}

/** 원문 상자를 연다 — 값은 읽기 전용 칸에만 넣고, 바로 복사할 수 있게 [복사]에 포커스를 둔다. */
function showReveal(value) {
  const box = document.getElementById("mon-token-reveal");
  const input = document.getElementById("mon-token-value");
  input.value = value;
  box.hidden = false;
  input.select();
  document.getElementById("mon-token-copy").focus();
}

/** 원문 상자를 닫는다 — 화면에서 원문을 지우고 힌트만 남긴다. focusBack이면(닫기·Esc) 포커스를 [새로 만들기]로(상자와 함께 숨지 않게). */
function closeReveal(focusBack = false) {
  const input = document.getElementById("mon-token-value");
  if (input) input.value = "";
  const box = document.getElementById("mon-token-reveal");
  if (!box) return;
  const inside = box.contains(document.activeElement);
  box.hidden = true;
  if (focusBack && inside) document.getElementById("mon-token-create").focus();
}

/** [복사] — 원문 칸의 글을 클립보드로(공용 js/clipboard.js — 막혀 있으면 대체 경로, 끝나면 포커스를 [복사]로 되돌린다). 그것도 실패할 때만
 *  칸을 골라 두고 Ctrl+C 안내. 복사하는 동안 바쁨(js/busy.js). 원문은 알림에 싣지 않는다. */
async function copyToken() {
  const input = document.getElementById("mon-token-value");
  const button = document.getElementById("mon-token-copy");
  if (!input.value || isBusy(button)) return;
  setBusy(button, true);
  try {
    await copyText(input.value);
    report(t("접속 코드를 복사했습니다"), "log-success");
  } catch (_) {
    input.select();
    report(t("복사하지 못했습니다 — 칸을 선택한 뒤 Ctrl+C로 복사하세요"), "log-warning");
  } finally {
    setBusy(button, false);
  }
}

/** [끄기] — 확인 뒤 DELETE /api/access-token. 다른 기기 접속이 열려 있거나(저장값) 열 참이면(토글) 코드 없이 들어올 수 있게 된다는 것을 알린다. */
async function turnTokenOff() {
  const button = document.getElementById("mon-token-off");
  if (isBusy(button)) return;
  if (!(await confirmDialog(tokenOffDialog()))) return;
  // 창이 열린 동안 바뀌는 것 없음 — 코드 두 버튼은 요청이 하나씩이라 함께 잠기고, 접속 허용은 [설정 적용](창이 막는다)으로만 바뀐다
  lockCodeButtons(true);
  try {
    await api.del("/api/access-token");
    tokenSet = false;
    tokenHint = "";
    closeReveal();
    renderToken();
    report(t("접속 코드를 껐습니다"), "log-warning");
  } catch (err) {
    report(t("접속 코드를 끄지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    lockCodeButtons(false);
  }
}
