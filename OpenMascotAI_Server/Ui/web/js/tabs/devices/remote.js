// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/devices/remote.js
// '기기 연결' 탭 "다른 기기에서 접속" 카드(보안 S2 2단계, 결정 G4 — 관리 패널 2단계에서 모니터링 탭에서 옮김) — 설명서
// server/monitoring.md "다른 기기에서 접속" 절의 화면.
//   · [다른 기기에서 접속 허용] 토글과 두 바인드 주소(메인 서버·음성 파일 서버)는 설정 키라 [설정 적용]으로 저장된다(재시작 필요).
//     서버(config_service.apply_allow_remote)는 같은 요청에서 바꾼 주소가 토글보다 이기므로, 폼이 늘 토글과 같은 주소를 보내게
//     한다 — 끄면 주소 칸을 비활성화하고 127.0.0.1로, 켜면 저장돼 있던 다른 기기용 주소(없으면 0.0.0.0)로 채운다. 켜 둔 동안
//     직접 넣은 LAN 주소는 그대로 저장된다. 바꾼 주소가 IP·컴퓨터 이름 모양이 아니면 적용을 막는다(서버가 뜨지 못한다).
//   · 카드 제목 줄 오른쪽의 [방화벽 여는 방법 ↗]는 설명서 "방화벽 열기"(docs.docUrl("firewall") — 현재 언어의 깃북 페이지)를 새 창으로 연다
//     (토글 줄 끝에 두면 긴 설명 문구 때문에 줄바꿈돼 왼쪽으로 내려간다 — 2026-10-12 playwright 실측).
//     프로그램이 방화벽을 대신 등록하지는 않는다(사용자 결정 2026-10-12, 스펙 firewall-guide §1). 언어 전환은 페이지 새로 읽기라
//     렌더 시점의 언어면 된다.
//   · 접속 토큰은 [설정 적용]을 거치지 않는다(재시작 없음 — 메인 서버가 요청마다 읽는다). [만들기]는 브라우저 crypto로 32자
//     (영문·숫자·. _ ~ -)를 만들어 PUT /api/access-token하고, 원문은 그 자리에서만 보여 준다([복사]). 닫으면 화면에서 지우고
//     끝 4자 힌트만 남는다(저장된 토큰을 다시 볼 API는 없다). [끄기]는 확인 뒤 DELETE. 이미 연결된 다른 기기는 다시 접속할
//     때까지 그대로다. 토큰 원문은 설정 저장 본문(collect)·로그·알림·콘솔에 싣지 않는다.
// 부르는 곳: tabs/devices.js(cardHtml·init, 모듈 계약 collectConfig/applyConfig/validateConfig/onSaved를 이리로 넘긴다).
// DOM id는 mon-* 그대로 — 다른 코드·CSS·테스트가 쓴다(2단계에서 탭만 옮김).
// EN: "Connecting from other devices" card — the Allow toggle and both bind addresses are settings saved by Apply (the form
//     always sends addresses that match the toggle; address fields are disabled while it is off), while the access token
//     is created in the browser (crypto, 32 chars), PUT right away, shown once with a copy button and then reduced to its
//     last-four hint; turning it off asks first. The token never goes into the settings body, logs, notices or the console log.
//     A "How to open the firewall" link on the right of the card title opens the manual page (docs.docUrl) in a new window.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import * as dirty from "../../dirty.js";
import { revealField } from "../../num_field.js";
import { language, t, tErr } from "../../i18n.js";
import { docUrl } from "../../docs.js";

// 접속 토큰 문자 집합 — 서버 config_service._ACCESS_TOKEN_RE([A-Za-z0-9._~-])와 같다(URL 쿼리·Bearer 머리글에 그대로 실린다)
const TOKEN_CHARS = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789._~-";
const TOKEN_LENGTH = 32;
const ANY_HOST = "0.0.0.0";        // 다른 기기에서 접속 허용 — 모든 네트워크(서버 REMOTE_BIND_HOST)
const LOCAL_HOST = "127.0.0.1";    // 이 컴퓨터만(서버 LOCAL_BIND_HOST)
// 주소 칸 두 개 — 설정 키·칸 id·라벨(원문 키 — 그릴 때 t())·포트 키
const HOSTS = [
  { key: "MAIN_SERVER_HOST", id: "mon-main-host", label: "메인 서버 주소", port: "MAIN_SERVER_PORT" }, // loc-key
  { key: "AUDIO_SERVER_HOST", id: "mon-audio-host", label: "음성 파일 서버 주소", port: "AUDIO_SERVER_PORT" }, // loc-key
];

let report = () => {};             // 결과 한 줄(System 로그 + 사이드바 알림) — init이 받는다
let savedHosts = {};               // 마지막으로 불러온 주소(키 → 값) — 바꾼 값만 검사한다
let remoteHosts = {};              // 다른 기기용으로 저장돼 있던 주소 — 끈 뒤 다시 켜면 되살린다
let tokenSet = false;              // GET /api/config의 SERVER_ACCESS_TOKEN_SET(이번 세션의 만들기·끄기로 갱신)
let tokenHint = "";                // 끝 4자 힌트(••••abcd)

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

/** 카드 HTML — 고정 문구뿐(주소·토큰 상태는 applyConfig·renderToken이 값으로 넣는다). */
export function cardHtml() {
  const hostField = (h) => `<div class="field"><label for="${h.id}">${t(h.label)}</label>` +
    `<input type="text" id="${h.id}" style="width:150px" spellcheck="false" autocomplete="off" aria-describedby="mon-host-reason">` +
    `<span id="${h.id}-port" class="field-unit"></span></div>`;
  return `
    <div class="card" id="mon-remote">
      <div class="row card-head"><h3>${t("다른 기기에서 접속")}</h3><span class="spacer"></span>
        <a class="docs-inline" href="${docUrl("firewall", language())}" target="_blank" rel="noopener"
           title="${t("서버 컴퓨터의 방화벽에서 3545·3546 포트를 여는 방법(Windows·Windows 서버·우분투)을 설명서에서 봅니다")}">${t("방화벽 여는 방법")} ↗</a></div>
      <div class="row">
        <label><input type="checkbox" id="mon-allow-remote"> ${t("다른 기기에서 접속 허용")}</label>
        <span class="muted grow">${t("켜고 [설정 적용]을 누르면 서버가 다시 켜지면서 같은 네트워크의 다른 기기도 접속할 수 있습니다. 끄면 이 컴퓨터의 클라이언트만 받습니다.")}</span>
      </div>
      <div class="row">${HOSTS.map(hostField).join("")}<span id="mon-host-reason" class="num-reason"></span></div>
      <div class="card-note">${t("0.0.0.0은 이 컴퓨터의 모든 네트워크에서 받는다는 뜻입니다. 다른 기기의 클라이언트 서버 탭에는 이 컴퓨터의 IP 주소와 포트를 넣으세요.")}</div>
      <div class="row card-sub">
        <h4>${t("접속 토큰")}</h4>
        <span id="mon-token-state" class="muted"></span><span class="spacer"></span>
        <button id="mon-token-create">${t("만들기")}</button>
        <button id="mon-token-off" class="danger" hidden>${t("끄기")}</button>
      </div>
      <div id="mon-token-reveal" class="token-reveal" hidden>
        <div class="row">
          <input type="text" id="mon-token-value" class="grow" readonly spellcheck="false" autocomplete="off"
                 aria-label="${t("새 접속 토큰")}" aria-describedby="mon-token-reveal-note">
          <button id="mon-token-copy" class="accent">${t("복사")}</button>
          <button id="mon-token-close">${t("닫기")}</button>
        </div>
        <div id="mon-token-reveal-note" class="muted">${t("이 토큰은 지금만 볼 수 있습니다 — 복사해서 다른 기기에서 쓰는 클라이언트의 서버 탭 접속 토큰 칸에 넣으세요. 닫으면 끝 네 글자만 남습니다.")}</div>
      </div>
      <div class="card-note">${t("토큰을 켜면 다른 기기는 토큰을 아는 경우에만 들어올 수 있습니다. 이 컴퓨터의 클라이언트는 토큰 없이 그대로 접속합니다. 켜고 끄는 데 재시작은 필요 없고, 이미 연결된 다른 기기는 다시 접속할 때부터 토큰을 확인합니다.")}</div>
    </div>`;
}

/** 토글·주소 칸·토큰 버튼을 배선한다. opts.report(message, css) — 결과 한 줄(System 로그 + 사이드바 알림). */
export function init(opts = {}) {
  if (typeof opts.report === "function") report = opts.report;
  document.getElementById("mon-allow-remote").addEventListener("change", onToggle);
  for (const h of HOSTS) {
    document.getElementById(h.id).addEventListener("change", () => renderHostReason());
  }
  document.getElementById("mon-token-create").addEventListener("click", createToken);
  document.getElementById("mon-token-off").addEventListener("click", turnTokenOff);
  document.getElementById("mon-token-copy").addEventListener("click", copyToken);
  document.getElementById("mon-token-close").addEventListener("click", closeReveal);
  document.getElementById("mon-token-reveal").addEventListener("keydown", (e) => {
    if (e.key === "Escape") { e.preventDefault(); closeReveal(); }
  });
  renderToken();
}

/** 토글을 사용자가 바꿨다 — 주소 칸을 토글에 맞춰 채우고(서버 규칙과 같게) 미적용 판정을 다시 본다. */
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
  dirty.recheck();
}

/** 토글이 꺼져 있으면 주소 칸을 비활성화한다(끈 동안은 127.0.0.1 고정 — 직접 넣은 주소가 토글보다 이기지 않게). */
function syncHostFields() {
  const allow = document.getElementById("mon-allow-remote").checked;
  for (const h of HOSTS) document.getElementById(h.id).disabled = !allow;
}

/**
 * 주소 하나의 문제(번역된 사유) 또는 null — IPv4·IPv6·컴퓨터 이름(영문·숫자·- 마디를 .으로 이음, 253자까지) 모양만 받는다.
 * 빈 값도 문제다(서버가 어느 주소로 뜰지 알 수 없다).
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

// ── 모듈 계약(tabs/devices.js가 그대로 넘긴다) ─────────────────────────────────────
/** 설정 로드 값 → 토글·주소·포트·토큰 상태(있는 키만). 토글은 서버가 계산한 ALLOW_REMOTE를 따른다. */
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
  if (typeof data.ALLOW_REMOTE === "boolean") document.getElementById("mon-allow-remote").checked = data.ALLOW_REMOTE;
  if (typeof data.SERVER_ACCESS_TOKEN_SET === "boolean") {
    tokenSet = data.SERVER_ACCESS_TOKEN_SET;
    tokenHint = String(data.SERVER_ACCESS_TOKEN_HINT || "");
  }
  syncHostFields();
  renderHostReason();
  renderToken();
}

/** 저장 본문 몫 — 토글과 두 바인드 주소만(토큰은 싣지 않는다 — PUT /api/access-token으로만). 순수 읽기(폴링이 매초 부른다). */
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

/** 저장이 끝난 뒤 — 이번에 저장한 주소를 새 기준으로(바꾼 값만 검사하는 규칙). */
export function onSaved(result) {
  if (!result || !result.ok) return;
  for (const h of HOSTS) savedHosts[h.key] = document.getElementById(h.id).value.trim();
  renderHostReason();
}

// ── 접속 토큰 ─────────────────────────────────────────────────────────────────
/**
 * 접속 토큰 원문 — TOKEN_CHARS에서 length자를 고른다. rand(n)은 n바이트 난수(기본 crypto.getRandomValues). 나머지 편향이 없게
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

/** 토큰 상태 줄·버튼 — 켜짐이면 끝 4자 힌트와 [새로 만들기]·[끄기], 꺼짐이면 [만들기]. 항목은 있는데 이 계정이 못 읽으면 그 사유. */
function renderToken() {
  const state = document.getElementById("mon-token-state");
  const create = document.getElementById("mon-token-create");
  const off = document.getElementById("mon-token-off");
  if (!state || !create || !off) return;
  if (!tokenSet) state.textContent = t("꺼짐 — 다른 기기도 토큰 없이 접속합니다");
  else if (tokenHint) state.textContent = t("켜짐 ({0})", tokenHint);
  else state.textContent = t("켜짐 — 이 계정에서 읽을 수 없는 토큰입니다. 새로 만들거나 끄세요");
  create.textContent = tokenSet ? t("새로 만들기") : t("만들기");
  off.hidden = !tokenSet;
}

/**
 * [만들기]/[새로 만들기] — 이미 켜져 있으면 바꿀지 먼저 묻는다. 브라우저에서 만든 원문을 PUT /api/access-token으로 저장하고
 * 그 자리에서만 보여 준다. 원문은 로그·알림에 싣지 않는다(알림은 서버가 준 끝 4자 힌트만).
 */
async function createToken() {
  if (tokenSet && !window.confirm(t("접속 토큰을 새로 만듭니다. 지금 토큰을 쓰는 다른 기기는 다시 접속할 때 새 토큰이 필요합니다.") + "\n"
      + t("계속할까요?"))) return;
  const button = document.getElementById("mon-token-create");
  button.disabled = true;
  const token = makeToken();
  try {
    const out = await api.put("/api/access-token", { token });
    tokenSet = true;
    tokenHint = String((out && out.hint) || "");
    renderToken();
    showReveal(token);
    report(t("접속 토큰을 만들었습니다 — 지금 복사해 두세요({0})", tokenHint), "log-success");
  } catch (err) {
    report(t("접속 토큰을 만들지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    button.disabled = false;
  }
}

/** 원문 상자를 연다 — 값은 읽기 전용 칸에만 넣고, 바로 복사할 수 있게 [복사]에 초점을 둔다. */
function showReveal(value) {
  const box = document.getElementById("mon-token-reveal");
  const input = document.getElementById("mon-token-value");
  input.value = value;
  box.hidden = false;
  input.select();
  document.getElementById("mon-token-copy").focus();
}

/** 원문 상자를 닫는다 — 화면에서 원문을 지우고 힌트만 남긴다. */
function closeReveal() {
  const input = document.getElementById("mon-token-value");
  if (input) input.value = "";
  const box = document.getElementById("mon-token-reveal");
  if (box) box.hidden = true;
}

/** [복사] — 원문 칸의 글을 클립보드로(막혀 있으면 선택해 둔 채 Ctrl+C 안내). 원문은 알림에 싣지 않는다. */
async function copyToken() {
  const input = document.getElementById("mon-token-value");
  if (!input.value) return;
  try {
    await navigator.clipboard.writeText(input.value);
    report(t("접속 토큰을 복사했습니다"), "log-success");
  } catch (_) {
    input.select();
    const ok = document.execCommand("copy");
    report(ok ? t("접속 토큰을 복사했습니다") : t("복사하지 못했습니다 — 칸을 선택한 뒤 Ctrl+C로 복사하세요"),
           ok ? "log-success" : "log-warning");
  }
}

/** [끄기] — 확인 뒤 DELETE /api/access-token. 다른 기기 접속이 열려 있으면 토큰 없이 들어올 수 있게 된다는 것을 알린다. */
async function turnTokenOff() {
  const allow = document.getElementById("mon-allow-remote").checked;
  const lines = [t("접속 토큰을 끕니다.")];
  if (allow) lines.push(t("다른 기기에서 접속이 허용돼 있으면 같은 네트워크의 기기가 토큰 없이 들어올 수 있습니다."));
  lines.push(t("계속할까요?"));
  if (!window.confirm(lines.join("\n"))) return;
  const button = document.getElementById("mon-token-off");
  button.disabled = true;
  try {
    await api.del("/api/access-token");
    tokenSet = false;
    tokenHint = "";
    closeReveal();
    renderToken();
    report(t("접속 토큰을 껐습니다"), "log-warning");
  } catch (err) {
    report(t("접속 토큰을 끄지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    button.disabled = false;
  }
}
