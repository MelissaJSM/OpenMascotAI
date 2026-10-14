// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/monitoring/diag_copy.js
// [진단 정보 복사](보고서 U19) — 홈 '문제' 카드의 버튼과 '기록·진단' 탭의 같은 버튼(window 이벤트 oma:diag-copy로 tabs/monitoring.js를
// 거친다). 상태·준비 점검·실행 정보를 새로 읽어 문의용 요약 글을 만들어 클립보드에 넣는다 — 버전·OS·서버/서비스 상태·지금 진단
// (status.diagnosis의 규칙 이름·원인·해결·자세히)·대화 엔진 백엔드·실행 정보·llama.cpp 빌드·GPU·필수 파일(키 이름)·대화 모델(판정
// 원문 model.tech 포함)·DB(원문 db_error_tech 포함)·포트 충돌·업데이트·최근 [진단] 줄. API 키(상태에 없다)·대화 원문(LLM 로그)·
// 접속 기기 이름·주소는 넣지 않고, 경로 속 사용자 폴더 이름은 redact.maskUserPaths로 가린다(W2 검토 후속).
// 최근 [진단] 줄은 System 채널 ws "log"에서 모은다(재연결이면 비운다 — 서버가 로그 재생 버퍼를 다시 보낸다).
// 부르는 곳: tabs/monitoring.js(init을 한 번, 버튼·oma:diag-copy마다 copyDiagnostics).
// EN: "Copy diagnostics" — builds the support summary (status, current diagnosis, backend, runtime, builds, GPUs, essentials,
//     chat model incl. model.tech, data file incl. db_error_tech, port conflicts, update, recent [진단] log lines), masks user
//     folder names and copies it. Collects the recent [진단] lines from the System log stream.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { on } from "../../ws.js";
import { copyText } from "../../clipboard.js";
import { gpuLabel } from "../../gpu_util.js";
import { maskUserPaths } from "../../redact.js";
import { language, t, tErr, tMsg } from "../../i18n.js";

const DIAG_KEEP = 12;     // 진단 정보에 실을 최근 [진단] 줄 수
// 서비스 상태 키(감독자 스냅샷) — "서비스:" 줄에 원래 상태값 그대로 싣는다(화면의 낱말은 '기록·진단' 탭 표시등·홈 부품 줄이 따로 바꾼다)
const SERVICE_KEYS = ["in", "out", "llm", "tts", "asr", "audio"];

let diagLines = [];       // 최근 [진단] 줄(System 로그, 최신이 끝)
let report = () => {};    // 결과 한 줄(System 로그 + 사이드바 알림) — init이 받는다

/** [진단] 줄 모으기를 배선한다. opts.report(message, css) — 결과 한 줄. tabs/monitoring.js init이 한 번 부른다. */
export function init(opts = {}) {
  if (typeof opts.report === "function") report = opts.report;
  on("log", trackDiagnosis);         // 로그창 표시는 logs.js appendLog가 따로 한다
  on("reconnect", resetDiagnosis);   // 재연결 — 서버가 로그를 다시 보내므로 [진단] 줄도 재생분으로 다시 모인다
}

/** ws "log" — System 채널의 [진단] 줄만 모은다(대화 — LLM 채널 — 줄은 모으지 않는다). */
function trackDiagnosis(p) {
  if (!p || p.channel === "llm" || typeof p.message !== "string" || !p.message.includes("[진단]")) return; // loc-ignore — 서버 로그 원문 비교
  diagLines.push(p.message);
  if (diagLines.length > DIAG_KEEP) diagLines.splice(0, diagLines.length - DIAG_KEEP);
}

/** 재연결 — 모은 [진단] 줄을 비운다(같은 줄이 두 번 쌓이지 않게). */
function resetDiagnosis() {
  diagLines = [];
}

/** [진단 정보 복사] — 상태·준비 점검·실행 정보를 새로 읽어 요약 글을 만들어 복사한다(비밀값·대화 원문 없음).
 *  button — 누른 버튼(복사하는 동안 잠근다). 없으면 홈 '문제' 카드의 버튼('기록·진단' 탭의 버튼은 oma:diag-copy로 온다). */
export async function copyDiagnostics(button) {
  const btn = button || document.getElementById("mon-diag-copy");
  if (btn) btn.disabled = true;
  try {
    const [state, setup, runtime] = await Promise.all([
      api.get("/api/state"),
      api.get("/api/setup-check").catch(() => null),
      api.get("/api/server/runtime").catch(() => null),
    ]);
    await copyText(diagnosticsText(state, setup, runtime));
    report(t("진단 정보를 복사했습니다 — 문의할 때 붙여 넣으세요(API 키·대화 내용은 들어 있지 않습니다)"), "log-success");
  } catch (err) {
    report(t("진단 정보를 복사하지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    if (btn) btn.disabled = false;
  }
}

/**
 * 진단 정보 글 — 상태 API 값만 쓴다(API 키는 상태에 없고, 대화 원문(LLM 로그)·접속 기기 목록은 읽지 않는다). 지금 진단이 있으면
 * 원인·해결·자세히를, 대화 모델·데이터 파일 판정이 실패했으면 원문(tech)을 함께 싣는다. 경로 속 사용자 폴더 이름은 가린다.
 */
function diagnosticsText(state, setup, runtime) {
  const s = (state && state.status) || {};
  const b = s.llm_backend || {};
  const builds = (state && state.llama_installed_builds) || {};
  const gpus = ((state && state.gpu && state.gpu.list) || []).map((g) => {
    const load = g.gpu_load === null || g.gpu_load === undefined ? "—" : `${Math.round(g.gpu_load)}%`;
    const used = g.gpu_used === null || g.gpu_used === undefined ? "?" : `${g.gpu_used}MB`;
    return t("{0} — 사용 {1} · 부하 {2}", gpuLabel(g), used, load);
  });
  const conflicts = ((state && state.port_conflicts) || []).map((c) => tMsg(c, "text"));
  const upd = (state && state.update) || {};
  const lines = [
    t("[OpenMascotAI 진단 정보] {0}", new Date().toLocaleString()),
    t("버전: {0} · OS: {1} · CPU 코어: {2} · 패널 언어: {3}", (state && state.version) || "?", (state && state.platform) || "?",
      (state && state.cpu_count) || "?", language()),
    t("서버: {0} · 모드: {1}", s.overall || "?", s.provider_mode || "?"),
    t("서비스: {0}", SERVICE_KEYS.map((k) => `${k}=${s[k] || "-"}`).join(", ")),
  ];
  const d = s.diagnosis;
  if (d && typeof d === "object") {
    lines.push(t("지금 진단: {0} — {1} / {2}", d.code || "?", tMsg(d, "summary"), tMsg(d, "advice")));
    if (d.detail) lines.push(t("진단 자세히: {0}", tMsg(d, "detail")));
  }
  lines.push(
    t("LLM 백엔드: {0}", b.active ? `${tMsg(b, "label")}${b.reason ? ` (${tMsg(b, "reason")})` : ""}` : "-"),
    runtime && runtime.running
      ? t("실행 정보: 클라이언트 {0} · 모델 {1} · 컨텍스트 {2}", runtime.clients ?? "?", runtime.model || "-", runtime.context ?? "-")
      : t("실행 정보: 서버 꺼짐"),
    t("llama.cpp: Vulkan {0} · CUDA {1}", builds.vulkan || "-",
      builds.cuda ? `${builds.cuda_version || ""} ${builds.cuda}`.trim() : "-"),
    t("GPU: {0}", gpus.length ? gpus.join(" | ") : (tMsg(state && state.gpu, "error") || "-")),
  );
  if (setup) {
    const ess = setup.essentials || {};
    lines.push(t("필수 파일: {0}/{1}{2}", ess.ok ?? "?", ess.total ?? "?",
                 (ess.missing || []).length ? " — " + t("빠진 것: {0}", ess.missing.join(", ")) : ""));
    const m = setup.model || {};
    lines.push(t("대화 모델({0}): {1}", m.mode || "?", m.ok ? (m.name || "-") : tMsg(m, "problem"))
               + (m.tech ? ` — ${tMsg(m, "tech")}` : ""));
  }
  lines.push(t("DB: {0}", state && state.db_error ? tMsg(state, "db_error") : t("정상"))
             + (state && state.db_error_tech ? ` (${tMsg(state, "db_error_tech")})` : ""));
  lines.push(t("포트 충돌: {0}", conflicts.length ? conflicts.join(" / ") : t("없음")));
  lines.push(t("업데이트: 현재 {0} · 최신 {1}", upd.current || "?", upd.latest || "-"));
  lines.push(t("최근 [진단] 줄:"));
  if (diagLines.length) lines.push(...diagLines.map((line) => "  " + line));
  else lines.push("  " + t("(없음)"));
  return maskUserPaths(lines.join("\n"), t("<사용자>"));
}
