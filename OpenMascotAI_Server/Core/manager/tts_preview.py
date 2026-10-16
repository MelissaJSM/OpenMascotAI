# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/tts_preview.py
# 참조 음성 미리듣기(보고서 F18, 결정 G6) — 관리 패널 TTS 탭에서 고른 감정·참조 음성(파일·대사·언어)과 문장으로 TTS 서버에 직접
# 합성을 요청한다(저장 → 재시작 → 대화로 확인하던 한 바퀴를 줄인다). TTS 서버는 기동마다 감독자가 만든 키를 요구하므로
# (보안 S9·S3) 이번 기동의 키(Supervisor.tts_api_key)를 Bearer로 싣는다. 요청 본문은 tts_client.build_payload와 같다.
# 대화와 겹치지 않게: 메인 서버 /hb/state의 turn_active(채팅 턴 대기·진행)·tts_busy(합성 중)가 참이면 거절한다(라우트가 409).
# 참조 파일은 허용 폴더 안의 .wav만 — 사용자 폴더(홈), 내장 기본 음성 폴더, 지금 저장된 참조 음성들의 폴더. 서버 data 폴더
# (DB·비밀값)는 그 안에 있어도 거부. 네트워크 경로(\\서버\공유)는 파일을 건드리기 전에 거부한다(접속 시도로 계정 정보가
# 새지 않게 — 판정은 파일 선택기와 같은 path_guard). 상대 경로·..·심볼릭 링크로 빠져나가는 경로는 실제 경로(realpath)로 판정해
# 막는다.
# 거절 문구는 쉬운 말과 할 일(목소리·듣기 탭의 이름 — 파일 이름만), 받은 경로·형식 이름 같은 원문은 tech로 따로 싣는다(웹 '▸ 자세히' — 스펙
# 2026-10-13 control-panel-ui §6).
# 부르는 곳: Core/manager/routes/tts.py(POST /api/tts/preview). 말 속도 후처리는 Core/speech/tts_speed(라우트가 적용).
# EN: Reference-audio preview for the panel's TTS tab — validates the request (emotion, reference file/line/language,
#     sentence, language, speed), keeps the reference file inside allowed folders (home, bundled voices, folders of
#     saved overrides; never the server data folder or a network path), reads the main server's busy flags from
#     /hb/state and posts the synthesis straight to the TTS server with the per-launch key. Used by routes/tts.py.
# ──────────────────────────────────────────────────────────────────────────────
import os
from dataclasses import dataclass

import Core.runtime.server_config as server_config
from Core.manager import config_service, path_guard
from Core.runtime import access_guard
from Core.runtime.process_utils import probe_host
from Core.runtime.ui_text import ui_fields, ui_text

SENTENCE_MAX_CHARS = 200            # 미리 들을 문장 상한 — 미리듣기는 한두 문장이면 된다(합성이 길어지지 않게)
PROMPT_TEXT_MAX_CHARS = 300         # 참조 음성 대사 상한
PATH_MAX_CHARS = 1024
REF_FILE_MAX_BYTES = 50 * 1024 * 1024   # 참조 음성 파일 상한(권장 3~10초 — 넉넉히)
TTS_TIMEOUT_SEC = 60.0              # 합성 요청 상한(tts_client와 같다)
STATE_TIMEOUT_SEC = 1.5             # 메인 서버 /hb/state 조회 상한
TEXT_LANGS = ("ko", "ja", "zh", "en", "auto")    # 합성 언어 — TTS 탭 언어 선택과 같은 값
# 문장을 비우면 쓰는 언어별 기본 문장 — 합성할 소리 내용이라 화면 번역 대상이 아니다
DEFAULT_SENTENCES = {
    "ko": "안녕하세요. 지금 들리는 목소리로 대답할게요.",   # loc-ignore — 미리듣기 합성 문장(소리 내용)
    "ja": "こんにちは。この声でお話しします。",
    "en": "Hello. This is the voice I will answer with.",
    "zh": "你好，我会用这个声音回答你。",
    "auto": "안녕하세요. 지금 들리는 목소리로 대답할게요.",   # loc-ignore — 미리듣기 합성 문장(소리 내용)
}


class PreviewError(Exception):
    """미리듣기 거절 — HTTP 상태, 기계가 읽는 code, 사람 말 사유(ui_fields("msg", …)), 원문(tech — 받은 경로 등, 웹 '▸ 자세히', 없으면 "")."""

    def __init__(self, status: int, code: str, problem: dict, tech=""):
        """status·code·problem(ui_fields("msg", …))·tech(글 또는 ui_text)를 담는다 — 라우트가 {"detail", "detail_i18n", "code", "tech",
        "tech_i18n"}로 바꾼다."""
        super().__init__(problem.get("msg"))
        self.status, self.code, self.problem, self.tech = status, code, problem, tech


def _bad_request(problem: dict, tech="") -> PreviewError:
    """400 bad_request 거절 — problem은 호출부가 ui_fields("msg", 리터럴, …)로 만든다(i18n 추출은 리터럴만 본다)."""
    return PreviewError(400, "bad_request", problem, tech)


def _bad_path(problem: dict, tech="") -> PreviewError:
    """400 bad_path 거절 — 목소리 파일이 허용되지 않음. tech는 받은 경로 같은 원문('▸ 자세히')."""
    return PreviewError(400, "bad_path", problem, tech)


# 요청 칸 → 화면 이름(거절 문구에 칸 키 대신 넣는다 — 받는 쪽이 번역, 목소리·듣기 탭의 이름)
_FIELD_NAMES = {"path": ui_text("목소리 파일"), "text": ui_text("그 파일에서 하는 말"), "lang": ui_text("목소리 파일의 언어"),
                "sentence": ui_text("미리 들을 문장"), "text_lang": ui_text("읽을 언어")}


@dataclass(frozen=True)
class PreviewRequest:
    """검증을 마친 미리듣기 요청. path가 ""이면 그 감정의 내장 기본 목소리(대사·언어도 기본값)."""
    emotion: str
    path: str
    text: str
    lang: str
    sentence: str
    text_lang: str
    speed: float


def _text_field(data: dict, name: str, limit: int) -> str:
    """선택 글 칸 — 없으면 "", 문자열이 아니거나 limit을 넘으면 400(웹의 두 글 칸 — 미리 들을 문장·그 파일에서 하는 말 — 은 같은 maxlength라
    저장해 둔 긴 글을 미리 들을 때만 넘는다)."""
    value = data.get(name)
    if value is None:
        return ""
    if not isinstance(value, str):
        raise _bad_request(ui_fields("msg", "'{0}' 칸에는 글을 넣어야 합니다", _FIELD_NAMES.get(name, name)))
    value = value.strip()
    if len(value) > limit:
        raise _bad_request(ui_fields("msg", "'{0}'은(는) {1}자까지 쓸 수 있습니다 — 줄여서 다시 누르세요", _FIELD_NAMES.get(name, name), limit))
    return value


def parse_request(data: dict) -> PreviewRequest:
    """요청 본문 → PreviewRequest. 감정·언어·말 속도·글 길이가 어긋나면 PreviewError(400 bad_request). 파일은 보지 않는다.

    emotion: 감정 키(필수). path·text·lang: 참조 음성 파일·그 대사·대사 언어(path가 비면 내장 기본 목소리, lang 기본 ko).
    sentence: 미리 들을 문장(비면 합성 언어별 기본 문장). text_lang: 합성 언어(없으면 저장된 TTS 언어). speed: 0.8~1.3
    (없으면 저장된 말 속도)."""
    emotion = data.get("emotion")
    if emotion not in server_config.TTS_EMOTION_KEYS:
        raise _bad_request(ui_fields("msg", "알 수 없는 감정입니다 — 페이지를 새로 읽은 뒤 다시 누르세요"),
                           ui_text("감정은 {0} 중 하나여야 합니다", ", ".join(server_config.TTS_EMOTION_KEYS)))
    path = _text_field(data, "path", PATH_MAX_CHARS)
    text = _text_field(data, "text", PROMPT_TEXT_MAX_CHARS)
    lang = (_text_field(data, "lang", 8) or "ko").lower()
    if lang not in server_config.TTS_PROMPT_LANGS:
        raise _bad_request(ui_fields("msg", "고를 수 없는 언어입니다 — 한국어·일본어·영어·중국어 중에서 고르세요"),
                           ui_text("참조 음성 대사 언어는 {0} 중 하나여야 합니다", "/".join(server_config.TTS_PROMPT_LANGS)))
    text_lang = (_text_field(data, "text_lang", 8) or str(server_config.TTS.TTS_LANGUAGE or "ko")).lower()
    if text_lang not in TEXT_LANGS:
        raise _bad_request(ui_fields("msg", "읽을 언어를 알아보지 못했습니다 — '읽을 언어'를 다시 고르세요"),
                           ui_text("합성 언어는 {0} 중 하나여야 합니다", "/".join(TEXT_LANGS)))
    sentence = _text_field(data, "sentence", SENTENCE_MAX_CHARS) or DEFAULT_SENTENCES[text_lang]
    speed = data.get("speed")
    if speed is None:
        speed = server_config.TTS.TTS_SPEED
    elif config_service.validate_numbers({"TTS_SPEED": speed}, {})[0]:      # 저장값과 같은 규칙(NUMBER_RULES)
        raise _bad_request(ui_fields("msg", "말 속도는 {0}~{1} 사이의 숫자여야 합니다",
                                     server_config.TTS_SPEED_MIN, server_config.TTS_SPEED_MAX))
    return PreviewRequest(emotion=emotion, path=path, text=text, lang=lang, sentence=sentence, text_lang=text_lang,
                          speed=server_config.normalize_tts_speed(speed))


# ── 참조 파일 허용 폴더 ──────────────────────────────────────────────────────
def home_dir() -> str:
    """사용자 폴더(홈) — 테스트가 바꿔 끼운다."""
    return os.path.expanduser("~")


def _norm(path: str) -> str:
    """비교용 실제 경로(심볼릭 링크·..를 푼 뒤 대소문자 정규화)."""
    return os.path.normcase(os.path.realpath(path))


def _inside(path: str, root: str) -> bool:
    """path(정규화)가 root(정규화) 자신이거나 그 아래인가 — 드라이브가 다르면 거짓."""
    try:
        return os.path.commonpath([path, root]) == root
    except ValueError:
        return False


# 장치·네트워크 경로 판정(글자만, 검토 S8 #3)은 파일 선택기(browse.py)와 같은 path_guard를 쓴다(검토 W3 #1에서 공용으로 올림)
_is_device = path_guard.is_device_path
_is_network = path_guard.is_network_path


def allowed_roots(resolve: bool = True) -> list:
    """참조 음성으로 미리 들을 수 있는 폴더(정규화) — 사용자 폴더, 내장 기본 음성 폴더, 지금 저장된 참조 음성들의 폴더.

    resolve=False는 글자만으로 정규화한 목록(abspath — 파일 시스템을 건드리지 않는다): 허용 폴더 밖 경로를 실제 경로를 풀기
    전에 거르는 데 쓴다. resolve=True(기본)는 실제 경로(realpath) 목록: 링크·정션으로 빠져나가는 경로를 막는 최종 판정용."""
    from Core.speech import tts_client
    roots = [home_dir()]
    roots += [os.path.dirname(tts_client.default_ref_audio(key)["path"]) for key in server_config.TTS_EMOTION_KEYS]
    for item in (server_config.TTS.REF_AUDIO_OVERRIDES or {}).values():
        saved = str((item or {}).get("path") or "")
        if saved and os.path.isabs(saved) and not _is_network(saved) and not _is_device(saved):
            roots.append(os.path.dirname(saved))
    out = []
    for root in roots:
        norm = _norm(root) if resolve else os.path.normcase(os.path.abspath(root))
        if norm not in out:
            out.append(norm)
    return out


def _refuse_outside(norm: str, data_root: str, roots: list, raw: str) -> None:
    """정규화한 경로가 서버 data 폴더 안이거나 허용 폴더 밖이면 PreviewError(400 bad_path). 글자 판정·실제 경로 판정이 함께 쓴다."""
    if _inside(norm, data_root):
        raise _bad_path(ui_fields("msg", "서버의 data 폴더에 있는 파일은 쓸 수 없습니다 — 다른 폴더의 파일을 고르세요"), raw)
    if not any(_inside(norm, root) for root in roots):
        raise _bad_path(ui_fields("msg", "이 폴더의 파일은 미리 들을 수 없습니다 — 사용자 폴더(예: 문서) 안으로 옮긴 뒤 고르세요"), raw)


def check_ref_path(path: str) -> str:
    """참조 음성 경로 검사 → 합성에 쓸 실제 경로. 안 되면 PreviewError(400 bad_path). 디스크를 본다(스레드에서 부른다).

    순서가 계약이다: 장치·네트워크 경로는 파일을 건드리기 전에 거부(구분자를 맞춘 글자로) → 전체 경로·.wav → 글자만 정규화한
    경로(abspath)가 서버 data 폴더 밖이고 허용 폴더 안(여기까지 파일 시스템을 건드리지 않는다 — 다른 드라이브·연결된 네트워크
    드라이브 경로는 실제 경로를 풀지 않고 거른다) → 실제 경로(realpath)로 같은 판정을 다시(링크·정션 탈출) → 파일 있음·크기 →
    WAV 머리글을 읽을 수 있음(config_service의 저장 검증과 같은 판독기)."""
    raw = str(path or "").strip()
    if _is_device(raw):
        raise _bad_path(ui_fields("msg", "이런 형식의 경로는 쓸 수 없습니다 — 이 컴퓨터에 있는 파일을 다시 고르세요"), raw)
    if _is_network(raw):
        raise _bad_path(ui_fields("msg", "네트워크에 있는 파일은 미리 들을 수 없습니다 — 이 컴퓨터에 있는 파일을 고르세요"), raw)
    if not os.path.isabs(raw):
        raise _bad_path(ui_fields("msg", "파일 위치를 알아보지 못했습니다 — 파일을 다시 고르세요"), raw)
    if not raw.lower().endswith(".wav"):
        raise _bad_path(ui_fields("msg", "wav 파일만 미리 들을 수 있습니다({0}) — wav 파일을 고르세요", os.path.basename(raw)))
    data_dir = os.path.dirname(os.path.abspath(server_config.DB_PATH))
    # 1차: 글자만(파일 시스템을 건드리지 않는다) — 허용 폴더 밖이면 실제 경로를 풀지 않고 거절한다
    _refuse_outside(os.path.normcase(os.path.abspath(raw)), os.path.normcase(data_dir), allowed_roots(resolve=False), raw)
    # 2차: 실제 경로로 — 허용 폴더 안의 링크·정션이 밖(또는 네트워크)을 가리키면 거절한다
    real = os.path.realpath(raw)
    if _is_network(real) or _is_device(real):
        raise _bad_path(ui_fields("msg", "네트워크에 있는 파일은 미리 들을 수 없습니다 — 이 컴퓨터에 있는 파일을 고르세요"), raw)
    _refuse_outside(os.path.normcase(real), _norm(data_dir), allowed_roots(), raw)
    if not os.path.isfile(real):
        raise _bad_path(ui_fields("msg", "파일을 찾지 못했습니다({0}) — 옮기거나 지웠다면 다시 고르세요", os.path.basename(raw)), raw)
    if os.path.getsize(real) > REF_FILE_MAX_BYTES:
        raise _bad_path(ui_fields("msg", "파일이 너무 큽니다({0}) — {1}MB보다 작은 파일을 고르세요",
                                  os.path.basename(raw), REF_FILE_MAX_BYTES // (1024 * 1024)))
    if config_service._wav_duration(real) is None:
        raise _bad_path(ui_fields("msg", "파일을 읽지 못했습니다({0}) — 녹음 프로그램에서 wav로 다시 저장한 파일을 고르세요",
                                  os.path.basename(raw)),
                        ui_text("WAV 헤더를 읽을 수 없습니다(PCM .wav 권장) — {0}", raw))
    return real


def build_payload(req: PreviewRequest, real_path: str) -> dict:
    """TTS 서버 요청 본문 — 참조 파일이 없으면(빈 path) 그 감정의 내장 기본 목소리·대사·언어."""
    from Core.speech import tts_client
    if req.path:
        ref = {"path": real_path, "text": req.text, "lang": req.lang}
    else:
        ref = tts_client.default_ref_audio(req.emotion)
    return tts_client.build_payload(req.sentence, ref, req.text_lang)


# ── 메인 서버·TTS 서버 호출 ───────────────────────────────────────────────────
async def main_state(*, transport=None):
    """메인 서버 /hb/state(대화·합성 진행 표시 포함) — 준비 전(503)·연결 실패·200이 아니면 None. 접속 토큰이 켜져 있으면 싣는다."""
    import httpx
    url = f"http://{probe_host(server_config.PORTS.MAIN_SERVER_HOST)}:{server_config.PORTS.MAIN_SERVER_PORT}/hb/state"
    try:
        async with httpx.AsyncClient(timeout=STATE_TIMEOUT_SEC, transport=transport) as client:
            resp = await client.get(url, headers=access_guard.auth_headers())
    except Exception:       # noqa: BLE001 — 조회 실패는 "준비 전"과 같게 다룬다(라우트가 503)
        return None
    if resp.status_code != 200:
        return None
    try:
        body = resp.json()
    except ValueError:
        return None
    return body if isinstance(body, dict) else None


async def post_tts(payload: dict, key: str, *, transport=None):
    """TTS 서버 /tts에 합성을 요청한다 → (wav 바이트, "") 또는 (None, 실패 사유 — '▸ 자세히'에 둘 짧은 글: TTS 서버가 오류로 답했으면
    "HTTP nnn", 제때 답이 없으면 "60s timeout", 닿지 못했으면 예외 이름 — 라우트가 "HTTP "로 시작하는지로 할 일을 가른다).
    이번 기동의 키를 Authorization: Bearer로 싣는다(tts_launcher가 요구). 대사·문장은 사유에 싣지 않는다."""
    import httpx
    url = f"http://{probe_host(server_config.PORTS.TTS_HOST)}:{server_config.PORTS.TTS_PORT}/tts"
    headers = {"Authorization": f"Bearer {key}"} if key else {}
    try:
        async with httpx.AsyncClient(timeout=TTS_TIMEOUT_SEC, transport=transport) as client:
            resp = await client.post(url, json=payload, headers=headers)
    except httpx.TimeoutException:
        return None, f"{int(TTS_TIMEOUT_SEC)}s timeout"
    except Exception as e:      # noqa: BLE001 — 연결 실패 등은 사유만 돌려준다(라우트가 502)
        return None, type(e).__name__
    if resp.status_code != 200 or not resp.headers.get("content-type", "").startswith("audio/wav"):
        return None, f"HTTP {resp.status_code}"
    return resp.content, ""
