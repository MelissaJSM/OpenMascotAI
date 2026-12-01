// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/library/catalog.js
// 다운로드 탭의 표(스펙 2026-10-13 control-panel-ui §4-3·§8 — 줄의 쉬운 이름·하는 일·원래 이름은 웹 쪽 표로 둔다). 필수 파일 줄의 쉬운
// 이름은 홈과 같은 js/essentials.js(ESSENTIAL_NAMES), 하는 일 한 줄은 ROLES, 대화 모델(Qwen3.8 27B) 줄은 QWEN_MODELS(이름·필요한
// 그래픽카드 메모리·누구에게 맞는지 — 사용설명서 server/library.md 표 기준), 엔진·모델의 원래 이름(llama.cpp·GptSoVits·FFmpeg…·리포 파일
// 이름)은 '▸ 자세히'에만 쓰는 ORIGINAL_NAMES(기본 화면 글 검사 밖). 키는 서버 등록부(Core/manager/registry.py)와 같다 — 웹 계약 테스트가
// 대조한다. 2026-12-01: 대화 모델은 Qwen3.8 27B다(2026-12-02 1·2·3·5비트를 더해 여덟 크기).
// 원문(모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다) — 쓰는 곳에서 t(). 아무것도 import하지 않는다. 부르는 곳: tabs/library.js.
// EN: Tables for the Downloads tab — one-line role of each essential file, the Qwen3.8 27B sizes with the graphics memory they need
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

// 대화 모델(Qwen3.8 27B) 줄 — 다운로드 키(= Models/LLM 아래 폴더 이름)·줄 이름·필요한 그래픽카드 메모리·누구에게 맞는지(원문 — 쓰는 곳에서
// t()). 순서는 서버 등록부(build_qwen38_items — 1·2·3·4·5·6·8·16비트, 작은 것부터)와 같다. 줄 이름은 서버 _QWEN38_LABELS(캐릭터 말투 줄
// 제목)와 같다. 필요한 메모리는 받는 파일 합(본체 + mmproj 0.9GB + MTP 1.4GB: 1비트 9.0GB·2비트 12.3GB·3비트 15.4GB·4비트 20.0GB·
// 5비트 23.3GB·6비트 27.6GB·8비트 30.3GB·16비트 57.0GB —
// 10억 바이트 단위, 2026-12-01 리포 크기)에 대화 길이·목소리·음성 인식 몫을 얹은 대략값이다
export const QWEN_MODELS = [
  { key: "Qwen38_27b_q1", name: "Qwen3.8 27B 1비트", need: "12GB 안팎", // loc-key
    fit: "가장 작습니다. 12GB 그래픽카드에도 들어가지만 답이 많이 어색해질 수 있습니다" }, // loc-key
  { key: "Qwen38_27b_q2", name: "Qwen3.8 27B 2비트", need: "16GB 안팎", // loc-key
    fit: "16GB 그래픽카드 한 장에 맞춘 크기입니다. 3비트보다 답의 품질이 눈에 띄게 떨어집니다" }, // loc-key
  { key: "Qwen38_27b_q3", name: "Qwen3.8 27B 3비트", need: "20GB 안팎", // loc-key
    fit: "20GB 그래픽카드 한 장에 맞춘 크기입니다. 24GB보다 작은 카드라면 이것부터 써 보세요" }, // loc-key
  { key: "Qwen38_27b_q4", name: "Qwen3.8 27B 4비트", need: "24GB 안팎", // loc-key
    fit: "24GB 그래픽카드 한 장에 맞춘 크기입니다. 품질과 크기의 균형이 좋습니다" }, // loc-key
  { key: "Qwen38_27b_q5", name: "Qwen3.8 27B 5비트", need: "28GB 안팎", // loc-key
    fit: "4비트와 6비트 사이입니다. 24GB 카드에는 빠듯하고 32GB 카드에는 넉넉합니다" }, // loc-key
  { key: "Qwen38_27b_q6", name: "Qwen3.8 27B 6비트", need: "32GB 안팎", // loc-key
    fit: "5비트와 8비트 사이입니다. 32GB 그래픽카드 한 장에 맞춘 크기입니다" }, // loc-key
  { key: "Qwen38_27b_q8", name: "Qwen3.8 27B 8비트", need: "40GB 이상", // loc-key
    fit: "원본에 가까운 품질입니다. 24GB 그래픽카드 두 장에 나눠 올리는 크기입니다" }, // loc-key
  { key: "Qwen38_27b_bf16", name: "Qwen3.8 27B 16비트 (원본)", need: "64GB 이상", // loc-key
    fit: "줄이지 않은 원본입니다. 아주 큰 메모리가 필요해 대부분은 8비트로 충분합니다" }, // loc-key
];

// 원래 이름 — '▸ 자세히'에만(엔진·모델 이름은 기본 화면에 쓰지 않는다, 공통 설계 §5-3). 고유명사라 번역하지 않는다
export const ORIGINAL_NAMES = {
  LlamaCpp: "llama.cpp (Vulkan)",
  LlamaCppCuda: "llama.cpp (CUDA)",
  GptSoVits: "GPT-SoVITS (ONNX)",
  Ffmpeg: "FFmpeg",
  Emotion: "KoELECTRA emotion (ONNX)",
  Asr: "Qwen3-ASR 0.6B",
  Speaker: "3D-Speaker CAM++",
  Qwen38_27b_q1: "Qwen3.8-27B-UD-IQ1_M (unsloth/Qwen3.8-27B-GGUF)",
  Qwen38_27b_q2: "Qwen3.8-27B-UD-Q2_K_XL (unsloth/Qwen3.8-27B-GGUF)",
  Qwen38_27b_q3: "Qwen3.8-27B-UD-Q3_K_XL (unsloth/Qwen3.8-27B-GGUF)",
  Qwen38_27b_q4: "Qwen3.8-27B-UD-Q4_K_XL (unsloth/Qwen3.8-27B-GGUF)",
  Qwen38_27b_q5: "Qwen3.8-27B-UD-Q5_K_XL (unsloth/Qwen3.8-27B-GGUF)",
  Qwen38_27b_q6: "Qwen3.8-27B-UD-Q6_K_XL (unsloth/Qwen3.8-27B-GGUF)",
  Qwen38_27b_q8: "Qwen3.8-27B-UD-Q8_K_L (unsloth/Qwen3.8-27B-GGUF)",
  Qwen38_27b_bf16: "Qwen3.8-27B-BF16 (unsloth/Qwen3.8-27B-GGUF)",
};

/** 대화 모델 다운로드 키 → 쉬운 이름 원문(모르는 키면 키 그대로) — '4비트' 같은 말이 있어 부르는 쪽이 t()로 옮긴다. */
export function modelName(key) {
  const m = QWEN_MODELS.find((x) => x.key === key);
  return m ? m.name : String(key || "");
}
