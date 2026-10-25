#!/usr/bin/env python
# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/check_client_copy.py
# 캐릭터 앱 문구 정적 게이트(스펙 docs/superpowers/specs/2026-10-16-character-app-ui-design.md §10-1 다) — 빌드 없이 번역표·C# 원문·씬 글자로 본다.
#   ① 금지어 — terms.json 규칙(check_simple_view.py)을 화면 문구의 한국어 원문과 영어 번역에 건다.
#   ② 옛 화면 이름 — 기타 탭·사운드 탭·로그 창·매핑·가이드·접속 토큰·조용한 모드·즉시 적용·클라이언트 등(OLD_NAMES, 한국어).
#   ③ 해요체 — 화면 문구에 '…니다'로 끝나는 문장과 '…니까'로 끝나는 물음이 없어야 한다(캐릭터 앱 말투, 공통 설계 §5-4).
#   ④ 관리 패널 화면 이름 — 캐릭터 앱 Intro/Model/PanelScreens.cs의 이름(문맥 "관리 패널 화면")의 영어가 관리 패널 번역표(OpenMascotAI_Server/Ui/web/i18n/en.json)의
#      같은 이름과 같아야 한다(관리 패널 테스트가 캐릭터 앱 이름을 보는 것의 반대 방향 — 스펙 §10-1 다 ④·§13).
#   ⑤ 개발자 호칭 — 말풍선 대사가 모든 사용자를 개발자 이름으로 부르던 것(점검 R7)이 돌아오지 않게, 한국어 '멜리사'와 영어 낱말 'Melissa'를 막는다
#      (개발자 표기 '멜리사J'·'MelissaJSM'은 걸리지 않는다 — 뒤에 영문자가 붙는다).
# 화면 문구 = 캐릭터 앱 번역표 키(scripts/i18n/i18n_scan.py가 C# Loc.T/F·// loc-key·씬·프리팹에서 모은 한국어 원문)와 그 영어. 표에 없는 한국어 전용
# 글 둘도 본다: 도움말 요약본(GUI/Guide/GuideViewer.Sections.cs — 설명서 말투라 ③은 빼고)·자비스 도구 결과(JarvisHost/JarvisHost.Tools.cs의
# '도구 결과' 주석 줄 — 모델이 사용자에게 옮겨 말하는 글이라 ②만).
# 말풍선 대사(Live2D/ActionManager.cs)도 같은 검사를 받는다 — 공통 설계 §10이 '최종 배포 때'로 미뤄 검사에서 뺐다가 2026-10-25 배포 준비에서 대사를
# 바꾸며 넣었다. 예외(고급 전용·사용자 데이터 틀)는 client_copy_gate.json의 exceptions에 근거와 함께 적는다.
# 기준치 모드(1단계 C1): 지금 남은 위반을 client_copy_gate.json의 baseline에 적어 두고 그 밖의 새 위반과, 고쳐져 더는 없는 항목(기준치·예외에만 남은 것)을
# 실패로 센다 — 문구를 고친 단계는 --prune으로 기준치를 줄인다(새 위반을 기준치에 넣지 않는다). 마지막 단계(C9)에서 baseline은 비고 exceptions만 남는다.
#
#   python scripts/ui/check_client_copy.py             # 검사(새 위반·없어진 항목이 있으면 1)
#   python scripts/ui/check_client_copy.py --list      # 지금 위반 전부를 규칙별로
#   python scripts/ui/check_client_copy.py --prune     # 고쳐진 항목을 기준치·예외에서 지운다(새 위반이 있으면 지우지 않고 1)
#   python scripts/ui/check_client_copy.py --write-baseline   # 기준치를 지금 위반으로 다시 쓴다(C1에서 한 번 — 기준치가 비어 있지 않으면 --force가 있어야 한다)
# EN: Static copy gate for the character app — banned terms (ko+en), old screen names, the polite '-yo' style and the developer's
#     name used as a form of address, over the client translation table plus two Korean-only sources (balloon lines included).
#     Baseline mode: new findings and stale baseline entries fail; phases that fix strings run --prune.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import json
import re
import sys
from dataclasses import dataclass
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parent / "i18n"))
import check_simple_view as simple  # noqa: E402  같은 폴더 — 금지어 규칙(terms.json)
import i18n_scan  # noqa: E402  scripts/i18n — 번역표·C# 원문·씬 글자 추출

GATE_PATH = HERE / "client_copy_gate.json"
CLIENT = "OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/"
GUIDE_FILE = CLIENT + "GUI/Guide/GuideViewer.Sections.cs"         # 도움말 요약본(한국어 전용·설명서 말투)
JARVIS_TOOLS_FILE = CLIENT + "JarvisHost/JarvisHost.Tools.cs"     # 자비스 도구 결과(모델이 옮겨 말한다)
JARVIS_RESULT_MARK = "도구 결과"                                   # 도구 결과 줄의 주석 표시(// loc-ignore 도구 결과(LLM 전용))
PANEL_SCREENS_FILE = CLIENT + "Intro/Model/PanelScreens.cs"       # ④ 캐릭터 앱이 부르는 관리 패널 화면 이름
PANEL_SCREEN_CTX = "관리 패널 화면"                                 # 그 이름의 캐릭터 앱 번역 문맥
# Loc.T("이름", ctx: "관리 패널 화면") — 줄 끝 "// 관리 패널 문맥: …"이 있으면 관리 패널 번역표의 그 문맥 줄과 견준다(없으면 문맥 없는 줄)
_PANEL_SCREEN = re.compile(r'Loc\.T\("([^"]+)",\s*ctx:\s*"' + PANEL_SCREEN_CTX + r'"\)[^\n]*?(?://\s*관리 패널 문맥:\s*([^\n]+))?$', re.M)

# ② 옛 화면 이름(스펙 §10-1 다) — (규칙 id, 정규식). 화면 문구 어디에도 남으면 안 된다.
OLD_NAMES = (
    ("old-etc-tab", r"기타\s*탭"),
    ("old-sound-tab", r"사운드\s*탭"),
    ("old-voice-tab", r"음성\s*탭"),
    ("old-server-tab", r"서버\s*탭"),
    ("old-log-window", r"로그\s*창"),
    ("old-mapping", r"매핑"),
    ("old-guide", r"가이드"),
    ("old-about-me", r"About\s+[Mm]e(?![A-Za-z])"),
    ("old-server-admin", r"서버\s*관리\s*(?:창|화면|패널)"),
    ("old-monitoring-tab", r"모니터링\s*탭"),
    ("old-llm-tab", r"LLM\s*탭"),
    ("old-library-tab", r"라이브러리\s*탭"),
    ("old-access-token", r"접속\s*토큰"),
    ("old-quiet-mode", r"조용한\s*모드"),
    ("old-snooze", r"(?:30분|1시간)\s*조용히"),
    ("old-mascot-visible", r"마스코트\s*표시"),
    ("old-instant-apply", r"즉시\s*적용"),
    ("old-client", r"클라이언트"),
)
_OLD = tuple((rid, re.compile(p)) for rid, p in OLD_NAMES)
# ⑤ 개발자 호칭(점검 R7, 2026-10-25) — (규칙 id, 언어, 정규식). 정보 탭의 개발자 표기 '개발: 멜리사J (MelissaJSM)'는 걸리지 않는다.
DEV_NAMES = (
    ("dev-name-ko", "ko", r"멜리사(?![A-Za-z])"),
    ("dev-name-en", "en", r"\bMelissa\b"),
)
_DEV = tuple((rid, lang, re.compile(p)) for rid, lang, p in DEV_NAMES)
# ③ 합니다체 — '니다'로 끝나는 문장(끝·문장부호·닫는 따옴표·괄호·줄바꿈 앞)과 '니까'로 끝나는 물음(C1 검토 후속 I1 — "종료 하시겠습니까?"를 놓쳤다).
#    '니까'는 띄어쓰기·쉼표 앞을 보지 않는다 — "…있으니까 켜 주세요"처럼 이어지는 말(해요체 안의 까닭)은 물음이 아니다.
_HAMNIDA = re.compile(r"니다(?=$|[\s.!?…,\"'”’」』)\]])|니까(?=$|[\n.!?…\"'”’」』)\]])")
_HANGUL = re.compile(r"[가-힣]")


@dataclass(frozen=True)
class Text:
    """검사할 글 하나 — 한국어 원문(번역 키)·문맥·영어(없으면 "")·나온 파일들·어떤 글인지(table·guide·jarvis)."""
    ko: str
    ctx: str
    en: str
    sources: frozenset
    kind: str = "table"


@dataclass(frozen=True, order=True)
class Finding:
    """위반 하나 — 검사(banned·old-name·haeyo·dev-name)·언어·규칙·문맥·한국어 원문. id가 기준치·예외의 열쇠다."""
    check: str
    lang: str
    rule: str
    ctx: str
    ko: str

    @property
    def id(self) -> str:
        return f"{self.check}|{self.lang}|{self.rule}|{self.ctx}|{self.ko}"


def joined_literals(rel: str, src: str) -> list:
    """C# 원문의 글자열 리터럴 — '+'로만 이어진 이웃 리터럴은 하나로 잇는다(도움말 본문처럼 여러 줄로 나눈 글). (값, 첫 줄 번호, 그 줄들의 주석) 목록."""
    toks = i18n_scan._CsScanner(src).tokens()
    out = []
    for lit in toks.lits:
        if out and re.fullmatch(r"\s*\+\s*", src[out[-1][3]:lit.start]):
            value, line, comment, _ = out[-1]
            out[-1] = (value + lit.value, line, comment + toks.comments.get(lit.line, ""), lit.end)
        else:
            out.append((lit.value, lit.line, toks.comments.get(lit.line, ""), lit.end))
    return [(v, line, comment) for v, line, comment, _ in out]


def collect_texts(root: Path = Path(i18n_scan.ROOT)) -> list:
    """화면 문구 — 번역표 키(나온 파일들과 영어 함께) + 도움말 요약본 + 자비스 도구 결과(표에 없는 한국어만)."""
    rs = i18n_scan.scan_repo()
    table = i18n_scan.load_table(i18n_scan.TABLE_PATHS["client"])
    sources: dict = {}
    for path, by_table in rs.files.items():
        for key in by_table.get("client", ()):
            sources.setdefault(key, set()).add(path)
    texts = [Text(k.ko, k.ctx, table.get(k, ""), frozenset(paths)) for k, paths in sources.items()]
    known = {k.ko for k in sources}
    for rel, kind in ((GUIDE_FILE, "guide"), (JARVIS_TOOLS_FILE, "jarvis")):
        path = root / rel
        if not path.is_file():
            continue
        for value, _line, comment in joined_literals(rel, path.read_text(encoding="utf-8")):
            if not _HANGUL.search(value) or value in known:
                continue
            if kind == "jarvis" and JARVIS_RESULT_MARK not in comment:
                continue
            texts.append(Text(value, "", "", frozenset({rel}), kind))
    return texts


def dev_name_rules(ko: str, en: str) -> list:
    """⑤ — 한국어 원문·영어에 든 개발자 호칭 규칙 (id, 언어) 목록(정의 순서)."""
    return [(rid, lang) for rid, lang, rx in _DEV if rx.search((ko if lang == "ko" else en) or "")]


def old_name_rules(text: str) -> list:
    """글에 든 옛 화면 이름 규칙 id(정의 순서, 겹치지 않게 한 번씩)."""
    return [rid for rid, rx in _OLD if rx.search(text or "")]


def is_hamnida(text: str) -> bool:
    """'…니다'로 끝나는 문장이나 '…니까'로 끝나는 물음이 있는가(③)."""
    return bool(_HAMNIDA.search(text or ""))


def check_texts(texts, terms) -> list:
    """글 묶음의 위반(정렬) — 도움말은 ③을 빼고, 자비스 도구 결과는 ②만 본다. ⑤ 개발자 호칭은 모든 글에서 본다."""
    found = set()
    for t in texts:
        for rid, lang in dev_name_rules(t.ko, t.en):
            found.add(Finding("dev-name", lang, rid, t.ctx, t.ko))
        if t.kind != "jarvis":
            for v in simple.find_violations(t.ko, "ko", terms):
                found.add(Finding("banned", "ko", v.rule_id, t.ctx, t.ko))
            if t.en:
                for v in simple.find_violations(t.en, "en", terms):
                    found.add(Finding("banned", "en", v.rule_id, t.ctx, t.ko))
        for rid in old_name_rules(t.ko):
            found.add(Finding("old-name", "ko", rid, t.ctx, t.ko))
        if t.kind == "table" and is_hamnida(t.ko):
            found.add(Finding("haeyo", "ko", "hamnida", t.ctx, t.ko))
    return sorted(found)


def panel_screen_names(src: str) -> list:
    """PanelScreens.cs 원문 → [(이름, 관리 패널 문맥)] — 줄 끝 주석 "// 관리 패널 문맥: …"이 없으면 문맥 ""."""
    return [(m.group(1), (m.group(2) or "").strip()) for m in _PANEL_SCREEN.finditer(src)]


def panel_screen_findings(client_table: dict, panel_table: dict, names) -> list:
    """④ — 관리 패널 표에 그 이름이 없거나(missing-in-panel), 캐릭터 앱 영어가 관리 패널 영어와 다르면(differs-from-panel) 위반(정렬)."""
    found = set()
    for ko, panel_ctx in names:
        theirs = panel_table.get(i18n_scan.Key(ko, panel_ctx))
        if theirs is None:
            found.add(Finding("panel-name", "en", "missing-in-panel", PANEL_SCREEN_CTX, ko))
        elif client_table.get(i18n_scan.Key(ko, PANEL_SCREEN_CTX), "") != theirs:
            found.add(Finding("panel-name", "en", "differs-from-panel", PANEL_SCREEN_CTX, ko))
    return sorted(found)


def check_panel_screens(root: Path = Path(i18n_scan.ROOT)) -> list:
    """저장소의 ④ 위반 — PanelScreens.cs가 없으면 빈 목록."""
    path = root / PANEL_SCREENS_FILE
    if not path.is_file():
        return []
    return panel_screen_findings(i18n_scan.load_table(i18n_scan.TABLE_PATHS["client"]), i18n_scan.load_table(i18n_scan.TABLE_PATHS["web"]),
                                 panel_screen_names(path.read_text(encoding="utf-8")))


def load_gate(path: Path = GATE_PATH) -> dict:
    """기준치·예외 파일 — {"baseline": [id…], "exceptions": [{"id", "reason"}…]}. 없으면 빈 것."""
    if not path.is_file():
        return {"baseline": [], "exceptions": []}
    data = json.loads(path.read_text(encoding="utf-8"))
    data.setdefault("baseline", [])
    data.setdefault("exceptions", [])
    return data


def save_gate(data: dict, path: Path = GATE_PATH) -> None:
    """정렬해 쓴다(한 줄에 하나 — 단계마다 줄어드는 것이 diff로 보이게)."""
    out = {
        "_doc": "캐릭터 앱 문구 정적 게이트(scripts/ui/check_client_copy.py, 스펙 2026-10-16 character-app-ui §10-1 다)의 기준치와 예외. "
                "baseline = 아직 고치지 않은 위반(단계마다 --prune으로 줄인다, 늘리지 않는다), exceptions = 남겨 두는 위반과 근거"
                "(고급 전용·사용자 데이터 틀). id = 검사|언어|규칙|문맥|한국어 원문.",
        "exceptions": sorted(data.get("exceptions", []), key=lambda e: e["id"]),
        "baseline": sorted(set(data.get("baseline", []))),
    }
    path.write_text(json.dumps(out, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")


def baseline_writable(gate: dict, force: bool) -> bool:
    """--write-baseline을 받아들이는가 — 기준치가 비어 있거나 --force일 때만(C1 검토 후속 M1: 기준치를 새로 쓰면 그사이 생긴 새 위반까지 묻힌다)."""
    return force or not gate.get("baseline")


def compare(findings, gate: dict) -> tuple:
    """(새 위반 id, 고쳐져 없어진 기준치 id, 없어진 예외 id) — 셋 다 비어야 통과."""
    now = {f.id for f in findings}
    base = set(gate.get("baseline", []))
    exc = {e["id"] for e in gate.get("exceptions", [])}
    return sorted(now - base - exc), sorted(base - now), sorted(exc - now)


def _utf8_stdout() -> None:
    try:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    except (AttributeError, ValueError, OSError):
        pass


def main(argv=None) -> int:
    """명령줄 — 통과 0, 새 위반·없어진 항목 1, 용어 파일 오류 2."""
    _utf8_stdout()
    parser = argparse.ArgumentParser(description="캐릭터 앱 문구 정적 게이트 — 스펙 2026-10-16 character-app-ui §10-1 다")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--list", action="store_true", help="지금 위반 전부를 규칙별로 보인다")
    mode.add_argument("--prune", action="store_true", help="고쳐진 항목을 기준치·예외에서 지운다(새 위반이 있으면 지우지 않는다)")
    mode.add_argument("--write-baseline", action="store_true", help="기준치를 지금 위반으로 다시 쓴다(C1에서 한 번 — 기준치가 있으면 --force와 함께)")
    parser.add_argument("--force", action="store_true", help="--write-baseline이 비어 있지 않은 기준치를 덮어쓰게 한다")
    args = parser.parse_args(argv)
    try:
        terms = simple.load_terms()
    except (ValueError, OSError) as e:
        print(e)
        return 2
    findings = sorted(set(check_texts(collect_texts(), terms)) | set(check_panel_screens()))
    gate = load_gate()
    if args.list:
        counts: dict = {}
        for f in findings:
            counts[(f.check, f.lang, f.rule)] = counts.get((f.check, f.lang, f.rule), 0) + 1
        for (check, lang, rule), n in sorted(counts.items()):
            print(f"{check} [{lang}] {rule}: {n}")
        print(f"위반 {len(findings)}건")
        return 0
    if args.write_baseline:
        if not baseline_writable(gate, args.force):
            print(f"기준치가 이미 {len(gate['baseline'])}건 있다 — 고친 단계는 --prune으로 줄인다(다시 쓰면 그사이 생긴 새 위반까지 묻힌다). "
                  "정말 다시 쓰려면 --force를 붙인다")
            return 1
        exc = {e["id"] for e in gate.get("exceptions", [])}
        gate["baseline"] = [f.id for f in findings if f.id not in exc]
        save_gate(gate)
        print(f"기준치 {len(gate['baseline'])}건 → {GATE_PATH.name}")
        return 0
    new, gone_base, gone_exc = compare(findings, gate)
    if args.prune:
        if new:
            print("새 위반이 있어 기준치를 줄이지 않는다 — 문구를 고치거나 예외(근거와 함께)로:")
            for i in new:
                print("  + " + i)
            return 1
        gate["baseline"] = [i for i in gate["baseline"] if i not in set(gone_base)]
        gate["exceptions"] = [e for e in gate["exceptions"] if e["id"] not in set(gone_exc)]
        save_gate(gate)
        print(f"기준치 −{len(gone_base)} · 예외 −{len(gone_exc)} → 기준치 {len(gate['baseline'])}건")
        return 0
    for i in new:
        print("새 위반: " + i)
    for i in gone_base:
        print("고쳐짐(기준치에서 지운다 — --prune): " + i)
    for i in gone_exc:
        print("없어진 예외(지운다 — --prune): " + i)
    print(f"위반 {len(findings)}건 · 기준치 {len(gate['baseline'])}건 · 예외 {len(gate['exceptions'])}건 · "
          f"새 위반 {len(new)} · 고쳐짐 {len(gone_base) + len(gone_exc)}")
    return 1 if (new or gone_base or gone_exc) else 0


if __name__ == "__main__":
    sys.exit(main())
