# ──────────────────────────────────────────────────────────────────────────────
# Core/jarvis/file_view.py
# 자비스 파일 보기(view_file, 보고서 F21)의 서버 몫 — 종류 판정·문서(PDF·DOCX) 텍스트 추출·구 클라 안내.
# 이미지(jpg·jpeg·png)는 클라가 기존 업로드 경로(/upload/image, 업로드 상한 그대로)로 올리고 image_id를 tool_result로
# 돌려준다(Core/jarvis/turn이 capture_screen처럼 다음 호출에 붙인다). WebP는 받지 않는다(조정자 결정 G22 — 모델에는 JPEG·PNG만
# 붙인다, Core/llm/payload.image_mime). 업로드 엔드포인트 자체는 지금처럼 WebP도 받는다. 문서는 서버가 tool_request 없이 직접 읽는다 — 그래서
# 클라와 같은 PC(루프백 접속)일 때만 읽고, 경로 규칙은 클라 JarvisPaths.Normalize와 같다(따옴표·%ENV%·~·폴더 별칭·바탕화면 기준).
# 읽기는 기존 파일 도구처럼 폴더를 가리지 않는다(시스템 폴더 보호는 쓰기 쪽 규칙). 네트워크(UNC)·장치 경로는 파일 시스템을
# 건드리기 전에 글자로 거른다(S8 tts_preview.check_ref_path 선례) — 실제 경로를 풀면 그 순간 네트워크 접속이 일어난다.
# PDF는 선택 의존성 pypdf(순수 파이썬, 처음 쓸 때 불러온다 — 없으면 "문서 보기 사용 불가"로 답하고 서버는 그대로 뜬다),
# DOCX는 표준 zipfile + XML(word/document.xml만, DTD·엔티티가 있으면 거부). 추출은 DOC_EXTRACT_MAX_CHARS에서 멈추고,
# 모델에게는 도구 결과 상한(MAX_OUTPUT_CHARS) 안의 창(DOC_WINDOW_CHARS)과 잘림 표시·이어 읽기 위치(start=)를 준다.
# 결과는 {ok, output[, error]} — 사람 말(output)은 모델이 읽는 LLM 전용 한국어, error는 짧은 코드.
# EN: Server side of the Jarvis view_file tool. Images are attached by the client via the existing upload endpoint;
#     PDF/DOCX are read here (local clients only) with client-identical path rules, UNC/device paths refused before any
#     filesystem access, optional pypdf (lazy import) and zipfile/XML for DOCX, a 20k-char extraction cap and a windowed
#     output that fits the tool-result cap with a truncation/continue marker. Returns {ok, output[, error]}; never raises.
# ──────────────────────────────────────────────────────────────────────────────
import io
import os
import re
import zipfile
import xml.etree.ElementTree as ElementTree

# view_file이 클라에 첨부를 요청하는 이미지 — 업로드 허용 목록(upload_limits.IMAGE_EXTENSIONS)에서 WebP를 뺀 것(G22).
IMAGE_EXTENSIONS = (".jpg", ".jpeg", ".png")
DOCUMENT_EXTENSIONS = (".pdf", ".docx")
# 문서 한 개에서 뽑는 글자 상한 — 이 뒤는 읽지 않는다(시간·메모리 상한). 모델은 창 단위로 이어 읽는다.
DOC_EXTRACT_MAX_CHARS = 20000
# 한 번에 돌려주는 본문 글자 — 머리말·잘림 표시를 더해도 도구 결과 상한(catalog.MAX_OUTPUT_CHARS 2000) 안에 들어야 한다.
DOC_WINDOW_CHARS = 1800
DOC_MAX_BYTES = 50 * 1024 * 1024          # 읽을 문서 파일 크기 상한
DOC_MAX_PAGES = 300                        # PDF에서 훑을 쪽 상한(글자 없는 스캔본이 수천 쪽이어도 끝이 있게)
DOCX_XML_MAX_BYTES = 30 * 1024 * 1024      # word/document.xml을 풀었을 때의 크기 상한(압축 폭탄 방지 — 풀기 전에 본다)
_NAME_MAX_CHARS = 60                       # 머리말에 싣는 파일 이름 글자 상한

# 구 클라(view_file을 모르는 K10 이전)가 tool_result로 돌려주는 오류 코드 — 클라 디스패처는 모르는 도구에 not_implemented.
_UNKNOWN_TOOL_ERRORS = frozenset({"not_implemented", "unknown_tool"})
ATTACH_UNSUPPORTED_MESSAGE = "이 버전의 클라이언트는 파일 첨부를 지원하지 않아요"  # loc-ignore

_W = "{http://schemas.openxmlformats.org/wordprocessingml/2006/main}"
_ENV_VAR = re.compile(r"%([A-Za-z_][A-Za-z0-9_]*)%")
_BLANK_RUN = re.compile(r"\n{3,}")

# 클라 JarvisPaths.KnownFolder와 같은 별칭(첫 경로 조각) → 알려진 폴더 키. "~"는 홈.
_FOLDER_ALIASES = {
    "desktop": "Desktop", "바탕화면": "Desktop", "바탕 화면": "Desktop",  # loc-ignore
    "documents": "Documents", "문서": "Documents", "내 문서": "Documents",  # loc-ignore
    "downloads": "Downloads", "다운로드": "Downloads",  # loc-ignore
    "pictures": "Pictures", "사진": "Pictures", "그림": "Pictures",  # loc-ignore
    "music": "Music", "음악": "Music",  # loc-ignore
    "videos": "Videos", "동영상": "Videos", "비디오": "Videos",  # loc-ignore
    "home": "~", "홈": "~", "~": "~",  # loc-ignore
}
# SHGetKnownFolderPath의 폴더 ID — 클라와 같이 OneDrive 백업·위치를 옮긴 폴더도 따라간다(D31).
_KNOWN_FOLDER_IDS = {
    "Desktop": "B4BFCC3A-DB2C-424C-B029-7FE99A87C641",
    "Documents": "FDD39AD0-238F-46AF-ADB4-6C85480369C7",
    "Downloads": "374DE290-123F-4565-9164-39C4925E467B",
    "Pictures": "33E28130-4E1E-4676-835A-98395C3BC3BB",
    "Music": "4BD8D571-6D19-48D3-BE97-422220080E43",
    "Videos": "18989B1D-99B5-455B-841C-AB7C74E4DDFC",
}

_NOT_LOADED = object()
_pypdf = _NOT_LOADED       # pypdf 모듈 — 처음 PDF를 읽을 때 불러온다(없으면 None). 테스트가 대역을 끼운다.


class _Refused(Exception):
    """읽기를 그만두는 사유 — (error 코드, 사람 말)을 싣고 read_document가 실패 결과로 바꾼다."""

    def __init__(self, error: str, message: str):
        super().__init__(error)
        self.error, self.message = error, message


def _fail(error: str, output: str) -> dict:
    """실패 결과 — error는 짧은 코드, output은 모델에게 보여 줄 사람 말."""
    return {"ok": False, "error": error, "output": output}


def kind_of(path) -> str | None:
    """경로의 확장자로 본 종류 — "image"(업로드 허용 이미지) / "document"(PDF·DOCX) / None(그 밖)."""
    ext = os.path.splitext(str(path or "").strip().strip('"').strip("'"))[1].lower()
    if ext in IMAGE_EXTENSIONS:
        return "image"
    if ext in DOCUMENT_EXTENSIONS:
        return "document"
    return None


def unsupported_type(path) -> dict:
    """지원하지 않는 형식 — 클라 왕복 없이 되돌리는 결과."""
    return _fail("unsupported_type", "이미지(png·jpg)와 PDF·DOCX 문서만 볼 수 있어요. "  # loc-ignore
                                     "텍스트 파일은 read_text_file로 읽으세요.")  # loc-ignore


def attach_unsupported(result: dict) -> dict | None:
    """이미지 첨부 요청에 구 클라가 '모르는 도구'로 답했으면 사람 말 결과로 바꾼다. 그 밖(성공·거부·시간 초과 등)은 None."""
    if isinstance(result, dict) and not result.get("ok") and result.get("error") in _UNKNOWN_TOOL_ERRORS:
        return _fail("attach_unsupported", ATTACH_UNSUPPORTED_MESSAGE)
    return None


# ── 경로 ────────────────────────────────────────────────────────────

def _backslashed(path: str) -> str:
    """구분자를 역슬래시로 맞춘 글 — 슬래시·역슬래시를 섞은 경로도 같은 모양으로 판정한다(글자만 본다)."""
    return str(path).replace("/", "\\")


def is_device_path(path: str) -> bool:
    r"""장치·개체 이름 공간 경로인가 — \\?\…, \\.\…, \??\…. 파일 시스템을 건드리지 않는다."""
    return _backslashed(path).startswith(("\\\\?\\", "\\\\.\\", "\\??\\"))


def is_network_path(path: str) -> bool:
    r"""네트워크(UNC) 경로인가 — 구분자를 맞춘 뒤 \\로 시작하면 참. 글자만 본다(실제 경로를 풀면 네트워크 접속이 일어난다)."""
    return _backslashed(path).startswith("\\\\")


def _known_folder(key: str) -> str | None:
    """알려진 폴더의 실제 위치(SHGetKnownFolderPath) — 윈도우가 아니거나 실패하면 None(호출자가 홈 아래 이름으로 폴백)."""
    if os.name != "nt" or key not in _KNOWN_FOLDER_IDS:
        return None
    try:
        import ctypes
        import uuid
        guid = (ctypes.c_byte * 16).from_buffer_copy(uuid.UUID(_KNOWN_FOLDER_IDS[key]).bytes_le)
        out = ctypes.c_wchar_p()
        if ctypes.windll.shell32.SHGetKnownFolderPath(ctypes.byref(guid), 0, None, ctypes.byref(out)) != 0:
            return None
        try:
            return out.value or None
        finally:
            ctypes.windll.ole32.CoTaskMemFree(out)
    except Exception:
        return None


def normalize_path(raw, *, home=None, desktop=None, known=None, env=None) -> str | None:
    """모델이 준 경로를 절대 경로로 — 클라 JarvisPaths.Normalize와 같은 순서: 따옴표 제거 → %ENV% 치환 → 구분자 통일 →
    ~ 확장 → 첫 조각 폴더 별칭 → 상대 경로는 바탕화면 기준 → abspath(글자만, 파일 시스템을 보지 않는다). 빈 입력은 None.
    home·desktop·known(키 → 경로)·env(이름 → 값)는 테스트용 주입 — 기본은 이 PC의 값."""
    if raw is None or not str(raw).strip():
        return None
    known = known or _known_folder
    env = env or os.environ.get
    home = home or os.path.expanduser("~")

    def folder(key):
        """알려진 폴더(조회 실패면 홈 아래 같은 이름)."""
        if key == "~":
            return home
        return known(key) or os.path.join(home, key)

    desktop = desktop or folder("Desktop")
    p = str(raw).strip().strip('"')
    p = _ENV_VAR.sub(lambda m: env(m.group(1)) or m.group(0), p)
    p = p.replace("/", os.sep)
    if p == "~":
        return home
    if p.startswith("~" + os.sep):
        p = os.path.join(home, p[2:])
    head, sep, rest = p.partition(os.sep)
    alias = _FOLDER_ALIASES.get(head.strip().lower())
    if alias is not None:
        base = desktop if alias == "Desktop" else folder(alias)
        p = os.path.join(base, rest) if sep else base
    if not os.path.isabs(p):
        p = os.path.join(desktop, p)
    return os.path.abspath(p)


# ── 추출 ────────────────────────────────────────────────────────────

def _pdf_module():
    """pypdf를 처음 쓸 때 불러온다 — 없으면 None(PDF만 '사용 불가', 서버·DOCX는 그대로)."""
    global _pypdf
    if _pypdf is _NOT_LOADED:
        try:
            import pypdf
            _pypdf = pypdf
        except ImportError:
            _pypdf = None
    return _pypdf


def extract_pdf_text(path: str, limit: int) -> tuple:
    """PDF 본문 → (글, 쪽 수, 잘린 까닭). 까닭은 None(다 읽음)·"chars"(글자 limit에 닿음)·"pages"(DOC_MAX_PAGES까지만 훑음).
    둘 중 하나에 닿으면 그만 읽는다. 암호는 빈 암호만 시도한다."""
    pdf = _pdf_module()
    if pdf is None:
        raise _Refused("pdf_unavailable", "문서 보기 사용 불가 — PDF를 읽는 구성 요소(pypdf)가 설치돼 있지 않아요.")  # loc-ignore
    try:
        reader = pdf.PdfReader(path)
        if getattr(reader, "is_encrypted", False):
            try:
                opened = reader.decrypt("")
            except Exception:
                opened = 0
            if not opened:
                raise _Refused("encrypted", "암호가 걸린 PDF는 읽을 수 없어요.")  # loc-ignore
        pages = list(reader.pages)
    except _Refused:
        raise
    except Exception:
        raise _Refused("read_failed", "PDF를 읽지 못했어요(손상된 파일일 수 있어요).")  # loc-ignore
    parts, size, cut = [], 0, None
    for i, page in enumerate(pages):
        if size >= limit:
            cut = "chars"
            break
        if i >= DOC_MAX_PAGES:
            cut = "pages"
            break
        try:
            text = (page.extract_text() or "").strip()
        except Exception:
            text = ""                       # 한 쪽이 깨져도 나머지는 읽는다
        if text:
            parts.append(text)
            size += len(text) + 2
    text = "\n\n".join(parts)
    if len(text) > limit:
        cut = "chars"
    return text[:limit], len(pages), cut


# XML 머리의 인코딩 선언(ASCII 호환 인코딩일 때만 바이트로 읽힌다).
_XML_ENCODING = re.compile(rb"^\s*<\?xml[^>]*?encoding\s*=\s*[\"']([A-Za-z0-9._-]+)[\"']")
_DTD_MARK = re.compile(r"<!\s*(?:DOCTYPE|ENTITY)", re.IGNORECASE)


def _xml_text(data: bytes) -> str:
    """XML 바이트를 글로 — BOM(UTF-8·UTF-16·UTF-32), BOM 없는 UTF-16의 첫 '<' 모양, 머리 인코딩 선언 순으로 인코딩을 정한다.
    DTD 검사를 이 글에서 해야 UTF-16 문서가 바이트 검사를 그냥 지나가지 않는다(S9 검토). 못 읽는 글자는 대체 문자로."""
    boms = ((b"\xef\xbb\xbf", "utf-8-sig"), (b"\xff\xfe\x00\x00", "utf-32"), (b"\x00\x00\xfe\xff", "utf-32"),
            (b"\xff\xfe", "utf-16"), (b"\xfe\xff", "utf-16"))
    encoding = next((enc for bom, enc in boms if data.startswith(bom)), None)
    if encoding is None:
        if data.startswith(b"<\x00"):
            encoding = "utf-16-le"
        elif data.startswith(b"\x00<"):
            encoding = "utf-16-be"
        else:
            declared = _XML_ENCODING.match(data)
            encoding = declared.group(1).decode("ascii") if declared else "utf-8"
    try:
        return data.decode(encoding, errors="replace")
    except LookupError:
        return data.decode("utf-8", errors="replace")


def extract_docx_text(path: str, limit: int) -> tuple:
    """DOCX 본문(word/document.xml) → (글, 잘렸는가). 문단·탭·줄바꿈을 살린다. 압축을 풀기 전에 크기를 보고, DTD·엔티티가
    든 XML은 읽지 않는다(DOCX는 쓰지 않는 기능 — 엔티티 폭탄 방지, 인코딩을 가려 디코딩한 글에서 본다)."""
    try:
        with zipfile.ZipFile(path) as z:
            info = z.getinfo("word/document.xml")
            if info.file_size > DOCX_XML_MAX_BYTES:
                raise _Refused("too_large", "문서 내용이 너무 커서 읽지 않았어요.")  # loc-ignore
            data = z.read(info)
    except _Refused:
        raise
    except Exception:
        raise _Refused("read_failed", "DOCX를 읽지 못했어요(손상됐거나 암호가 걸린 파일일 수 있어요).")  # loc-ignore
    if _DTD_MARK.search(_xml_text(data)):
        raise _Refused("read_failed", "DOCX를 읽지 못했어요(형식이 올바르지 않아요).")  # loc-ignore
    parts, size, truncated = [], 0, False
    try:
        for _, el in ElementTree.iterparse(io.BytesIO(data), events=("end",)):
            tag = el.tag
            if tag == _W + "t":
                piece = el.text or ""
            elif tag == _W + "tab":
                piece = "\t"
            elif tag in (_W + "br", _W + "cr", _W + "p"):
                piece = "\n"
            else:
                continue
            parts.append(piece)
            size += len(piece)
            if tag == _W + "p":
                el.clear()                  # 끝난 문단은 놓아준다(큰 문서의 메모리)
            if size >= limit:
                truncated = True
                break
    except ElementTree.ParseError:
        raise _Refused("read_failed", "DOCX를 읽지 못했어요(형식이 올바르지 않아요).")  # loc-ignore
    text = _BLANK_RUN.sub("\n\n", "".join(parts)).strip()
    return text[:limit], truncated or len(text) > limit


def _window(name: str, label: str, text: str, cut, start: int) -> dict:
    """본문에서 start부터 DOC_WINDOW_CHARS를 잘라 머리말·잘림 표시와 함께 돌려준다(도구 결과 상한 안).
    cut은 추출이 멈춘 까닭 — "chars"면 앞 DOC_EXTRACT_MAX_CHARS자까지만, "pages"면 앞 DOC_MAX_PAGES쪽까지만 읽었다고 알린다."""
    total = len(text)
    if start >= total:
        return _fail("past_end", f"문서 끝을 넘었어요(전체 {total:,}자).")  # loc-ignore
    chunk = text[start:start + DOC_WINDOW_CHARS]
    end = start + len(chunk)
    shown = name if len(name) <= _NAME_MAX_CHARS else name[:_NAME_MAX_CHARS - 1] + "…"
    total_label = f"{total:,}자" + (" 이상" if cut else "")  # loc-ignore
    lines = [f"[문서] {shown} · {label} · {start:,}~{end:,}자 / 전체 {total_label}", chunk]  # loc-ignore
    if end < total:
        lines.append(f"…(이어서 읽으려면 start={end})")  # loc-ignore
    elif cut == "pages":
        lines.append(f"…(문서가 길어 앞 {DOC_MAX_PAGES}쪽까지만 읽을 수 있어요)")  # loc-ignore
    elif cut:
        lines.append(f"…(문서가 길어 앞 {DOC_EXTRACT_MAX_CHARS:,}자까지만 읽을 수 있어요)")  # loc-ignore
    return {"ok": True, "output": "\n".join(lines)}


def read_document(args: dict, *, local: bool, home=None, desktop=None, known=None, env=None) -> dict:
    """view_file의 문서(PDF·DOCX) 본체 — 워커 스레드에서 부른다. local=False(다른 PC의 클라)면 읽지 않는다.

    순서가 계약이다: 원격 접속 거부 → 글자로 네트워크·장치 경로 거부 → 정규화한 글자로 한 번 더 → 문서 확장자 →
    실제 경로(realpath)로 한 번 더(링크·정션이 네트워크를 가리키면 거부) → 파일 있음·크기 → 추출 → 창."""
    args = args if isinstance(args, dict) else {}
    raw = str(args.get("path") or "").strip()
    if not local:
        return _fail("remote_client", "서버가 다른 PC에 있어 이 PC의 문서는 읽을 수 없어요. 이미지 파일은 볼 수 있어요.")  # loc-ignore
    bad_path = _fail("bad_path", "네트워크·장치 경로의 문서는 읽을 수 없어요. 이 PC에 있는 파일 경로로 알려 주세요.")  # loc-ignore
    if not raw or is_device_path(raw) or is_network_path(raw):
        return bad_path
    path = normalize_path(raw, home=home, desktop=desktop, known=known, env=env)
    if not path or is_device_path(path) or is_network_path(path):
        return bad_path
    if kind_of(path) != "document":
        return unsupported_type(path)
    try:
        real = os.path.realpath(path)
        if is_device_path(real) or is_network_path(real):
            return bad_path
        name = os.path.basename(path)
        if not os.path.isfile(real):
            return _fail("not_found", f"파일이 없어요: {name}")  # loc-ignore
        if os.path.getsize(real) > DOC_MAX_BYTES:
            return _fail("too_large", f"문서가 너무 커서 읽지 않았어요(최대 {DOC_MAX_BYTES // (1024 * 1024)}MB): {name}")  # loc-ignore
        start = args.get("start") or 0
        start = int(start) if isinstance(start, (int, float)) and not isinstance(start, bool) and start > 0 else 0
        if real.lower().endswith(".pdf"):
            text, pages, cut = extract_pdf_text(real, DOC_EXTRACT_MAX_CHARS)
            label = f"PDF {pages}쪽"  # loc-ignore
        else:
            text, truncated = extract_docx_text(real, DOC_EXTRACT_MAX_CHARS)
            cut, label = ("chars" if truncated else None), "DOCX"
        if not text.strip():
            return _fail("no_text", "문서에서 글자를 찾지 못했어요(스캔한 이미지 PDF일 수 있어요).")  # loc-ignore
        return _window(name, label, text, cut, start)
    except _Refused as r:
        return _fail(r.error, r.message)
    except Exception:
        return _fail("read_failed", "문서를 읽지 못했어요.")  # loc-ignore
