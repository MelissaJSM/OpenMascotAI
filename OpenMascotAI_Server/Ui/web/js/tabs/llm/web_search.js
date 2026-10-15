// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm/web_search.js
// 대화 모델 탭 '대화 기능' 카드(스펙 2026-10-13 control-panel-ui §4-1) — 웹 검색 사용(CHAT_WEB_TOOLS, 기본 예): 일반 채팅에서
// 모델이 web_search/read_webpage 도구를 스스로 부를지. 아니오면 도구 없는 순수 대화(자비스 모드는 항상 사용). 기본값이 켜짐이라
// "검색어는 인터넷으로 나갑니다"를 함께 적는다(시안 확인 사항).
// 2단계에서 목소리 탭(ttsfilter.js)에서 옮겼다 — 저장 키는 llm.js의 collectConfig/applyConfig가 이 모듈로 싣는다.
// 웹 검색 시험(RAG 테스트)은 '기록·진단' 탭(tabs/logs.js)에 있다. 라디오 HTML·읽기·쓰기는 ttsfilter/util.js(기억 탭도 쓴다).
// 부르는 곳: tabs/llm.js(cardHtml을 로컬·API 두 화면 아래에 넣고 apply·collect를 부른다).
// EN: "Chat features" card on the chat-model tab — the web-search toggle (CHAT_WEB_TOOLS), saved through llm.js.
// ──────────────────────────────────────────────────────────────────────────────
import { settingAttrs } from "../../levels.js";
import { getRadio, radioHtml, setRadio, truthy } from "../ttsfilter/util.js";
import { t } from "../../i18n.js";

/** 카드 HTML — 고정 문구뿐. llm.js가 로컬·API 두 화면 아래에 넣는다(어느 모드든 보인다). */
export function cardHtml() {
  return `
    <div class="card" id="llm-chat-features">
      <h3>${t("대화 기능")}</h3>
      <div class="row">
        <fieldset ${settingAttrs("CHAT_WEB_TOOLS")}><legend>${t("웹 검색 사용")}</legend>
          ${radioHtml("llm-web", t("예"), "yes", true)}
          ${radioHtml("llm-web", t("아니오"), "no", false)}
        </fieldset>
        <span class="muted grow">${t("캐릭터가 모르는 것을 인터넷에서 찾아봅니다 — 검색어는 인터넷으로 나갑니다. 아니오면 검색 없이 대화만 합니다(자비스 모드는 늘 검색을 씁니다).")}</span>
      </div>
    </div>`;
}

/** 설정 로드 값 → 라디오(CHAT_WEB_TOOLS가 실제 값으로 있을 때만 — 없는 키는 화면 값을 보존한다). */
export function apply(data) {
  if (data && data.CHAT_WEB_TOOLS !== undefined && data.CHAT_WEB_TOOLS !== null) setRadio("llm-web", truthy(data.CHAT_WEB_TOOLS));
}

/** 저장 본문 몫 {CHAT_WEB_TOOLS}. 순수 읽기(dirty 폴링이 매초 부른다). */
export function collect() {
  return { CHAT_WEB_TOOLS: getRadio("llm-web") };
}
