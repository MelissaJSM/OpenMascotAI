// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/gpu_meter.js
// 그래픽카드 줄 그리기 공용(스펙 2026-10-13 control-panel-ui §3-1·§4-9) — 실제로 있는 카드마다 한 줄(이름·오른쪽 글·막대, 고르면 부하).
// '기록·진단' 탭 GPU 사용량 카드(tabs/logs/usage.js — 사용률·MB·부하)와 홈 상태 카드의 그래픽카드 메모리 줄(tabs/monitoring/
// resources.js — GB, 부하 없음)이 함께 쓴다. 부르는 곳마다 meter를 하나씩 만든다 — 그릴 자리·id 접두사·구성 서명(구성이 바뀐 틱에만
// 행을 다시 만든다 — gpu_util.listSignature)·만든 줄의 요소를 meter가 따로 가진다(고정 id·모듈 상태 하나로는 두 곳에 못 그린다).
// 틱마다 전역 id로 줄을 다시 찾지 않고 줄을 만들 때 받아 둔 요소를 그대로 고친다. 막대에는 이름 칸을 가리키는 aria-labelledby와
// 오른쪽 글(사용량 표기 — "사용 5.2 / 24.0GB" 등)을 가리키는 aria-describedby를 달아 화면 낭독기가 어느 카드의 막대인지와 그 값을 글로
// 함께 읽게 한다(알림 영역은 두지 않는다 — 1초마다 바뀌는 값이다).
// GPU 이름·조회 실패 사유는 드라이버 값이라 textContent로만 넣는다. 탭 모듈을 import하지 않는다.
// EN: Shared per-GPU rows (name, text, bar, optional load) for the logs tab's GPU usage card and the home's graphics-memory
//     lines. Each caller owns one meter (its container, id prefix, rebuild signature and the row elements it built, so a tick
//     never looks rows up by global id). Each bar is labelled by its name span (aria-labelledby) and described by its usage
//     text (aria-describedby); no live region.
// ──────────────────────────────────────────────────────────────────────────────
import { gpuLabel, listSignature, usagePercent } from "./gpu_util.js";
import { t, tMsg } from "./i18n.js";

/**
 * GPU 줄 묶음 하나를 만들고 그리는 함수 update(payload)를 돌려준다 — payload는 ws "gpu"·/api/state.gpu({list, error, error_i18n}).
 * body = 줄을 그릴 요소. opts:
 *   idPrefix — (필수) 줄 요소 id 앞부분(`${idPrefix}-name-${i}`·`-bar-${i}`·`-pct-${i}`·`-load-${i}`) — meter마다 달라야 한다
 *   text(info) — (필수) 줄 오른쪽 글(사용량 표기)   label(info) — 이름 칸 글(없으면 gpu_util.gpuLabel — "이름 (용량MB)")
 *   load — 부하 칸을 둔다                          userText — 이름 칸에 data-user-text(기본 화면 글 검사에서 뺀다, 스펙 §9-1)
 *   empty(error) — (필수) 카드가 하나도 없을 때의 글(error = 조회 실패 사유, 없으면 "")
 * 필수 옵션을 빼면 첫 틱부터 오동작한다 — text·empty는 함수가 없어 TypeError, idPrefix는 id가 "undefined-…"로 meter끼리 겹친다.
 * 1초마다 DOM을 통째로 새로 만들면 막대가 깜빡인다 — 구성이 바뀐 틱에만 행을 다시 짓고 평소엔 만들어 둔 막대·글만 바꾼다.
 */
export function createGpuMeter(body, opts) {
  let sig = null;              // 지금 그려진 구성의 서명 — null은 아직 그리지 않음
  let rows = [];               // 지금 그려진 줄의 요소 [{bar, text, load}] — buildRows가 돌려준 것(카드가 없으면 [])
  return function update(payload) {
    if (!body) return;
    const list = (payload && Array.isArray(payload.list)) ? payload.list : [];
    const error = tMsg(payload, "error") || "";      // 그래픽카드 조회 실패 사유(error_i18n)
    const next = list.length ? listSignature(list) : `none:${error}`;
    if (next !== sig) {
      sig = next;
      rows = buildRows(body, list, error, opts);
    }
    list.forEach((info, i) => {
      const row = rows[i];
      if (!row) return;
      const value = usagePercent(info);
      // 사용량을 잴 수 없는 카드는 막대를 숨긴다 — 빈 막대는 "0% 사용"으로 읽혔다(관리 패널 5b 후속, 계획 8). 오른쪽 글이 모른다고 말한다
      row.bar.hidden = value === null;
      if (value !== null) row.bar.value = value;
      row.text.textContent = opts.text(info);
      if (row.load) {
        const v = info.gpu_load;                     // 0~100, 잴 수 없는 카드·플랫폼은 null이라 "—"(보고서 U20)
        row.load.textContent = t("부하 {0}", v === null || v === undefined ? "—" : `${Math.round(v)}%`);
      }
    });
  };
}

/**
 * 줄을 새로 만들고 갱신에 쓸 요소를 돌려준다 — [{bar, text, load}] (load는 부하 칸이 없으면 null). 카드가 없으면
 * opts.empty(error) 글 한 줄만 그리고 []. 요소 id는 그대로 단다(`-name-`·`-bar-`·`-pct-`·`-load-`), 막대(progress)는
 * aria-labelledby로 이름 칸을, aria-describedby로 오른쪽 글(사용량 표기)을 가리킨다.
 */
function buildRows(body, list, error, opts) {
  body.replaceChildren();
  if (!list.length) {
    const msg = document.createElement("div");
    msg.className = "muted";
    msg.textContent = opts.empty(error);
    body.appendChild(msg);
    return [];
  }
  const refs = [];
  list.forEach((info, i) => {
    const row = document.createElement("div");
    row.className = "gpu-usage";
    const head = document.createElement("div");
    head.className = "row";
    const name = document.createElement("span");
    name.className = "grow";
    name.id = `${opts.idPrefix}-name-${i}`;
    if (opts.userText) name.dataset.userText = "";
    name.textContent = opts.label ? opts.label(info) : gpuLabel(info);
    head.append(name);
    let load = null;
    if (opts.load) {
      load = document.createElement("span");
      load.className = "muted";
      load.id = `${opts.idPrefix}-load-${i}`;
      head.append(load);
    }
    const text = document.createElement("span");
    text.className = "muted";
    text.id = `${opts.idPrefix}-pct-${i}`;
    head.append(text);
    const bar = document.createElement("progress");
    bar.id = `${opts.idPrefix}-bar-${i}`;
    bar.setAttribute("aria-labelledby", name.id);     // 막대의 이름표 = 이름 칸 — 화면 낭독기가 카드 이름과 함께 읽는다
    bar.setAttribute("aria-describedby", text.id);    // 설명 = 오른쪽 글(사용량 표기) — 막대의 퍼센트만이 아니라 "사용 5.2 / 24.0GB"도 읽는다
    bar.max = 100;
    bar.value = 0;
    row.append(head, bar);
    body.appendChild(row);
    refs.push({ bar, text, load });
  });
  return refs;
}
