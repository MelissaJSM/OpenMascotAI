# 문서 검사기 테스트 — 파일 시스템을 쓰지 않는 순수 함수만 다룬다.
import check_manual as c


def test_summary_links_are_extracted():
    text = "# 목차\n\n* [홈](README.md)\n* [서버 설치](getting-started/install-server.md)\n"
    assert c.summary_links(text) == ["README.md", "getting-started/install-server.md"]


def test_summary_links_ignore_external_urls():
    text = "* [깃허브](https://github.com/MelissaJSM/OpenMascotAI)\n* [홈](README.md)\n"
    assert c.summary_links(text) == ["README.md"]


def test_image_refs_are_extracted():
    text = "본문\n\n![LLM 탭](../images/server/llm.png)\n\n![](../images/server/logs.png)\n"
    assert c.image_refs(text) == ["../images/server/llm.png", "../images/server/logs.png"]


def test_find_emoji_reports_offenders():
    assert c.find_emoji("시스템 요구 사양") == []
    assert c.find_emoji("🖥️ 시스템") == ["🖥"]
    assert c.find_emoji("체크 ✅ 완료") == ["✅"]


def test_wide_tables_are_reported_by_line():
    text = (
        "| 항목 | 값 |\n|---|---|\n| 가 | 나 |\n\n"
        "| 가 | 나 | 다 | 라 |\n|---|---|---|---|\n| 1 | 2 | 3 | 4 |\n"
    )
    assert c.wide_table_lines(text, max_columns=3) == [5]


def test_narrow_tables_pass():
    text = "| 항목 | 값 | 비고 |\n|---|---|---|\n| 가 | 나 | 다 |\n"
    assert c.wide_table_lines(text, max_columns=3) == []


def test_page_links_are_extracted():
    text = "자세한 것은 [VRAM 맞추기](../tuning/vram.md)를 보세요.\n"
    assert c.page_links(text) == ["../tuning/vram.md"]


def test_page_links_ignore_images_and_external():
    text = (
        "![그림](../images/server/llm.png)\n"
        "[깃허브](https://github.com/MelissaJSM/OpenMascotAI)\n"
        "[문제 해결](../troubleshooting.md)\n"
    )
    assert c.page_links(text) == ["../troubleshooting.md"]


def test_page_links_drop_anchor():
    text = "[표정 매핑](guide.md#표정과-모션-매핑)\n"
    assert c.page_links(text) == ["guide.md"]


def test_content_row_with_hyphen_is_not_a_separator():
    # "| 가-나 | 다 | 라 | 마 |"를 구분행으로 오인하면 없는 문제를 만든다.
    text = "| 항목 | 값 |\n|---|---|\n| 가-나 | 다 |\n"
    assert c.wide_table_lines(text, max_columns=1) == [1]


def test_gitbook_redirects_are_parsed_without_yaml_library():
    text = ("root: ./\n\nstructure:\n  readme: README.md\n  summary: SUMMARY.md\n\n"
            "# 주석\nredirects:\n  faq: faq.md\n  old/page: new/page.md\n")
    assert c.gitbook_redirects(text) == {"faq": "faq.md", "old/page": "new/page.md"}
    assert c.gitbook_redirects("root: ./\n\nstructure:\n  readme: README.md\n") == {}


def test_root_pages_need_a_redirect_entry():
    """깃북은 루트 페이지의 짧은 주소(/faq)를 만들어 주지 않는다 — 폴더 안 페이지와 README는 검사 대상이 아니다."""
    summary = ("* [홈](README.md)\n* [서버 설치](getting-started/install-server.md)\n"
               "* [FAQ](faq.md)\n* [방화벽 열기](firewall.md)\n")
    assert c.root_pages_without_redirect(summary, "redirects:\n  faq: faq.md\n") == ["firewall.md"]
    assert c.root_pages_without_redirect(summary, "redirects:\n  faq: faq.md\n  firewall: firewall.md\n") == []
    # 값이 다른 파일을 가리키면 없는 것과 같다
    assert c.root_pages_without_redirect(summary, "redirects:\n  faq: other.md\n  firewall: firewall.md\n") == ["faq.md"]
