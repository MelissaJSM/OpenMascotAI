// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/library/catalog.js
// 다운로드 탭의 표(스펙 2026-10-13 control-panel-ui §4-3·§8 — 줄의 쉬운 이름·하는 일·원래 이름은 웹 쪽 표로 둔다). 필수 파일 줄의 쉬운
// 이름은 홈과 같은 js/essentials.js(ESSENTIAL_NAMES), 하는 일 한 줄은 ROLES, 대화 모델 줄은 MODELS(이름 — "(QAT)" 없이 — 과 필요한
// 그래픽카드 메모리: 사용설명서 server/library.md 표 기준)와 MODEL_FIT(누구에게 맞는지 한마디), 엔진·모델의 원래 이름(llama.cpp·GptSoVits·FFmpeg…·"(QAT)")은 '▸ 자세히'에만
// 쓰는 ORIGINAL_NAMES(기본 화면 글 검사 밖). 키는 서버 등록부(Core/manager/registry.py)와 같다 — 웹 계약 테스트가 대조한다.
// 원문(모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다) — 쓰는 곳에서 t(). 아무것도 import하지 않는다. 부르는 곳: tabs/library.js.
// EN: Tables for the Downloads tab — one-line role of each essential file, chat-model names with the graphics memory they need
//     (from the manual's table) and the original engine/model names shown only in the Details fold. Keys match the server registry.
// ──────────────────────────────────────────────────────────────────────────────

// 필수 파일 키 → 하는 일 한 줄(원문). Speaker의 {0}은 캐릭터 앱 화면 이름 '내 목소리만 듣기'(client_screens.js — 그릴 때 끼운다)
export const ROLES = {
  LlamaCpp: "캐릭터가 대화할 때 쓰는 엔진입니다 — 어느 그래픽카드에서나 돌아가고, 받을 때마다 가장 새 버전을 받습니다", // loc-key
  LlamaCppCuda: "NVIDIA 그래픽카드에서 대화를 더 빠르게 합니다 — 받지 않아도 됩니다", // loc-key
  GptSoVits: "캐릭터의 목소리를 만듭니다", // loc-key
  Ffmpeg: "목소리 파일을 변환하고 말 속도를 맞춥니다", // loc-key
  Emotion: "캐릭터가 한 말의 감정을 읽어 표정과 목소리 느낌을 고릅니다", // loc-key
  Asr: "마이크로 한 말을 글자로 바꿉니다", // loc-key
  Speaker: "캐릭터 앱의 '{0}'에서 내 목소리를 알아봅니다", // loc-key
};

// 대화 모델 줄 — 다운로드 키·쉬운 이름(모델 이름은 고유명사라 번역하지 않는다)·필요한 그래픽카드 메모리(원문 — 쓰는 곳에서 t(),
// 한글이 없는 것은 그대로). 순서는 서버 등록부(build_default_registry)와 같다
export const MODELS = [
  { key: "Gemma4_e2b", name: "Gemma4 E2B", need: "6~8GB" },
  { key: "Gemma4_e4b", name: "Gemma4 E4B", need: "8GB 안팎" }, // loc-key
  { key: "Gemma4_12b", name: "Gemma4 12B", need: "12~16GB" },
  { key: "Gemma4_26b_a4b", name: "Gemma4 26B-A4B", need: "24GB 안팎" }, // loc-key
  { key: "Gemma4_31b", name: "Gemma4 31B", need: "24GB 이상" }, // loc-key
];

// 대화 모델 줄 — 누구에게 맞는지 한마디(원문 — 쓰는 곳에서 t()). 필요한 메모리만으로는 고를 수 없었다(E2B·E4B가 둘 다 "8GB 안팎" — 점검
// PU-02). 사실은 사용설명서에 적힌 것만 쓴다: server/library.md 표(E2B·E4B 가볍고 빠름, 26B-A4B 크기에 비해 빠름, 31B 가장 똑똑하고 무거움),
// tuning/low-spec.md(E2B가 가장 작고 6GB급 카드에서도 돈다 · 작은 모델은 말이 단순하고 자비스 도구 호출이 불안정하다), 크기 순서는 위 목록
export const MODEL_FIT = {
  Gemma4_e2b: "가장 작고 가볍습니다. 6GB급 그래픽카드에서도 돌아가지만, 말이 단순하고 자비스 모드(컴퓨터 일 시키기)가 불안정할 수 있습니다", // loc-key
  Gemma4_e4b: "E2B보다 한 단계 큰 모델입니다. 가볍고 빠릅니다", // loc-key
  Gemma4_12b: "다섯 가운데 중간 크기입니다", // loc-key
  Gemma4_26b_a4b: "일부만 계산에 참여하는 구조라 크기에 비해 빠릅니다", // loc-key
  Gemma4_31b: "가장 똑똑하고 가장 무겁습니다", // loc-key
};

// 원래 이름 — '▸ 자세히'에만(엔진·모델 이름은 기본 화면에 쓰지 않는다, 공통 설계 §5-3). 고유명사라 번역하지 않는다
export const ORIGINAL_NAMES = {
  LlamaCpp: "llama.cpp (Vulkan)",
  LlamaCppCuda: "llama.cpp (CUDA)",
  GptSoVits: "GPT-SoVITS (ONNX)",
  Ffmpeg: "FFmpeg",
  Emotion: "KoELECTRA emotion (ONNX)",
  Asr: "Qwen3-ASR 0.6B",
  Speaker: "3D-Speaker CAM++",
  Gemma4_e2b: "Gemma4 E2B (QAT)",
  Gemma4_e4b: "Gemma4 E4B (QAT)",
  Gemma4_12b: "Gemma4 12B (QAT)",
  Gemma4_26b_a4b: "Gemma4 26B-A4B (QAT)",
  Gemma4_31b: "Gemma4 31B (QAT)",
};

/** 대화 모델 다운로드 키 → 쉬운 이름(모르는 키면 키 그대로). */
export function modelName(key) {
  const m = MODELS.find((x) => x.key === key);
  return m ? m.name : String(key || "");
}
