# ──────────────────────────────────────────────────────────────────────────────
# Core/ai/intent_router.py
# KoELECTRA ONNX 기반 검색분류(IntentRouter) 모듈.
# 사용자 발화를 text/images/videos/news/books/extract/chat 으로 분류한다.
# 라우팅은 모델 단독 판정 — 키워드 1차 필터는 존재하지 않는다.
# 검색 라벨은 신뢰도 임계값(RAG_MIN_CONFIDENCE)을 넘어야 채택된다.
# 모델은 고정 경로(server_config.FILTER.LOCATION_ROUTER = Lib/Search)에서
# 로드하며, GPU 사용 여부는 필터 탭 공통 설정(FILTER_USE_GPU)을 따른다.
# 지정 GPU는 FILTER_GPU_INDEX(Vulkan gpu_id) — onnx_device가 세션을 고정한다.
# ──────────────────────────────────────────────────────────────────────────────
import logging
import os
import re
import threading

import Core.runtime.server_config as server_config
from Core.ai import onnx_device
from Core.ai.onnx_classifier import OnnxTextClassifier

logger = logging.getLogger("llm.intent_router")

# 의미 없는 문자(노이즈) 필터링용 정규식
_CORE = re.compile(r"[가-힣a-zA-Z0-9]")

# 검색 라벨 채택 최소 신뢰도 — 미만이면 chat으로 폴백한다(검색 생략).
# 실측(2026-08-21): "서버 테스트"→images 0.68, "사람 중."→books 0.50 같은 오탐이 DDGS 2s +
# 프롬프트 +1.7k 토큰(pp +3.9s)을 유발했다. 값은 Lib/Search 모델로 샘플 20문장을 돌려 정했다
# (플랜 Task 19: 오탐 최고 0.6781 / 정탐 최저 0.9814 → 중간값 0.83). 그 뒤 짧고 암시적인
# 진짜 검색 발화("근처 맛집" 0.8367, "내일 비 와?" 0.8543)를 추가 실측해 0.83은 마진이 얇다고 보고
# 0.78로 내렸다 — 오탐 최고와 0.10, 경계 정탐과 0.05 이상 떨어진다. 환경변수 RAG_MIN_CONFIDENCE로
# 덮어쓸 수 있다 (UI 미노출; 잘못된 값이면 기본값으로 폴백, [0, 1] 범위로 클램프).
_DEFAULT_MIN_CONFIDENCE = 0.78


def _load_min_confidence() -> float:
    raw = os.environ.get("RAG_MIN_CONFIDENCE", "")
    if not raw:
        return _DEFAULT_MIN_CONFIDENCE
    try:
        value = float(raw)
    except ValueError:
        logger.warning(f"⚠️ RAG_MIN_CONFIDENCE='{raw}' 해석 불가 — 기본값 {_DEFAULT_MIN_CONFIDENCE} 사용")
        return _DEFAULT_MIN_CONFIDENCE
    return min(1.0, max(0.0, value))


RAG_MIN_CONFIDENCE = _load_min_confidence()


class IntentRouter:
    def __init__(self, model_dir: str, use_gpu: bool = False, pinned_so=None):
        """프로세스 시작 시 1회만 호출하여 모델을 메모리에 로드한다."""
        self.clf = OnnxTextClassifier(model_dir, use_gpu=use_gpu, max_length=64,
                                       pinned_so=pinned_so)
        self.route("워밍업")  # 첫 호출 지연(EP 초기화/셰이더 컴파일) 방지

    def route(self, text: str) -> dict:
        """사용자 발화를 입력받아 라우팅 결과를 반환한다."""
        # 완성형 한글/영숫자가 하나도 없으면 노이즈 가드 작동 -> chat으로 폴백
        if not _CORE.search(text.strip()):
            return {"label": "chat", "confidence": 1.0, "rule": "noise_guard"}

        top = self.clf.predict(text)[0]
        score = round(float(top["score"]), 4)
        # 모듈 전역을 매 호출 조회 — 환경변수/테스트 덮어쓰기가 즉시 반영되도록
        if top["label"] != "chat" and score < RAG_MIN_CONFIDENCE:
            logger.info(f"🔎 검색분류 신뢰도 미달({top['label']} {score:.2f} < {RAG_MIN_CONFIDENCE}) → chat 폴백")
            return {"label": "chat", "confidence": score, "rule": "low_confidence"}
        return {"label": top["label"], "confidence": score, "rule": "model"}


# ──────────────────────────────────────────────────────────────────────────────
# 프로세스 싱글턴 — 메인 서버(Core.server.app) 프로세스에서 1회만 로드한다
# ──────────────────────────────────────────────────────────────────────────────
_router: "IntentRouter | None" = None
_router_lock = threading.Lock()
# 로드가 한 번 실패하면 True — 매 턴 디스크를 두드리지 않도록 즉시 폴백한다.
# 설정 저장 시 서버가 재시작되므로 재시도는 그때 일어난다.
_load_failed = False


def get_router() -> "IntentRouter | None":
    """라우터 싱글턴을 돌려준다. 모델 폴더 없음/로드 실패면 None."""
    global _router, _load_failed
    if _router is not None:
        return _router

    with _router_lock:
        if _router is not None or _load_failed:
            return _router

        model_dir = server_config.FILTER.LOCATION_ROUTER
        if not model_dir or not os.path.isdir(model_dir):
            logger.warning(
                f"⚠️ 검색분류 모델 경로 없음: '{model_dir}' — 모든 입력을 chat으로 처리합니다."
            )
            _load_failed = True
            return None

        use_gpu = bool(server_config.FILTER.FILTER_USE_GPU)
        pinned = onnx_device.pinned_options_for_gpu_index(
            getattr(server_config.FILTER, "FILTER_GPU_INDEX", -1)) if use_gpu else None
        try:
            logger.info(f"🔹 검색분류 모델 로드 시작 (경로: {model_dir}, GPU: {use_gpu})")
            _router = IntentRouter(model_dir, use_gpu=use_gpu, pinned_so=pinned)
            logger.info("✅ 검색분류 모델 로드 완료")
        except Exception as e:
            _load_failed = True
            logger.error(f"❌ 검색분류 모델 로드 실패: {e} — 모든 입력을 chat으로 처리합니다.")
        return _router


def classify(text: str) -> dict:
    """발화를 분류한다. 라우터 사용 불가 시 chat 폴백 — 채팅은 계속 동작해야 한다."""
    router = get_router()
    if router is None:
        return {"label": "chat", "confidence": 1.0, "rule": "router_unavailable"}
    try:
        return router.route(text)
    except Exception as e:
        logger.error(f"❌ 검색분류 추론 실패: {e} — chat으로 폴백")
        return {"label": "chat", "confidence": 1.0, "rule": "route_error"}
