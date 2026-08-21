"""릴리스 태그/앱 버전의 순수 비교 — "v1.2.6"·"1.2.6"·"1.2"(누락 자리 0). '-'/'+' 뒤는 무시.
클라이언트 `Intro/Model/SemVer.cs`와 같은 규칙이어야 한다(양쪽이 같은 태그를 해석한다)."""
import re
from dataclasses import dataclass
from functools import total_ordering
from typing import Optional

_RE = re.compile(r"^[vV]?([0-9]+)(?:\.([0-9]+))?(?:\.([0-9]+))?(?:[-+].*)?$")


@total_ordering
@dataclass(frozen=True, eq=False)
class SemVer:
    major: int
    minor: int
    patch: int

    @classmethod
    def parse(cls, text) -> Optional["SemVer"]:
        if not isinstance(text, str):
            return None
        m = _RE.match(text.strip())
        if not m:
            return None
        return cls(int(m.group(1)), int(m.group(2) or 0), int(m.group(3) or 0))

    def _key(self):
        return (self.major, self.minor, self.patch)

    def __lt__(self, other):
        if not isinstance(other, SemVer):
            return NotImplemented
        return self._key() < other._key()

    def __eq__(self, other):
        return isinstance(other, SemVer) and self._key() == other._key()

    def __hash__(self):
        return hash(self._key())

    def __str__(self):
        return f"{self.major}.{self.minor}.{self.patch}"


def display(text) -> str:
    """표시용 — 파싱되면 항상 "v1.2.6" 꼴, 아니면 원문(없으면 "")."""
    v = SemVer.parse(text)
    return f"v{v}" if v else (text or "")
