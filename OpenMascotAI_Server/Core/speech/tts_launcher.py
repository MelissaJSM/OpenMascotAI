# ──────────────────────────────────────────────────────────────────────────────
# Core/speech/tts_launcher.py
# TTS 서버(GPT-SoVITS Lib/GptSoVits/api_v2.py) 기동 래퍼(보안 부록 S9). api_v2.py는 저장소 밖(zip 배포)이라 고치지 않고,
# 이 런처가 원래 실행(`python api_v2.py -a … -p … -d …`)과 같은 조건 — 작업 폴더 Lib/GptSoVits·sys.argv·sys.path[0] —
# 으로 모듈을 불러온 뒤
#   · 제어 라우트(/control: 종료·재실행, /set_*: 모델·참조 음성 바꾸기)를 떼고
#   · 기동마다 감독자가 만든 비밀값(TTS_API_KEY 환경 변수)을 Authorization: Bearer로 요구하는 미들웨어를 씌워
# 원래처럼 uvicorn으로 띄운다. 키가 없으면 띄우지 않는다.
# 모듈 머리는 표준 라이브러리만 불러온다 — api_v2보다 먼저 다른 패키지를 불러오면 원래 실행과 import 순서가 달라진다.
# 실행: 감독자(Core/manager/supervisor_launch._start_tts)가 `python <이 파일> -a host -p port -d device`(cwd=Lib/GptSoVits).
# EN: Launch wrapper for the GPT-SoVITS api_v2 server, which lives outside the repo. Loads api_v2 exactly as a direct
#     run would (cwd, argv, sys.path[0]), drops the /control and /set_* routes, requires the per-launch TTS_API_KEY as a
#     Bearer token on every request, then serves it with uvicorn as before. Standard-library imports only up front.
# ──────────────────────────────────────────────────────────────────────────────
import hmac
import importlib.util
import os
import signal
import sys
import traceback

# 감독자가 기동마다 만들어 이 프로세스와 메인 서버 env에 넣는 키 — 메인 서버의 tts_client가 같은 키를 보낸다.
KEY_ENV = "TTS_API_KEY"

_PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
API_V2_PATH = os.path.join(_PROJECT_ROOT, "Lib", "GptSoVits", "api_v2.py")

# 떼어 낼 제어 라우트 — 프로세스를 끝내거나 다시 띄우는 /control과 서버 상태를 바꾸는 /set_*.
_CONTROL_PATH = "/control"
_SET_PREFIX = "/set_"

_UNAUTHORIZED_BODY = b'{"message":"unauthorized"}'


def is_control_route(path: str) -> bool:
    """떼어 낼 제어 라우트 경로인지(/control 또는 /set_로 시작)."""
    return path == _CONTROL_PATH or str(path).startswith(_SET_PREFIX)


def strip_control_routes(app) -> list:
    """FastAPI 앱의 라우트 목록에서 제어 라우트를 떼어 낸다 → 뗀 경로 목록. 합성(/tts) 등 나머지는 그대로 둔다."""
    routes = app.router.routes
    removed = [r.path for r in routes if is_control_route(getattr(r, "path", ""))]
    routes[:] = [r for r in routes if not is_control_route(getattr(r, "path", ""))]
    return removed


class BearerKeyMiddleware:
    """모든 HTTP·WebSocket 요청에 Authorization: Bearer <key>를 요구하는 ASGI 미들웨어 — 없거나 틀리면 401(상수 시간 비교).

    lifespan 등 다른 scope는 그대로 넘긴다. 빈 키로는 만들 수 없다(ValueError) — 열린 서버를 실수로 띄우지 않게.
    """

    def __init__(self, app, key: str):
        """app: 감쌀 ASGI 앱(api_v2.APP). key: 기동마다 받은 비밀값."""
        if not key:
            raise ValueError("TTS API key is empty")
        self.app = app
        self._key = key.encode("utf-8")

    def _authorized(self, scope) -> bool:
        """요청 헤더의 Authorization이 "Bearer <key>"인지(스킴은 대소문자 무시)."""
        for name, value in scope.get("headers") or ():
            if name == b"authorization":
                scheme, _, token = value.partition(b" ")
                return scheme.lower() == b"bearer" and hmac.compare_digest(token.strip(), self._key)
        return False

    async def __call__(self, scope, receive, send):
        """키가 맞는 요청만 앱으로 넘긴다."""
        kind = scope.get("type")
        if kind not in ("http", "websocket") or self._authorized(scope):
            await self.app(scope, receive, send)
            return
        if kind == "websocket":
            await receive()                                     # websocket.connect — 수락하지 않고 닫는다
            await send({"type": "websocket.close", "code": 1008})
            return
        await send({"type": "http.response.start", "status": 401,
                    "headers": [(b"content-type", b"application/json"),
                                (b"content-length", str(len(_UNAUTHORIZED_BODY)).encode("ascii")),
                                (b"www-authenticate", b"Bearer")]})
        await send({"type": "http.response.body", "body": _UNAUTHORIZED_BODY})


def load_api_v2(path: str, argv: list):
    """api_v2.py를 직접 실행할 때와 같은 조건으로 불러온 모듈(이름 api_v2)을 돌려준다.

    작업 폴더는 그 파일의 폴더(모델 상대 경로·os.getcwd()를 쓰는 모듈 때문), sys.argv는 [그 파일, *argv](모듈이 import
    때 인자를 해석한다), sys.path[0]은 그 폴더 — 스크립트로 띄운 이 런처의 폴더(Core/speech)가 맨 앞에 있으면 바꿔
    그 폴더의 모듈이 TTS 쪽 이름을 가리지 않게 한다. 직접 실행 블록(__main__)은 돌지 않는다(이 런처가 대신 띄운다).
    """
    path = os.path.abspath(path)
    folder = os.path.dirname(path)
    here = os.path.normcase(os.path.dirname(os.path.abspath(__file__)))
    os.chdir(folder)
    sys.argv = [path, *argv]
    if sys.path and os.path.normcase(os.path.abspath(sys.path[0] or os.curdir)) == here:
        sys.path[0] = folder
    else:
        sys.path.insert(0, folder)
    spec = importlib.util.spec_from_file_location("api_v2", path)
    module = importlib.util.module_from_spec(spec)
    sys.modules["api_v2"] = module
    spec.loader.exec_module(module)
    return module


def main(argv=None) -> int:
    """키 확인 → api_v2 불러오기 → 제어 라우트 떼기 → 키 미들웨어를 씌워 원래와 같은 바인드로 uvicorn 실행.

    argv: api_v2에 넘길 인자(기본은 이 프로세스의 인자). 키·파일이 없으면 0이 아닌 코드로 끝난다(감독자가 기동 실패로 본다).
    uvicorn 실행이 예외로 끝나면 원래 api_v2와 같이 스스로 SIGTERM한다.
    """
    args = list(sys.argv[1:] if argv is None else argv)
    key = os.environ.get(KEY_ENV, "")
    if not key:
        print(f"❌ {KEY_ENV}가 없어 TTS 서버를 띄우지 않습니다 — 관리 패널에서 서버를 시작하세요")
        return 2
    if not os.path.isfile(API_V2_PATH):
        print(f"❌ TTS 서버 파일(api_v2.py)이 없습니다: {API_V2_PATH} — 라이브러리 탭 → 필수 파일에서 GptSoVits를 받으세요")
        return 2

    api_v2 = load_api_v2(API_V2_PATH, args)
    removed = strip_control_routes(api_v2.APP)
    print(f"🔒 TTS 제어 라우트 비활성({', '.join(removed) or '-'}) · 모든 요청에 기동 키 확인")

    import uvicorn          # api_v2가 이미 불러온 모듈 — import 순서에 영향 없음

    host = None if api_v2.host == "None" else api_v2.host     # 원래와 같이 "-a None"은 이중 스택
    try:
        uvicorn.run(app=BearerKeyMiddleware(api_v2.APP, key), host=host, port=api_v2.port, workers=1)
    except Exception:
        traceback.print_exc()
        os.kill(os.getpid(), signal.SIGTERM)
    return 0


if __name__ == "__main__":
    sys.exit(main())
