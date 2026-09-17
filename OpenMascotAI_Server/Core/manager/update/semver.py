# ──────────────────────────────────────────────────────────────────────────────
# Core/manager/update/semver.py
# 릴리스 태그·앱 버전 파싱과 비교(순수 함수, 의존성 없음). service.check가 latest 태그와 현재 버전을 비교할 때,
# startup_checks가 표시용 문자열(display)을 만들 때 부른다.
# EN: Minimal semantic-version parser/comparator shared by UpdateService.check (latest vs current) and
#     startup_checks (display). Must stay rule-compatible with the client's Intro/Model/SemVer.cs.
# ──────────────────────────────────────────────────────────────────────────────
"""릴리스 태그/앱 버전의 순수 비교 — "v1.2.6"·"1.2.6"·"1.2"(누락 자리 0). '-'/'+' 뒤는 무시.
클라이언트 `Intro/Model/SemVer.cs`와 같은 규칙이어야 한다(양쪽이 같은 태그를 해석한다)."""
import re
from dataclasses import dataclass
from functools import total_ordering
from typing import Optional

# 선택적 v 접두 + major(필수).minor.patch(선택) + '-'/'+' 이후는 무시 — 그룹 2·3이 None이면 0으로 채운다.
_RE = re.compile(r"^[vV]?([0-9]+)(?:\.([0-9]+))?(?:\.([0-9]+))?(?:[-+].*)?$")


@total_ordering
@dataclass(frozen=True, eq=False)
class SemVer:
    """불변 버전 값(major, minor, patch). 비교 연산자는 _key 튜플 순서를 따른다(total_ordering이 나머지를 채운다).

    eq=False로 dataclass 자동 __eq__를 끄고 아래에서 직접 정의한다 — 타입이 다른 값과의 비교를 False로 고정하기 위해서다.
    """
    major: int
    minor: int
    patch: int

    @classmethod
    def parse(cls, text) -> Optional["SemVer"]:
        """문자열을 SemVer로 — 형식이 맞지 않거나 str이 아니면 None(예외 없음). 앞뒤 공백은 무시."""
        if not isinstance(text, str):
            return None
        m = _RE.match(text.strip())
        if not m:
            return None
        return cls(int(m.group(1)), int(m.group(2) or 0), int(m.group(3) or 0))

    def _key(self):
        """비교·해시용 튜플 (major, minor, patch)."""
        return (self.major, self.minor, self.patch)

    def __lt__(self, other):
        """튜플 순서 비교. SemVer가 아니면 NotImplemented(파이썬이 TypeError로 바꾼다)."""
        if not isinstance(other, SemVer):
            return NotImplemented
        return self._key() < other._key()

    def __eq__(self, other):
        """같은 (major, minor, patch)면 True. SemVer가 아닌 값과는 항상 False."""
        return isinstance(other, SemVer) and self._key() == other._key()

    def __hash__(self):
        """__eq__를 직접 정의했으므로 해시도 같은 키로 — 집합·딕셔너리 키로 쓸 수 있게."""
        return hash(self._key())

    def __str__(self):
        """"1.2.6" 꼴(접두 v 없음). 표시용 "v1.2.6"은 display()."""
        return f"{self.major}.{self.minor}.{self.patch}"


def display(text) -> str:
    """표시용 — 파싱되면 항상 "v1.2.6" 꼴, 아니면 원문(없으면 "")."""
    v = SemVer.parse(text)
    return f"v{v}" if v else (text or "")
