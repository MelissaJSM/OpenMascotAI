// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/levels.js
// 서버 설정 키의 화면 단계(스펙 2026-10-13 control-panel-ui §7) — "basic"(기본 화면의 칸·스위치·목록이 바꾸는 값)·"advanced"('고급 설정 보기'를
// 켜야 보이는 칸이거나 데이터 표에서만 고치는 값)·"internal"(프로그램이 스스로 기록하는 값, 화면에 칸이 없다).
// 키는 Core/manager/config_service.py의 SETTING_APPLY와 1:1이다 — 웹 계약 테스트 test_levels_cover_every_setting_key가
// 대조하므로 새 설정을 넣으면 여기에도 단계를 넣는다. 숨기는 일은 DOM의 data-level="advanced"와 CSS(body.show-advanced, view.js)가
// 맡는다 — 설정 칸의 표시(settingAttrs: data-setting + 고급이면 data-level)는 이 표에서 만들어 칸과 표가 어긋나지 않는다(카드처럼
// 설정 키가 아닌 묶음은 템플릿이 data-level을 직접 단다). 이 표는 숨긴 값 알림(같은 스펙 §7)·칸까지 옮기기(goto.js)·분류 누락
// 검사의 단일 출처다.
// EN: Display level of every server setting key (basic / advanced / internal), mirrored 1:1 with
//     config_service.SETTING_APPLY by a static test. Hiding is done by data-level attributes plus CSS; settingAttrs() builds
//     a field's data-setting/data-level markers from this table, which also feeds the hidden-values notice, the jump to a
//     field (goto.js) and the classification check.
// ──────────────────────────────────────────────────────────────────────────────

export const LEVELS = {
  // 받는 주소 — '다른 기기에서 접속 허용' 스위치(기본 화면)가 127.0.0.1·0.0.0.0을 바꿔 쓴다. 포트·내부 서버 주소는 데이터 표에서만
  MAIN_SERVER_HOST: "basic", AUDIO_SERVER_HOST: "basic",
  LLAMA_HOST: "advanced", LLAMA_PORT: "advanced", TTS_HOST: "advanced", TTS_PORT: "advanced",
  AUDIO_SERVER_PORT: "advanced", MAIN_SERVER_PORT: "advanced",
  // 대화 모델 — 폴더를 고르면 본체·mmproj·MTP 파일이 함께 정해진다
  LOCATION: "basic", LOCATION_MODEL: "basic", MMPROJ_PATH: "basic", MTP_PATH: "basic", LORA_PATH: "basic",
  MTP_ENABLED: "advanced", SWA_FULL: "advanced", BACKEND: "advanced", SPLIT_MODE: "advanced", CACHE_QUANT: "advanced",
  GPU_INDEX: "advanced", GPU_SPLIT: "advanced", GPU_LAYERS: "advanced", CPU_THREADS: "advanced", CONTEXT: "advanced",
  GPU_DEVICES: "internal",  // 저장 시점의 그래픽카드 목록 기록 — 관리 패널이 스스로 쓴다
  // 샘플링
  LLM_TEMPERATURE: "advanced", LLM_TOP_K: "advanced", LLM_TOP_P: "advanced", LLM_MIN_P: "advanced",
  LLM_REPETITION_PENALTY: "advanced", LLM_PRESENCE_PENALTY: "advanced", LLM_FREQUENCY_PENALTY: "advanced",
  // 캐릭터·사용자·기억·웹 검색
  CHARACTER_NAME: "basic", CHARACTER_CONCEPT: "basic", CHARACTER_PROFILE: "basic",
  USER_NAME: "basic", USER_GENDER: "basic", USER_BIRTH: "basic",
  MEMORY_ENABLE: "basic", CHAT_WEB_TOOLS: "basic",
  // 외부 서비스(API)
  LLM_PROVIDER_MODE: "basic", API_PRESET: "basic", API_MODEL: "basic",
  API_BASE_URL: "advanced", API_CONTEXT_TOKENS: "advanced", API_PRICE_INPUT: "advanced", API_PRICE_OUTPUT: "advanced",
  API_PRICE_CACHE: "advanced", API_DAILY_TOKEN_BUDGET: "advanced",
  // 화면 관찰(리얼톡) 조정값 — 시간당 호출 상한만 외부 서비스 '리얼톡 비용 가드' 칸, 나머지는 데이터 표에서만 고친다
  OBSERVE_API_CALLS_PER_HOUR: "advanced", OBSERVE_HASH_THRESHOLD: "advanced", OBSERVE_TEMPERATURE: "advanced",
  OBSERVE_SPEAK_COOLDOWN_SEC: "advanced", OBSERVE_SPEAK_MAX_PER_HOUR: "advanced", OBSERVE_DYNAMIC_PASS_COUNT: "advanced",
  OBSERVE_DYNAMIC_COOLDOWN_SEC: "advanced",
  // 감정 분석·목소리·음성 인식
  FILTER_USE_GPU: "advanced", FILTER_GPU_INDEX: "advanced",
  TTS_MODE: "basic", TTS_LANGUAGE: "basic", TTS_REF_AUDIO_OVERRIDES: "basic", TTS_SPEED: "basic", TTS_GPU_INDEX: "advanced",
  ASR_ENABLED: "basic", ASR_MODEL: "advanced", ASR_GPU_INDEX: "advanced", ASR_PORT: "advanced",
};

/** key의 화면 단계 — 표에 없으면 "advanced"(모르는 칸은 기본 화면에 내지 않는다). */
export function levelOf(key) {
  return Object.prototype.hasOwnProperty.call(LEVELS, key) ? LEVELS[key] : "advanced";
}

/**
 * 설정 칸 표시 속성 — 템플릿의 칸 묶음(.field·fieldset 등) 여는 태그에 그대로 넣는다. data-setting="KEY …"는 숨긴 값 알림
 * (hidden_values.js)과 칸까지 옮기기(goto.js revealSetting)가 칸을 찾는 표시, 고급 키면 data-level="advanced"가 더해져 '고급 설정
 * 보기'를 끄면 숨는다. keys는 그 칸이 함께 저장하는 설정 키 — 단계가 같아야 한다(웹 계약 테스트가 본다). 키는 고정 상수라
 * 이스케이프가 필요 없다.
 */
export function settingAttrs(...keys) {
  const attrs = `data-setting="${keys.join(" ")}"`;
  return levelOf(keys[0]) === "advanced" ? `${attrs} data-level="advanced"` : attrs;
}
