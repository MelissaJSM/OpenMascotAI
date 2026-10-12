# 방화벽 열기 설명서 페이지 + 관리 패널 링크 설계

작성 2026-10-12. 사용자 결정: "프로그램이 방화벽을 직접 등록하는 대신, 깃북 설명서에 Windows·리눅스 방화벽 여는 방법을
적고 관리 패널의 버튼은 그 페이지로 연결한다." 별도 페이지로 두는 것은 Claude 권고를 사용자가 수용("너의 의견을 존중할게").

## 1. 배경

- 2026-10-10 서버 PC를 Windows 서버로 포맷한 뒤, 방화벽에 규칙을 넣기 전에는 다른 기기가 서버에 전혀 붙지 못했다.
  Windows 10·11은 서버를 켤 때 허용 창이 뜨지만 Windows 서버 계열은 뜨지 않아 직접 등록해야 한다.
- 조사 결과(2026-10-12):
  - 다른 기기가 들어오는 포트는 메인 서버 3545(HTTP·WebSocket)와 음성 파일 서버 3546뿐이다. LLM(3982)·TTS(4595)·
    음성인식(3983)·관리 패널(3990~)은 127.0.0.1에만 묶여 방화벽과 무관하다.
  - 클라이언트에는 듣는 소켓이 없다(연결은 전부 클라이언트→서버). Windows 방화벽은 나가는 연결을 기본 허용하므로
    클라이언트 컴퓨터에서는 아무것도 열 필요가 없다. 안경·홀로그램 같은 기기도 같은 이유로 해당 없다.
  - 개발 PC조차 네트워크 두 개가 모두 "공용"으로 분류돼 있다. 개인 프로필에만 허용하면 막힌다 — 설명서가 이 점을 짚어야 한다.
- 프로그램 안에서 netsh·ufw를 대신 실행하는 안(권한 상승·상태 읽기·리눅스 pkexec 경로까지)을 설계했으나, 사용자가
  "설명서 + 링크"로 범위를 바꿨다. **방화벽 자동 등록 기능은 사용자 결정으로 미채택** — 재제안하지 않는다.

## 2. 범위

포함:
1. 새 설명서 페이지 `docs/manual/ko/firewall.md`·`docs/manual/en/firewall.md`(깃북 "참고" 묶음, 주소 `/firewall`·`/en/firewall`).
2. 방화벽을 언급하는 기존 설명서 6곳(한·영 각각)의 문구를 새 페이지 링크로 바꾼다.
3. 관리 패널 모니터링 탭 "다른 기기에서 접속" 카드에 링크 "방화벽 여는 방법 ↗" — 현재 언어의 깃북 페이지를 새 창으로 연다.
4. 계약 테스트·설명서 검사기·i18n 게이트 통과.

제외:
- 프로그램이 방화벽 규칙을 넣거나 상태를 읽는 기능(§1 결정).
- 클라이언트 설정 창의 링크(클라이언트 쪽은 방화벽이 필요 없고, 설치 설명서가 서버 쪽 페이지로 안내한다).
- 공유기 포트 포워딩·외부(인터넷) 접속 안내 — 페이지에 "범위 밖, 접속 토큰 필수" 한 줄만 둔다.
- 스크린샷 — 글로 충분한 단계라 넣지 않는다(검사기의 이미지 경로 검사에 걸릴 것도 없다).

## 3. 새 페이지 `firewall.md`

### 3-1. 작성 규칙(docs/manual/README.md)

- 이모지 없음, 표는 3열 이하, 본문 링크는 상대 경로(`server/monitoring.md`처럼). 코드 펜스는 써도 된다(앱 가이드 창이
  받는 것은 `client/guide.md`뿐).
- 영어판은 번역이 아니라 영어 Windows·관리 패널 화면 이름에 맞춰 쓴다(`Allow other devices`, `Windows Defender Firewall
  with Advanced Security`, `Inbound Rules`, `New Rule`).
- 사실은 코드로 확인한 것만 적는다: 포트 기본값(`Core/runtime/server_config.PORTS`), `/health`가 토큰 켜짐·다른 기기에
  401을 준다는 것(`Core/runtime/access_guard.py` — 클라이언트가 거부 사유 판별에 쓴다), 접속 허용 토글이 두 바인드를
  0.0.0.0/127.0.0.1로 바꾼다는 것(`Core/manager/config_service.apply_allow_remote`).

### 3-2. 한국어판 구성(제목 그대로 쓴다)

```
# 방화벽 열기
(머리말) 서버를 다른 컴퓨터나 기기에서 쓸 때, 서버 컴퓨터의 방화벽이 막지 않게 하는 방법. 같은 컴퓨터에서만 쓰면 필요 없음.

## 언제 필요한가
- 필요한 경우: 서버를 다른 컴퓨터·기기에서 쓴다 / 필요 없는 경우: 같은 컴퓨터, 클라이언트 쪽 컴퓨터(연결이 전부 나가는 방향),
  안경 같은 기기
- 표(3열): 포트 | 무엇 | 비고 — 3545 메인 서버(대화·알림) / 3546 음성 파일 서버(목소리 파일). 둘 다 TCP.
  포트를 바꿨다면 모니터링 탭 주소 칸 옆의 값.

## 전체 순서
1. 모니터링 탭 [다른 기기에서 접속 허용] 켜고 [설정 적용]  2. 이 페이지대로 방화벽 열기  3. [접속 토큰] 만들기
4. 다른 기기의 클라이언트 서버 탭에 서버 IP·포트·토큰

## Windows 10·11
서버를 처음 켤 때 "Windows 보안 경고" 창 → 개인 네트워크·공용 네트워크 둘 다 체크 후 [액세스 허용]. 집 네트워크가
공용으로 분류된 경우가 흔하다. 창을 못 봤거나 [취소]했으면 아래 "직접 등록하기".

## Windows 서버
허용 창이 뜨지 않는 것이 보통 → 반드시 직접 등록.

## 직접 등록하기
### 명령 한 줄
관리자 PowerShell 여는 법(시작 버튼 오른쪽 클릭 → 터미널(관리자) 또는 Windows PowerShell(관리자)).
  netsh advfirewall firewall add rule name="OpenMascotAI Server" dir=in action=allow protocol=TCP localport=3545,3546 profile=any
확인: netsh advfirewall firewall show rule name="OpenMascotAI Server"
삭제: netsh advfirewall firewall delete rule name="OpenMascotAI Server"
포트를 바꿨으면 localport 값을 바꿔 넣는다.
### 화면에서
Windows 보안 → 방화벽 및 네트워크 보호 → 고급 설정(또는 실행창에 wf.msc) → 인바운드 규칙 → 새 규칙 → 포트 → TCP,
특정 로컬 포트 3545,3546 → 연결 허용 → 도메인·개인·공용 모두 체크 → 이름 OpenMascotAI Server.

## 네트워크가 공용으로 잡혀 있을 때
개인 프로필에만 허용한 규칙은 공용 네트워크에서 안 먹는다. 위 명령·화면 순서는 모든 프로필에 넣으므로 그대로 두면 된다.
네트워크 자체를 개인으로 바꾸려면: 설정 → 네트워크 및 인터넷 → 연결된 네트워크의 속성 → 네트워크 프로필 유형 "개인".
PowerShell: Get-NetConnectionProfile 로 확인, Set-NetConnectionProfile -InterfaceAlias "<이름>" -NetworkCategory Private.

## 우분투
ufw는 기본이 꺼짐. sudo ufw status 가 "Status: inactive"면 할 일이 없다. active면:
  sudo ufw allow 3545/tcp comment 'OpenMascotAI Server'
  sudo ufw allow 3546/tcp comment 'OpenMascotAI Server'
확인 sudo ufw status, 삭제 sudo ufw delete allow 3545/tcp (3546도). firewalld를 쓰는 배포판:
  sudo firewall-cmd --permanent --add-port=3545/tcp --add-port=3546/tcp && sudo firewall-cmd --reload

## 잘 열렸는지 확인
다른 기기의 브라우저에서 http://<서버 IP>:3545/health → {"status":"ok", …}가 보이면 통과. 모델을 올리는 중이면 503(잠시 뒤
다시). 접속 토큰을 켰으면 401 — 그것도 서버까지 닿았다는 뜻. 바로 "연결을 거부했습니다"면 접속 허용이 꺼진 것(127.0.0.1),
한참 기다리다 실패하면 방화벽이 막는 것. 클라이언트 설정 창 서버 탭 서버 상태가 "정상"이면 끝.

## 그래도 안 될 때
표(3열): 증상 | 원인 | 할 일 —
- 바로 거부: 접속 허용 꺼짐 → 켜고 설정 적용(서버 재시작)
- 시간 초과: 규칙 없음 / 포트 다름 → 규칙 포트 확인
- Windows에서 전에 허용 창을 [취소]함: python.exe 차단 규칙이 생겨 포트 허용보다 먼저 적용 → 인바운드 규칙에서 python.exe
  차단(빨간 아이콘) 항목 삭제 또는 "방화벽을 통해 앱 허용"에서 python 체크
- 토큰이 맞지 않아요: 클라이언트 서버 탭 토큰 칸
- 게스트 Wi-Fi·AP 격리: 같은 공유기의 일반 네트워크에 붙인다
- 집 밖(인터넷)에서 접속: 공유기 포트 포워딩이 따로 필요. 이 설명서 범위 밖이며 반드시 접속 토큰과 함께.

## 보안
접속 토큰을 켜 둔다. 다른 기기를 더 쓰지 않으면 접속 허용을 끄고(설정 적용) 방화벽 규칙도 지운다.
```

### 3-3. 영어판 구성

같은 순서·같은 수의 절. 제목: `# Opening the firewall` / `## When you need this` / `## The whole sequence` /
`## Windows 10 and 11` / `## Windows Server` / `## Adding the rule yourself`(`### One command`, `### In the firewall window`) /
`## When the network is marked Public` / `## Ubuntu` / `## Checking that it worked` / `## If it still does not connect` /
`## Security`. 명령은 동일하고, 화면 이름은 영어 Windows 기준(Windows Security → Firewall & network protection → Advanced
settings → Inbound Rules → New Rule… → Port → TCP, Specific local ports → Allow the connection → Domain/Private/Public →
Name). 관리 패널 문구는 영어 UI 그대로(`Allow other devices`, `Apply settings`, `Access token`, `Server status` = `OK`).

### 3-4. 목차

`docs/manual/ko/SUMMARY.md` "참고" 묶음: 개인정보와 네트워크 → **방화벽 열기(firewall.md)** → 자주 묻는 질문 → 문제 해결.
영어 `SUMMARY.md` "Reference": Privacy and network → **Opening the firewall(firewall.md)** → FAQ → Troubleshooting.

## 4. 기존 페이지 수정(한·영 같은 자리)

| 파일 | 지금 | 바꿀 내용 |
|---|---|---|
| getting-started/install-server.md "서버 켜기" 방화벽 문단 | "개인 네트워크를 허용하세요" | 허용 창이 뜨면 개인·공용 둘 다 허용. Windows 서버·우분투처럼 창이 안 뜨는 환경은 [방화벽 열기](../firewall.md)대로 직접. 이 컴퓨터만 쓰면 불필요 |
| getting-started/install-client.md 2단계 | "방화벽에서 3545와 3546 포트를 엽니다" | 같은 문장 끝에 `([방화벽 열기](../firewall.md))` |
| server/monitoring.md "다른 기기에서 접속" | 방화벽 언급 없음 | 0.0.0.0 문단 뒤에 문단 추가: 방화벽이 막으면 접속 허용을 켜도 못 들어온다. 카드의 **방화벽 여는 방법** 을 누르면 [방화벽 열기](../firewall.md)가 열린다 |
| troubleshooting.md "캐릭터가 대답하지 않는다" 4번 | "방화벽에서 3545·3546이 열려 있는지" | 같은 자리에 `([방화벽 열기](firewall.md))` |
| faq.md "다른 컴퓨터에 둘 수 있나요" | "방화벽에서 3545·3546 포트를 열어야 합니다" | 같은 문장에 `([방화벽 열기](firewall.md))` |
| privacy.md "컴퓨터 안에서의 통신" | "방화벽이 물으면 개인 네트워크만 허용하세요" | "방화벽이 물으면 허용하세요. 집 네트워크가 '공용'으로 분류된 경우가 흔해 개인만 허용하면 막힐 수 있습니다([방화벽 열기](firewall.md))" |

영어판은 같은 자리를 영어 문장으로(`[Opening the firewall](../firewall.md)` 등). 다른 문장은 건드리지 않는다.

## 5. 관리 패널 링크

- `Ui/web/js/docs.js`: `export function docUrl(page, lang)` 추가 — `siteUrl(lang) + "/" + page`. PAGES 매핑 밖의 페이지용.
  docs.js는 여전히 문구를 만들지 않고 탭 모듈을 import하지 않는다(계약 테스트 유지).
- `Ui/web/js/tabs/monitoring/remote.js`: `docUrl`·`language`를 import하고 `cardHtml()`의 토글 줄 끝에
  `<a class="docs-inline" href="${docUrl("firewall", language())}" target="_blank" rel="noopener" title="…">${t("방화벽 여는 방법")} ↗</a>`.
  title 문구: "서버 컴퓨터의 방화벽에서 3545·3546 포트를 여는 방법(Windows·Windows 서버·우분투)을 설명서에서 봅니다".
  언어 전환은 페이지 전체를 새로 읽으므로(reload.js) 렌더 시점의 언어로 충분하다.
- CSS(`Ui/web/css`의 `.docs-link` 옆): `.docs-inline` — 작은 테두리 링크(padding 4px 10px, border·radius·muted 색,
  hover는 .docs-link와 같게, white-space: nowrap). 토글 줄의 설명 span이 `grow`라 링크는 오른쪽 끝에 붙는다.
- i18n: 새 키 2개("방화벽 여는 방법", title 문구)를 `scripts/i18n/i18n_scan.py missing` → `fill`로 영어 표에 채운다.
  영어: "How to open the firewall", "Opens the manual page on opening ports 3545 and 3546 in the server computer's firewall (Windows, Windows Server, Ubuntu)".
- 카드 주석 머리(remote.js)에 링크 한 줄을 적고, 설명서 server/monitoring.md의 해당 절도 §4처럼 맞춘다.
- 실측 보정(2026-10-12, 구현 중): 토글 줄 끝에 두면 긴 설명 문구 때문에 줄이 접혀 링크가 다음 줄 왼쪽으로 내려간다
  (1280px 창, playwright). 카드 제목 줄 오른쪽(`row card-head` + `spacer`, 다른 카드의 머리 버튼과 같은 자리)으로 옮겼다 —
  설명서의 "카드 오른쪽의 **방화벽 여는 방법**"은 그대로 맞다.

## 6. 검증

1. `python scripts/docs/check_manual.py docs/manual/ko docs/manual/en` 통과, `python -m pytest scripts/docs` 통과.
2. `python -m pytest scripts/i18n` 통과(저장소 루트).
3. `tests/manager/test_web_ui_static.py`에 계약 테스트 1건 추가 — docs.js에 `export function docUrl`, remote.js에
   `docUrl("firewall"`과 `target="_blank"`·`rel="noopener"`, `docs/manual/{ko,en}/firewall.md` 존재, 두 SUMMARY.md가
   `firewall.md`를 가리킨다. 기존 docs.js 계약 테스트 3건도 그대로 통과.
4. 서버 `tests/manager` 전체(`.conda\envs\projectLucia\python.exe -m pytest tests/manager -q`).
5. netsh 명령은 개발 PC에서 문법을 확인했다(권한 없이 실행하면 "requires elevation"으로 거부 — 문법 오류가 아님).
   ufw·firewalld 명령은 실물이 없어 공식 문법(ufw 0.35 이상의 `comment`)대로 쓰고, 실측은 사용자 우분투에서.
6. 깃북 발행 확인은 푸시 뒤 사용자가 `https://melissa-industry.gitbook.io/openmascotai/firewall`(영어 `/en/firewall`)과
   관리 패널 링크로 본다. 푸시 전에는 링크가 404다.
7. 발행 뒤 실측(2026-10-12): 실제 주소는 `/undefined-4/firewall`(한국어 묶음 "참고"의 슬러그)·`/en/reference/firewall`이고,
   루트 페이지는 깃북이 파일 경로 주소를 자동으로 보내 주지 않아 `/firewall`·`/faq`·`/privacy`·`/troubleshooting`이 한·영 모두
   404였다(README의 FAQ 링크도 전부터 깨져 있었다). 폴더 안 페이지(`/server/monitoring` → 307)만 자동이다.
   → `docs/manual/{ko,en}/.gitbook.yaml`에 `redirects:`(옛 주소 → 파일)로 루트 페이지 4개를 등록하고, 검사기(check_manual.py)에
   "목차의 루트 페이지는 redirects에 있어야 한다" 규칙을 추가했다. `undefined-N`은 코드·문서에 적지 않는다(묶음 순서에 따라 바뀜).

## 7. 작업 순서

1. 새 페이지 ko → en, 목차 두 개.
2. 기존 6곳 × 2언어 링크.
3. docs.js `docUrl` → remote.js 링크 → CSS → i18n 채우기 → 계약 테스트.
4. 검증 §6 → `feature/firewall-guide` → main ff 병합(푸시는 사용자 지시 때).
