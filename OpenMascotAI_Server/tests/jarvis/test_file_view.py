# ──────────────────────────────────────────────────────────────────────────────
# tests/jarvis/test_file_view.py
# 자비스 파일 보기(view_file, 보고서 F21)의 서버 몫 Core/jarvis/file_view — 종류 판정, 경로 정규화(클라 JarvisPaths와 같은
# 규칙), 네트워크·장치 경로의 파일 시스템 접근 전 거부, PDF(가짜 pypdf)·DOCX(테스트가 만든 zip) 텍스트 추출, 잘림 표시.
# EN: Tests for the server side of view_file — kind detection, path normalization mirroring the client, UNC/device
#     refusal before any filesystem access, PDF (fake pypdf) / DOCX (zip built here) extraction and the truncation marker.
# ──────────────────────────────────────────────────────────────────────────────
import os
import zipfile
from types import SimpleNamespace

import pytest

import Core.jarvis as jt
from Core.jarvis import file_view

_W = 'xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"'


def _docx(path, body_xml: str):
    """word/document.xml 하나만 든 최소 docx(zip) — 추출기는 이 파일만 읽는다."""
    xml = f'<?xml version="1.0" encoding="UTF-8"?><w:document {_W}><w:body>{body_xml}</w:body></w:document>'
    with zipfile.ZipFile(path, "w") as z:
        z.writestr("word/document.xml", xml.encode("utf-8"))
    return str(path)


def _para(*runs):
    return "<w:p>" + "".join(f"<w:r>{r}</w:r>" for r in runs) + "</w:p>"


class _FakePage:
    def __init__(self, text, boom=False):
        self._text, self._boom = text, boom

    def extract_text(self):
        if self._boom:
            raise ValueError("bad page")
        return self._text


def _fake_pypdf(pages, encrypted=False, decrypt_ok=False, opened=None):
    """pypdf 대역 — PdfReader(path)가 주어진 쪽들을 돌려준다. opened 목록에 연 경로를 남긴다."""
    class Reader:
        def __init__(self, path):
            if opened is not None:
                opened.append(path)
            self.pages = pages
            self.is_encrypted = encrypted

        def decrypt(self, password):
            return 1 if decrypt_ok else 0

    return SimpleNamespace(PdfReader=Reader)


@pytest.fixture
def local_pdf(tmp_path):
    p = tmp_path / "보고서.pdf"
    p.write_bytes(b"%PDF-1.4 fake")
    return str(p)


# ── 종류 판정 ───────────────────────────────────────────────────────

@pytest.mark.parametrize("path,kind", [
    ("a.pdf", "document"), ("C:\\x\\B.DOCX", "document"), ('"a b.pdf"', "document"),
    ("a.jpg", "image"), ("a.JPEG", "image"), ("a.png", "image"), ("a.webp", None),
    ("a.txt", None), ("a.hwp", None), ("a.doc", None), ("a.gif", None), ("", None), (None, None),
])
def test_kind_of_follows_extension(path, kind):
    assert file_view.kind_of(path) == kind


def test_image_extensions_are_png_and_jpg_within_the_upload_allowlist():
    """이미지는 기존 업로드 경로(/upload/image)로 올라간다. 모델에 붙일 수 있는 형식은 JPEG·PNG뿐이라(payload.image_mime)
    view_file은 WebP를 받지 않는다(조정자 결정 G22) — 업로드 엔드포인트는 지금처럼 WebP도 받는다."""
    from Core.server import upload_limits
    assert file_view.IMAGE_EXTENSIONS == (".jpg", ".jpeg", ".png")
    assert set(file_view.IMAGE_EXTENSIONS) <= set(upload_limits.IMAGE_EXTENSIONS)
    assert ".webp" in upload_limits.IMAGE_EXTENSIONS


# ── 경로 정규화(클라 JarvisPaths.Normalize와 같은 규칙) ─────────────────

_HOME, _DESK = "C:\\Users\\me", "C:\\Users\\me\\Desktop"


def _norm(raw):
    known = {"Documents": "D:\\Docs", "Desktop": _DESK}.get
    env = {"APPDATA": "C:\\Users\\me\\AppData\\Roaming"}.get
    return file_view.normalize_path(raw, home=_HOME, desktop=_DESK, known=known, env=env)


@pytest.mark.skipif(os.name != "nt", reason="윈도우 경로 규칙(클라이언트와 같은 PC일 때만 쓰인다)")
@pytest.mark.parametrize("raw,expected", [
    ("보고서.pdf", "C:\\Users\\me\\Desktop\\보고서.pdf"),
    ('"C:\\a b\\c.pdf"', "C:\\a b\\c.pdf"),
    ("~/x/y.docx", "C:\\Users\\me\\x\\y.docx"),
    ("~", "C:\\Users\\me"),
    ("문서\\a.docx", "D:\\Docs\\a.docx"),
    ("documents/a.docx", "D:\\Docs\\a.docx"),
    ("바탕화면\\a.pdf", "C:\\Users\\me\\Desktop\\a.pdf"),
    ("다운로드\\a.pdf", "C:\\Users\\me\\Downloads\\a.pdf"),
    ("%APPDATA%\\a.pdf", "C:\\Users\\me\\AppData\\Roaming\\a.pdf"),
    ("%NOPE%\\a.pdf", "C:\\Users\\me\\Desktop\\%NOPE%\\a.pdf"),
    ("바탕화면\\..\\b.pdf", "C:\\Users\\me\\b.pdf"),
])
def test_normalize_path_mirrors_the_client_rules(raw, expected):
    assert _norm(raw) == expected


@pytest.mark.parametrize("raw", ["", "   ", None])
def test_normalize_path_empty_is_none(raw):
    assert _norm(raw) is None


# ── 거부: 원격 접속·네트워크·장치 경로(파일 시스템을 건드리기 전에) ─────────────

@pytest.mark.parametrize("raw", ["\\\\server\\share\\a.pdf", "//server/share/a.pdf", "\\/server/share/a.pdf",
                                 "\\\\?\\C:\\a.pdf", "\\\\.\\PhysicalDrive0\\a.pdf", "\\??\\C:\\a.pdf"])
def test_network_and_device_paths_are_refused_before_touching_the_filesystem(raw, monkeypatch):
    def no_fs(*a, **k):
        raise AssertionError("파일 시스템을 건드렸다")

    for name in ("realpath", "isfile", "exists", "getsize"):
        monkeypatch.setattr(file_view.os.path, name, no_fs)
    out = file_view.read_document({"path": raw}, local=True)
    assert out["ok"] is False and out["error"] == "bad_path"


def test_env_expansion_into_a_network_path_is_refused(monkeypatch):
    monkeypatch.setattr(file_view.os.path, "realpath", lambda *a: (_ for _ in ()).throw(AssertionError("fs")))
    out = file_view.read_document({"path": "%SHARE%\\a.pdf"}, local=True,
                                  env={"SHARE": "\\\\server\\share"}.get)
    assert out["ok"] is False and out["error"] == "bad_path"


def test_documents_are_read_only_for_a_client_on_the_same_pc(local_pdf, monkeypatch):
    monkeypatch.setattr(file_view, "_pypdf", _fake_pypdf([_FakePage("본문")]))
    out = file_view.read_document({"path": local_pdf}, local=False)
    assert out["ok"] is False and out["error"] == "remote_client"
    assert "다른 PC" in out["output"]


def test_missing_file_is_reported(tmp_path):
    out = file_view.read_document({"path": str(tmp_path / "없음.pdf")}, local=True)
    assert out["ok"] is False and out["error"] == "not_found"


def test_oversized_file_is_refused(local_pdf, monkeypatch):
    monkeypatch.setattr(file_view, "DOC_MAX_BYTES", 4)
    out = file_view.read_document({"path": local_pdf}, local=True)
    assert out["ok"] is False and out["error"] == "too_large"


# ── PDF(가짜 pypdf) ─────────────────────────────────────────────────

def test_pdf_text_is_returned_with_a_header(local_pdf, monkeypatch):
    opened = []
    monkeypatch.setattr(file_view, "_pypdf", _fake_pypdf([_FakePage("첫 쪽"), _FakePage("둘째 쪽")], opened=opened))
    out = file_view.read_document({"path": local_pdf}, local=True)
    assert out["ok"] is True
    assert out["output"].startswith("[문서] 보고서.pdf")
    assert "PDF 2쪽" in out["output"]
    assert "첫 쪽\n\n둘째 쪽" in out["output"]
    assert opened == [os.path.realpath(local_pdf)]


def test_pdf_without_pypdf_says_document_viewing_is_unavailable(local_pdf, monkeypatch):
    monkeypatch.setattr(file_view, "_pypdf", None)
    out = file_view.read_document({"path": local_pdf}, local=True)
    assert out["ok"] is False and out["error"] == "pdf_unavailable"
    assert "문서 보기 사용 불가" in out["output"]


def test_encrypted_pdf_is_refused(local_pdf, monkeypatch):
    monkeypatch.setattr(file_view, "_pypdf", _fake_pypdf([_FakePage("비밀")], encrypted=True))
    out = file_view.read_document({"path": local_pdf}, local=True)
    assert out["ok"] is False and out["error"] == "encrypted"


def test_pdf_with_an_empty_password_is_read(local_pdf, monkeypatch):
    monkeypatch.setattr(file_view, "_pypdf", _fake_pypdf([_FakePage("열림")], encrypted=True, decrypt_ok=True))
    assert file_view.read_document({"path": local_pdf}, local=True)["ok"] is True


def test_scanned_pdf_without_text_is_reported(local_pdf, monkeypatch):
    monkeypatch.setattr(file_view, "_pypdf", _fake_pypdf([_FakePage(""), _FakePage("  "), _FakePage("x", boom=True)]))
    out = file_view.read_document({"path": local_pdf}, local=True)
    assert out["ok"] is False and out["error"] == "no_text"


def test_pdf_extraction_stops_at_the_cap(local_pdf, monkeypatch):
    seen = []

    class Counting(_FakePage):
        def extract_text(self):
            seen.append(1)
            return super().extract_text()

    monkeypatch.setattr(file_view, "DOC_EXTRACT_MAX_CHARS", 50)
    monkeypatch.setattr(file_view, "_pypdf", _fake_pypdf([Counting("가" * 40) for _ in range(10)]))
    out = file_view.read_document({"path": local_pdf}, local=True)
    assert out["ok"] is True and len(seen) <= 3, "상한에 닿으면 나머지 쪽은 읽지 않는다"
    assert "50자까지만" in out["output"]


def test_corrupt_pdf_is_reported_not_raised(local_pdf, monkeypatch):
    def bad_reader(path):
        raise ValueError("EOF marker not found")

    monkeypatch.setattr(file_view, "_pypdf", SimpleNamespace(PdfReader=bad_reader))
    out = file_view.read_document({"path": local_pdf}, local=True)
    assert out["ok"] is False and out["error"] == "read_failed"


# ── DOCX(표준 zipfile + XML) ────────────────────────────────────────

def test_docx_paragraphs_tabs_and_breaks_become_text(tmp_path):
    path = _docx(tmp_path / "회의록.docx",
                 _para("<w:t>첫 줄</w:t>", "<w:tab/>", "<w:t>탭 뒤</w:t>") +
                 _para("<w:t>둘째</w:t>", "<w:br/>", '<w:t xml:space="preserve"> 줄바꿈 뒤</w:t>'))
    out = file_view.read_document({"path": path}, local=True)
    assert out["ok"] is True
    assert out["output"].startswith("[문서] 회의록.docx")
    assert "첫 줄\t탭 뒤\n둘째\n 줄바꿈 뒤" in out["output"]


def test_docx_with_a_doctype_is_refused(tmp_path):
    path = tmp_path / "bomb.docx"
    with zipfile.ZipFile(path, "w") as z:
        z.writestr("word/document.xml", '<?xml version="1.0"?><!DOCTYPE x [<!ENTITY a "aaaa">]><x>&a;</x>')
    out = file_view.read_document({"path": str(path)}, local=True)
    assert out["ok"] is False and out["error"] == "read_failed"


def _utf16_docx(path, inner_xml: str):
    """UTF-16(BOM)으로 쓴 document.xml — 바이트 그대로 찾으면 <!DOCTYPE이 안 보이는 꼴."""
    xml = f'<?xml version="1.0" encoding="UTF-16"?>{inner_xml}'
    with zipfile.ZipFile(path, "w") as z:
        z.writestr("word/document.xml", xml.encode("utf-16"))
    return str(path)


def test_utf16_docx_with_a_doctype_is_refused(tmp_path):
    """DTD 검사는 BOM으로 인코딩을 가려 디코딩한 글에서 한다 — UTF-16이 바이트 검사를 지나가지 않게(S9 검토)."""
    path = _utf16_docx(tmp_path / "bomb16.docx",
                       f'<!DOCTYPE w:document [<!ENTITY a "가가가가">]><w:document {_W}><w:body>'
                       '<w:p><w:r><w:t>&a;&a;</w:t></w:r></w:p></w:body></w:document>')
    out = file_view.read_document({"path": path}, local=True)
    assert out["ok"] is False and out["error"] == "read_failed"


def test_utf16_docx_without_a_dtd_is_read(tmp_path):
    path = _utf16_docx(tmp_path / "plain16.docx",
                       f'<w:document {_W}><w:body><w:p><w:r><w:t>유티에프 열여섯</w:t></w:r></w:p></w:body></w:document>')
    out = file_view.read_document({"path": path}, local=True)
    assert out["ok"] is True and "유티에프 열여섯" in out["output"]


def test_pdf_page_cap_is_reported_as_pages(local_pdf, monkeypatch):
    """쪽 상한(DOC_MAX_PAGES)에 닿아 멈췄으면 글자 상한이 아니라 '앞 N쪽까지만'으로 알린다."""
    monkeypatch.setattr(file_view, "DOC_MAX_PAGES", 2)
    monkeypatch.setattr(file_view, "_pypdf", _fake_pypdf([_FakePage(f"{i}쪽 글") for i in range(5)]))
    out = file_view.read_document({"path": local_pdf}, local=True)
    assert out["ok"] is True and "앞 2쪽까지만" in out["output"] and "자까지만" not in out["output"]
    assert "0쪽 글" in out["output"] and "2쪽 글" not in out["output"]


@pytest.mark.parametrize("content", [b"not a zip", None])
def test_broken_docx_is_reported(tmp_path, content):
    path = tmp_path / "x.docx"
    if content is None:
        with zipfile.ZipFile(path, "w") as z:
            z.writestr("other.xml", "<a/>")
    else:
        path.write_bytes(content)
    out = file_view.read_document({"path": str(path)}, local=True)
    assert out["ok"] is False and out["error"] == "read_failed"


def test_docx_xml_over_the_size_cap_is_not_inflated(tmp_path, monkeypatch):
    monkeypatch.setattr(file_view, "DOCX_XML_MAX_BYTES", 100)
    path = _docx(tmp_path / "big.docx", _para("<w:t>" + "가" * 500 + "</w:t>"))
    out = file_view.read_document({"path": path}, local=True)
    assert out["ok"] is False and out["error"] == "too_large"


# ── 잘림 표시·이어 읽기 ─────────────────────────────────────────────

def test_long_document_is_windowed_with_a_continue_marker(tmp_path):
    text = "".join(f"{i % 10}" for i in range(5000))
    path = _docx(tmp_path / "긴글.docx", _para(f"<w:t>{text}</w:t>"))
    first = file_view.read_document({"path": path}, local=True)["output"]
    assert len(first) <= jt.MAX_OUTPUT_CHARS, "도구 결과 상한 안에서 잘림 표시가 살아남아야 한다"
    assert f"start={file_view.DOC_WINDOW_CHARS}" in first
    assert "전체 5,000자" in first
    second = file_view.read_document({"path": path, "start": file_view.DOC_WINDOW_CHARS}, local=True)["output"]
    assert text[file_view.DOC_WINDOW_CHARS:file_view.DOC_WINDOW_CHARS + 20] in second
    last = file_view.read_document({"path": path, "start": 4900}, local=True)["output"]
    assert "start=" not in last and text[-20:] in last


def test_start_past_the_end_is_reported(tmp_path):
    path = _docx(tmp_path / "짧은글.docx", _para("<w:t>짧다</w:t>"))
    out = file_view.read_document({"path": path, "start": 10}, local=True)
    assert out["ok"] is False and out["error"] == "past_end"


def test_header_with_a_very_long_file_name_stays_within_the_tool_output_cap(tmp_path, monkeypatch):
    name = "가" * 100 + ".docx"
    path = _docx(tmp_path / name, _para("<w:t>" + "나" * 3000 + "</w:t>"))
    out = file_view.read_document({"path": path}, local=True)["output"]
    assert len(out) <= jt.MAX_OUTPUT_CHARS
    assert out.rstrip().endswith(f"start={file_view.DOC_WINDOW_CHARS})")


def _tiny_pdf(path, lines):
    """글자가 든 최소 PDF(Helvetica, 쪽마다 한 줄) — 실제 pypdf로 읽어 보는 용도. xref 위치를 계산해 넣는다."""
    objs = ["<< /Type /Catalog /Pages 2 0 R >>", None,
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"]
    kids = []
    for text in lines:
        stream = f"BT /F1 18 Tf 72 720 Td ({text}) Tj ET".encode("latin-1")
        objs.append(f"<< /Length {len(stream)} >>\nstream\n{stream.decode('latin-1')}\nendstream")
        content_id = len(objs)
        objs.append(f"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents {content_id} 0 R "
                    "/Resources << /Font << /F1 3 0 R >> >> >>")
        kids.append(f"{len(objs)} 0 R")
    objs[1] = f"<< /Type /Pages /Kids [{' '.join(kids)}] /Count {len(kids)} >>"
    out, offsets = bytearray(b"%PDF-1.4\n"), []
    for i, body in enumerate(objs, 1):
        offsets.append(len(out))
        out += f"{i} 0 obj\n{body}\nendobj\n".encode("latin-1")
    xref = len(out)
    out += f"xref\n0 {len(objs) + 1}\n0000000000 65535 f \n".encode("latin-1")
    out += "".join(f"{o:010d} 00000 n \n" for o in offsets).encode("latin-1")
    out += f"trailer\n<< /Size {len(objs) + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n".encode("latin-1")
    path.write_bytes(bytes(out))
    return str(path)


def test_real_pypdf_reads_a_small_pdf(tmp_path, monkeypatch):
    """실제 pypdf(설치돼 있으면)로 PdfReader·pages·extract_text 사용법이 맞는지 본다."""
    pytest.importorskip("pypdf")
    monkeypatch.setattr(file_view, "_pypdf", file_view._NOT_LOADED)
    path = _tiny_pdf(tmp_path / "hello.pdf", ["Hello first page", "Second page here"])
    out = file_view.read_document({"path": path}, local=True)
    assert out["ok"] is True, out
    assert "PDF 2" in out["output"] and "Hello first page" in out["output"] and "Second page here" in out["output"]


def test_pypdf_is_pinned_in_requirements_and_imported_lazily():
    """pypdf는 선택 의존성이지만 새 설치에 함께 깔리게 고정한다 — 모듈을 불러올 때가 아니라 처음 PDF를 읽을 때 불러온다
    (기동 시간에 넣지 않는다, 없으면 PDF만 사용 불가)."""
    import pathlib
    import re
    root = pathlib.Path(__file__).resolve().parents[2]
    req = (root / "requirements.txt").read_text(encoding="utf-8")
    assert re.search(r"^pypdf==", req, re.MULTILINE)
    src = (root / "Core" / "jarvis" / "file_view.py").read_text(encoding="utf-8")
    assert not re.search(r"^(import pypdf|from pypdf)", src, re.MULTILINE), "모듈 머리에서 불러오지 않는다"


# ── 지원하지 않는 형식·구 클라 ─────────────────────────────────────

def test_unsupported_type_message_points_to_the_supported_kinds():
    out = file_view.unsupported_type("메모.txt")
    assert out["ok"] is False and out["error"] == "unsupported_type"
    assert "png·jpg" in out["output"] and "webp" not in out["output"]
    assert "PDF" in out["output"] and "read_text_file" in out["output"]


def test_old_client_error_is_turned_into_a_plain_message():
    assert file_view.attach_unsupported({"ok": False, "error": "not_implemented"}) == {
        "ok": False, "error": "attach_unsupported", "output": file_view.ATTACH_UNSUPPORTED_MESSAGE}
    assert file_view.ATTACH_UNSUPPORTED_MESSAGE == "이 버전의 클라이언트는 파일 첨부를 지원하지 않아요"
    assert file_view.attach_unsupported({"ok": False, "error": "denied_by_user"}) is None
    assert file_view.attach_unsupported({"ok": True, "output": "img.jpg"}) is None
